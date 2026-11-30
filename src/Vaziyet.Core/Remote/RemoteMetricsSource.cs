using System.Net.WebSockets;
using System.Text.Json;
using Vaziyet.Core.Models;
using Vaziyet.Core.Protocol;

namespace Vaziyet.Core.Remote;

/// <summary>
/// Uzak bir Vaziyet ajanına WebSocket ile bağlanır, kopunca otomatik yeniden dener.
/// Masaüstünde "--remote" ile ve ileride mobil uygulamada aynen kullanılır.
/// </summary>
public sealed class RemoteMetricsSource : IMetricsSource
{
    private readonly Uri _uri;
    private readonly string? _accessToken;
    private readonly CancellationTokenSource _cts = new();
    private Task? _loop;

    public RemoteMetricsSource(Uri agentUri, string? accessToken = null)
    {
        // http://host:5100 veya ws://host:5100 verilebilir; yol eksikse eklenir.
        var b = new UriBuilder(agentUri);
        b.Scheme = b.Scheme switch { "http" => "ws", "https" => "wss", _ => b.Scheme };
        if (string.IsNullOrEmpty(b.Path) || b.Path == "/") b.Path = ProtocolInfo.WebSocketPath;
        _uri = b.Uri;
        _accessToken = string.IsNullOrWhiteSpace(accessToken) ? null : accessToken;
    }

    public Uri Endpoint => _uri;
    public SystemInfo? SystemInfo { get; private set; }
    public MetricsSnapshot? Latest { get; private set; }
    public bool IsConnected { get; private set; }

    public event EventHandler<MetricsSnapshot>? SnapshotReceived;
    public event EventHandler? StatusChanged;

    public Task StartAsync(CancellationToken cancellationToken = default)
    {
        _loop ??= Task.Run(() => RunAsync(_cts.Token), CancellationToken.None);
        return Task.CompletedTask;
    }

    private async Task RunAsync(CancellationToken ct)
    {
        var delay = TimeSpan.FromSeconds(1);
        while (!ct.IsCancellationRequested)
        {
            try
            {
                using var ws = new ClientWebSocket();
                if (_accessToken is not null)
                    ws.Options.SetRequestHeader("Authorization", "Bearer " + _accessToken);
                await ws.ConnectAsync(_uri, ct);
                SetConnected(true);
                delay = TimeSpan.FromSeconds(1);
                await ReceiveLoopAsync(ws, ct);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested) { break; }
            catch (Exception ex)
            {
                // bağlantı hatası: yeniden denenecek (her farklı hata günlüğe bir kez)
                Diagnostics.Log.Once($"remote:{_uri.Host}:{ex.Message}", $"Uzak bilgisayara bağlanılamadı ({_uri.Host}:{_uri.Port}): {ex.Message}");
            }

            SetConnected(false);
            try { await Task.Delay(delay, ct); } catch (OperationCanceledException) { break; }
            delay = TimeSpan.FromSeconds(Math.Min(delay.TotalSeconds * 2, 15));
        }
    }

    private async Task ReceiveLoopAsync(ClientWebSocket ws, CancellationToken ct)
    {
        var buffer = new byte[16 * 1024];
        using var ms = new MemoryStream();
        while (ws.State == WebSocketState.Open && !ct.IsCancellationRequested)
        {
            ms.SetLength(0);
            WebSocketReceiveResult r;
            do
            {
                r = await ws.ReceiveAsync(buffer, ct);
                if (r.MessageType == WebSocketMessageType.Close) return;
                ms.Write(buffer, 0, r.Count);
            } while (!r.EndOfMessage);

            var msg = JsonSerializer.Deserialize(ms.GetBuffer().AsSpan(0, (int)ms.Length),
                VaziyetJsonContext.Default.AgentMessage);
            switch (msg)
            {
                case { Type: AgentMessage.HelloType, System: { } info }:
                    SystemInfo = info;
                    StatusChanged?.Invoke(this, EventArgs.Empty);
                    break;
                case { Type: AgentMessage.SnapshotType, Snapshot: { } snap }:
                    Latest = snap;
                    SnapshotReceived?.Invoke(this, snap);
                    break;
            }
        }
    }

    private void SetConnected(bool value)
    {
        if (IsConnected == value) return;
        IsConnected = value;
        StatusChanged?.Invoke(this, EventArgs.Empty);
    }

    public async ValueTask DisposeAsync()
    {
        _cts.Cancel();
        if (_loop is not null)
        {
            try { await _loop; } catch { }
        }
        _cts.Dispose();
    }
}
