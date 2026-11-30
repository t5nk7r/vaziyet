using System.Runtime.InteropServices;
using Vaziyet.Collector.Windows.Native;
using Vaziyet.Collector.Windows.Sensors;
using Vaziyet.Core;
using Vaziyet.Core.Diagnostics;
using Vaziyet.Core.Models;

namespace Vaziyet.Collector.Windows;

/// <summary>Bu bilgisayarın kaynaklarını belirli aralıkla ölçen yerel kaynak.</summary>
public sealed class WindowsMetricsCollector : IMetricsSource
{
    private TimeSpan _interval;
    private PeriodicTimer? _timer;
    private readonly CancellationTokenSource _cts = new();
    private Task? _loop;

    public WindowsMetricsCollector(TimeSpan? interval = null)
    {
        _interval = interval ?? TimeSpan.FromSeconds(1);
    }

    /// <summary>Ölçüm aralığı; çalışırken değiştirilebilir (bir sonraki tikten itibaren geçerli).</summary>
    public TimeSpan Interval
    {
        get => _interval;
        set
        {
            _interval = value;
            try { if (_timer is { } t) t.Period = value; } catch (ObjectDisposedException) { }
        }
    }

    public SystemInfo? SystemInfo { get; private set; }
    public MetricsSnapshot? Latest { get; private set; }
    public bool IsConnected => _loop is { IsCompleted: false };

    public event EventHandler<MetricsSnapshot>? SnapshotReceived;
    public event EventHandler? StatusChanged;

    public Task StartAsync(CancellationToken cancellationToken = default)
    {
        _loop ??= Task.Factory.StartNew(() => RunAsync(_cts.Token),
            TaskCreationOptions.LongRunning).Unwrap();
        StatusChanged?.Invoke(this, EventArgs.Empty);
        return Task.CompletedTask;
    }

    private async Task RunAsync(CancellationToken ct)
    {
        try
        {
            await MeasureLoopAsync(ct);
        }
        catch (Exception ex)
        {
            // Sensörler kurulamadıysa ölçüm hiç başlamaz: kullanıcı boş kadran görür, sebep günlükte olsun.
            Log.Error("Ölçüm başlatılamadı; kadranlar güncellenmeyecek.", ex);
            StatusChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    private async Task MeasureLoopAsync(CancellationToken ct)
    {
        using var query = new PdhQuery();
        var cpu = new CpuSensor(query);
        var memory = new MemorySensor();
        using var gpu = new GpuSensor(query);
        var disk = new DiskSensor(query);
        var network = new NetworkSensor();
        var thermal = new ThermalZoneSensor();

        SystemInfo = new SystemInfo(
            Environment.MachineName,
            RuntimeInformation.OSDescription,
            CpuSensor.CpuName,
            Environment.ProcessorCount,
            MemorySensor.TotalBytes,
            gpu.Adapters.Select(a => a.Name).ToList());
        StatusChanged?.Invoke(this, EventArgs.Empty);

        Log.Info($"Sistem: {SystemInfo.OsDescription} · {SystemInfo.CpuName} · {SystemInfo.LogicalProcessors} mantıksal işlemci · " +
                 $"{SystemInfo.TotalMemoryBytes / 1024d / 1024 / 1024:0.0} GB RAM");
        if (gpu.Adapters.Count == 0) Log.Warn("Ekran kartı bulunamadı (DXGI); ekran kartı kadranı gösterilmeyecek.");
        foreach (var a in gpu.Adapters)
            Log.Info($"Ekran kartı: {a.Name} · ayrılmış bellek {a.DedicatedVideoMemory / 1024 / 1024} MB · {a.LuidKey}");

        // Oran sayaçları iki örnek gerektirir: ilk örnek referans.
        query.Collect();
        network.Read();

        using var timer = new PeriodicTimer(_interval);
        _timer = timer;
        try
        {
            while (await timer.WaitForNextTickAsync(ct))
            {
                try
                {
                    query.Collect();
                    var snapshot = new MetricsSnapshot(
                        DateTimeOffset.Now,
                        cpu.Read() with { TemperatureC = thermal.Read() }, memory.Read(), gpu.Read(), disk.Read(), network.Read());
                    Latest = snapshot;
                    SnapshotReceived?.Invoke(this, snapshot);
                }
                catch (Exception ex)
                {
                    // Her saniye tekrar edebilir: her farklı hata yalnızca bir kez yazılır.
                    Log.Once($"measure:{ex.GetType().FullName}:{ex.Message}", "Ölçüm hatası; bu tur atlandı.", ex);
                }
            }
        }
        catch (OperationCanceledException) { }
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
