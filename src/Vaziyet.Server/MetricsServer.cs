using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Net.WebSockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading.Channels;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using Vaziyet.Core;
using Vaziyet.Core.Models;
using Vaziyet.Core.Protocol;

namespace Vaziyet.Server;

public sealed class MetricsServerOptions
{
    public int Port { get; set; } = ProtocolInfo.DefaultPort;

    /// <summary>false: yalnızca bu bilgisayar (127.0.0.1). true: yerel ağdaki cihazlar (telefon) bağlanabilir.</summary>
    public bool AllowRemote { get; set; }

    /// <summary>
    /// Uzaktan erişimde zorunlu. İstemci "Authorization: Bearer &lt;token&gt;" gönderir; tarayıcılar
    /// WebSocket'e başlık ekleyemediği için alt protokol olarak "vaziyet.token.&lt;token&gt;" de kabul edilir.
    /// Karşılaştırmada boşluk/tire ve büyük-küçük harf yok sayılır (elle yazmayı kolaylaştırmak için).
    /// </summary>
    public string? AccessToken { get; set; }

    /// <summary>Kadranların görüntülenme sırası (masaüstünde sürükleyerek belirlenen); tablet sayfası da uyar.</summary>
    public Func<IReadOnlyList<string>>? LayoutProvider { get; set; }
}

/// <summary>
/// Uç noktalar:
///   GET /                  → tablet/telefon tarayıcı arayüzü (anahtarsız açılır, veriyi kendisi anahtarla ister)
///   GET /api/v1/agent      → ajan kimliği
///   GET /api/v1/system     → SystemInfo
///   GET /api/v1/snapshot   → son MetricsSnapshot
///   GET /api/v1/layout     → {"order":[...]} kadran sırası
///   WS  /ws/v1/metrics     → "hello" + her saniye "snapshot" mesajları
/// </summary>
public sealed class MetricsServer(IMetricsSource source, MetricsServerOptions options) : IAsyncDisposable
{
    private WebApplication? _app;

    public string LocalUrl => $"http://localhost:{options.Port}";
    public MetricsServerOptions Options => options;

    public async Task StartAsync(CancellationToken ct = default)
    {
        var token = string.IsNullOrWhiteSpace(options.AccessToken) ? null : options.AccessToken;
        if (options.AllowRemote && token is null)
            throw new InvalidOperationException("Uzaktan erişim için AccessToken ayarlanmalı.");

        var builder = WebApplication.CreateSlimBuilder(new WebApplicationOptions
        {
            ContentRootPath = AppContext.BaseDirectory,
        });
        builder.Logging.ClearProviders();
        builder.WebHost.ConfigureKestrel(k =>
        {
            if (options.AllowRemote) k.ListenAnyIP(options.Port);
            else k.ListenLocalhost(options.Port);
        });

        var app = builder.Build();
        app.UseWebSockets(new WebSocketOptions { KeepAliveInterval = TimeSpan.FromSeconds(20) });

        if (token is not null)
        {
            var expected = Encoding.UTF8.GetBytes(NormalizeToken(token));
            app.Use(async (ctx, next) =>
            {
                // Sayfanın kendisi veri içermez; anahtarı kullanıcıdan o ister.
                if (IsPublicPath(ctx.Request.Path) || IsAuthorized(ctx.Request, expected))
                {
                    await next();
                    return;
                }
                ctx.Response.StatusCode = StatusCodes.Status401Unauthorized;
            });
        }

        var page = LoadPage();
        app.MapGet("/", (HttpContext ctx) =>
        {
            ctx.Response.Headers.CacheControl = "no-cache";
            return Results.Bytes(page, "text/html; charset=utf-8");
        });
        app.MapGet("/favicon.ico", () => Results.NoContent());

        app.MapGet("/api/v1/agent", () => Results.Text(
            $"{{\"agent\":\"Vaziyet\",\"protocol\":{ProtocolInfo.Version}}}", "application/json"));

        app.MapGet("/api/v1/layout", () => Results.Bytes(LayoutJson(options.LayoutProvider?.Invoke() ?? []), "application/json"));

        app.MapGet(ProtocolInfo.SystemPath, () => source.SystemInfo is { } s
            ? Results.Json(s, VaziyetJsonContext.Default.SystemInfo)
            : Results.StatusCode(StatusCodes.Status503ServiceUnavailable));

        app.MapGet(ProtocolInfo.SnapshotPath, () => source.Latest is { } s
            ? Results.Json(s, VaziyetJsonContext.Default.MetricsSnapshot)
            : Results.StatusCode(StatusCodes.Status503ServiceUnavailable));

        app.Map(ProtocolInfo.WebSocketPath, async ctx =>
        {
            if (!ctx.WebSockets.IsWebSocketRequest) { ctx.Response.StatusCode = 400; return; }
            // Tarayıcı alt protokol istediyse birini seçip geri bildirmek zorunlu (anahtarı asla geri yollama).
            var sub = ctx.WebSockets.WebSocketRequestedProtocols.Contains(BrowserSubProtocol) ? BrowserSubProtocol : null;
            using var ws = await ctx.WebSockets.AcceptWebSocketAsync(sub);
            await StreamAsync(ws, ctx.RequestAborted);
        });

        await app.StartAsync(ct);
        _app = app;
    }

    private const string BrowserSubProtocol = "vaziyet";
    private const string TokenSubProtocolPrefix = "vaziyet.token.";

    private static bool IsPublicPath(PathString path) => path == "/" || path == "/favicon.ico";

    private static bool IsAuthorized(HttpRequest request, byte[] expected)
    {
        var header = request.Headers.Authorization.ToString();
        if (header.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase) && Matches(header[7..], expected))
            return true;

        foreach (var value in request.Headers.SecWebSocketProtocol)
            foreach (var part in (value ?? "").Split(','))
            {
                var p = part.Trim();
                if (p.StartsWith(TokenSubProtocolPrefix, StringComparison.Ordinal) && Matches(p[TokenSubProtocolPrefix.Length..], expected))
                    return true;
            }
        return false;
    }

    private static bool Matches(string given, byte[] expected) =>
        CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(NormalizeToken(given)), expected);

    /// <summary>Elle yazılan anahtarlarda boşluk, tire ve harf büyüklüğü fark etmesin.</summary>
    public static string NormalizeToken(string token) =>
        new string(token.Where(ch => !char.IsWhiteSpace(ch) && ch != '-').ToArray()).ToUpperInvariant();

    /// <summary>Okunması kolay rastgele anahtar, ör. "K7QM-2XPA" (karışan 0/O, 1/I/L harfleri yok).</summary>
    public static string GenerateAccessToken()
    {
        const string alphabet = "ABCDEFGHJKMNPQRSTUVWXYZ23456789";
        var chars = new char[8];
        for (var i = 0; i < chars.Length; i++) chars[i] = alphabet[RandomNumberGenerator.GetInt32(alphabet.Length)];
        return new string(chars, 0, 4) + "-" + new string(chars, 4, 4);
    }

    /// <summary>Tablet/telefonun tarayıcıya yazacağı adresler (ağ geçidi olan IPv4 arayüzleri).</summary>
    public IReadOnlyList<string> LanUrls() => LanUrls(options.Port);

    public static IReadOnlyList<string> LanUrls(int port)
    {
        var urls = new List<string>();
        foreach (var ni in NetworkInterface.GetAllNetworkInterfaces())
        {
            if (ni.OperationalStatus != OperationalStatus.Up ||
                ni.NetworkInterfaceType is NetworkInterfaceType.Loopback or NetworkInterfaceType.Tunnel) continue;
            var ip = ni.GetIPProperties();
            if (ip.GatewayAddresses.Count == 0) continue;
            foreach (var a in ip.UnicastAddresses)
                if (a.Address.AddressFamily == AddressFamily.InterNetwork)
                    urls.Add($"http://{a.Address}:{port}");
        }
        return urls;
    }

    private static byte[] LoadPage()
    {
        using var s = typeof(MetricsServer).Assembly.GetManifestResourceStream("Vaziyet.Server.Web.index.html");
        if (s is null) return Encoding.UTF8.GetBytes("<!DOCTYPE html><p>Vaziyet arayüzü bulunamadı.</p>");
        using var ms = new MemoryStream();
        s.CopyTo(ms);
        return ms.ToArray();
    }

    private static byte[] LayoutJson(IReadOnlyList<string> order)
    {
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms))
        {
            w.WriteStartObject();
            w.WriteStartArray("order");
            foreach (var key in order) w.WriteStringValue(key);
            w.WriteEndArray();
            w.WriteEndObject();
        }
        return ms.ToArray();
    }

    private async Task StreamAsync(WebSocket ws, CancellationToken aborted)
    {
        // Yavaş istemci birikme yapmasın: kuyrukta yalnızca en yeni ölçüm tutulur.
        var queue = Channel.CreateBounded<MetricsSnapshot>(
            new BoundedChannelOptions(1) { FullMode = BoundedChannelFullMode.DropOldest });
        void OnSnapshot(object? _, MetricsSnapshot s) => queue.Writer.TryWrite(s);

        using var cts = CancellationTokenSource.CreateLinkedTokenSource(aborted);
        source.SnapshotReceived += OnSnapshot;
        try
        {
            _ = DrainIncomingAsync(ws, cts);

            if (source.SystemInfo is { } info) await SendAsync(ws, AgentMessage.Hello(info), cts.Token);
            if (source.Latest is { } latest) await SendAsync(ws, AgentMessage.Of(latest), cts.Token);

            await foreach (var snap in queue.Reader.ReadAllAsync(cts.Token))
            {
                if (ws.State != WebSocketState.Open) break;
                await SendAsync(ws, AgentMessage.Of(snap), cts.Token);
            }
        }
        catch (OperationCanceledException) { }
        catch (WebSocketException) { }
        finally
        {
            source.SnapshotReceived -= OnSnapshot;
        }
    }

    /// <summary>İstemciden gelen kapanış çerçevesini okur ve yayını sonlandırır.</summary>
    private static async Task DrainIncomingAsync(WebSocket ws, CancellationTokenSource cts)
    {
        var buf = new byte[1024];
        try
        {
            while (ws.State == WebSocketState.Open)
            {
                var r = await ws.ReceiveAsync(buf, cts.Token);
                if (r.MessageType == WebSocketMessageType.Close)
                {
                    await ws.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, null, CancellationToken.None);
                    break;
                }
            }
        }
        catch { }
        finally
        {
            // Yayın tarafı önce bittiyse cts çoktan kapatılmıştır; o zaman yapacak bir şey yok.
            try { cts.Cancel(); } catch (ObjectDisposedException) { }
        }
    }

    private static Task SendAsync(WebSocket ws, AgentMessage msg, CancellationToken ct)
    {
        var bytes = JsonSerializer.SerializeToUtf8Bytes(msg, VaziyetJsonContext.Default.AgentMessage);
        return ws.SendAsync(bytes, WebSocketMessageType.Text, true, ct);
    }

    public async ValueTask DisposeAsync()
    {
        if (_app is null) return;
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(2));
        try { await _app.StopAsync(timeout.Token); } catch { }
        await _app.DisposeAsync();
        _app = null;
    }
}
