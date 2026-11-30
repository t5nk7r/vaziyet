using System.Diagnostics;
using System.Net.NetworkInformation;
using Microsoft.Win32;
using Vaziyet.Collector.Windows.Native;
using Vaziyet.Core.Diagnostics;
using Vaziyet.Core.Models;

namespace Vaziyet.Collector.Windows.Sensors;

/// <summary>
/// İşlemci: "% Processor Utility" Görev Yöneticisi'nin gösterdiği değerdir (turbo dahil).
/// Eski sistemlerde "% Processor Time"a düşer.
/// </summary>
internal sealed class CpuSensor
{
    private readonly PdhCounter? _total;
    private readonly PdhCounter? _cores;
    private readonly PdhCounter? _performance;
    private readonly double _baseMHz;

    public CpuSensor(PdhQuery q)
    {
        _total = q.TryAdd(@"\Processor Information(_Total)\% Processor Utility")
              ?? q.TryAdd(@"\Processor Information(_Total)\% Processor Time");
        _cores = q.TryAdd(@"\Processor Information(*)\% Processor Utility")
              ?? q.TryAdd(@"\Processor Information(*)\% Processor Time");
        _performance = q.TryAdd(@"\Processor Information(_Total)\% Processor Performance");
        _baseMHz = ReadRegistry("~MHz") is int mhz ? mhz : 0;
    }

    public static string CpuName =>
        (ReadRegistry("ProcessorNameString") as string)?.Trim() ?? "İşlemci";

    private static object? ReadRegistry(string name) =>
        Registry.GetValue(@"HKEY_LOCAL_MACHINE\HARDWARE\DESCRIPTION\System\CentralProcessor\0", name, null);

    public CpuMetrics Read()
    {
        var total = Math.Clamp(_total?.Value() ?? 0, 0, 100);

        var cores = (_cores?.Values() ?? [])
            .Where(v => !v.Name.Contains("_Total"))
            .Select(v => (Key: CoreKey(v.Name), v.Value))
            .OrderBy(v => v.Key.Group).ThenBy(v => v.Key.Index)
            .Select(v => Math.Round(Math.Clamp(v.Value, 0, 100), 1))
            .ToList();

        double? freq = _performance?.Value() is double perf && _baseMHz > 0
            ? Math.Round(_baseMHz * perf / 100.0)
            : null;

        return new CpuMetrics(Math.Round(total, 1), freq, cores);
    }

    // Örnek adı "grup,çekirdek" biçimindedir, ör. "0,7"
    private static (int Group, int Index) CoreKey(string name)
    {
        var parts = name.Split(',');
        return parts.Length == 2 && int.TryParse(parts[0], out var g) && int.TryParse(parts[1], out var i)
            ? (g, i) : (int.MaxValue, int.MaxValue);
    }
}

internal sealed class MemorySensor
{
    public static long TotalBytes => (long)Kernel32.GetMemoryStatus().ullTotalPhys;

    public MemoryMetrics Read()
    {
        var m = Kernel32.GetMemoryStatus();
        var total = (long)m.ullTotalPhys;
        var used = total - (long)m.ullAvailPhys;
        var pct = total > 0 ? Math.Round(used * 100.0 / total, 1) : 0;
        return new MemoryMetrics(total, used, pct);
    }
}

/// <summary>
/// Ekran kartı kullanımı: her motor (3D, Copy, VideoDecode...) için süreçler toplanır,
/// kart kullanımı en yoğun motorun değeridir — Görev Yöneticisi ile aynı yöntem.
/// </summary>
internal sealed class GpuSensor : IDisposable
{
    private readonly PdhCounter? _engines;
    private readonly PdhCounter? _dedicated;
    private readonly PdhCounter? _shared;

    public IReadOnlyList<Dxgi.Adapter> Adapters { get; }

    public GpuSensor(PdhQuery q)
    {
        Adapters = Dxgi.EnumerateAdapters();
        _engines = q.TryAdd(@"\GPU Engine(*)\Utilization Percentage");
        _dedicated = q.TryAdd(@"\GPU Adapter Memory(*)\Dedicated Usage");
        _shared = q.TryAdd(@"\GPU Adapter Memory(*)\Shared Usage");
        _processMemory = q.TryAdd(@"\GPU Process Memory(*)\Dedicated Usage");
    }

    private readonly PdhCounter? _processMemory;
    private readonly Dictionary<int, string> _processNames = [];
    private readonly Dictionary<string, (TimeSpan Since, string Names)> _heldIdle = [];
    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private static readonly TimeSpan HeldIdleReport = TimeSpan.FromSeconds(30);

    public List<GpuMetrics> Read()
    {
        // pid_1234_luid_0x00000000_0x0000D1B4_phys_0_eng_3_engtype_3D
        var engineLoad = new Dictionary<string, double>();
        foreach (var (name, value) in _engines?.Values() ?? [])
        {
            var luidAt = name.IndexOf("luid_", StringComparison.Ordinal);
            var typeAt = name.IndexOf("_engtype_", StringComparison.Ordinal);
            if (luidAt < 0 || typeAt < 0) continue;
            var engineKey = name[luidAt..typeAt]; // luid_..._phys_0_eng_3
            engineLoad[engineKey] = engineLoad.GetValueOrDefault(engineKey) + value;
        }

        var dedicated = SumByLuid(_dedicated);
        var shared = SumByLuid(_shared);
        var processMemory = _processMemory?.Values() ?? [];

        return Adapters.Select(a =>
        {
            var usage = engineLoad
                .Where(kv => kv.Key.StartsWith(a.LuidKey, StringComparison.OrdinalIgnoreCase))
                .Select(kv => kv.Value)
                .DefaultIfEmpty(0).Max();
            var dedicatedUsed = (long)dedicated.GetValueOrDefault(a.LuidKey);
            var active = usage >= 1 || dedicatedUsed > 0;
            var processes = active ? Holders(processMemory, a.LuidKey) : null;
            ReportHeldWhileIdle(a, usage, processes);
            return new GpuMetrics(a.Name,
                Math.Round(Math.Clamp(usage, 0, 100), 1),
                dedicatedUsed, a.DedicatedVideoMemory,
                (long)shared.GetValueOrDefault(a.LuidKey), a.SharedSystemMemory,
                _nvidia.Read(a.Name, active),
                processes);
        }).ToList();
    }

    /// <summary>
    /// Bu kartta bellek tutan programlar (pid_1234_luid_..._phys_0), çoktan aza.
    /// "System" (pid 4) sürücünün kendi küçük ayırmasıdır, gösterilmez.
    /// </summary>
    private List<GpuProcess>? Holders(List<(string Name, double Value)> samples, string luidKey)
    {
        var byPid = new Dictionary<int, double>();
        foreach (var (name, value) in samples)
        {
            if (value <= 0 || name.IndexOf(luidKey, StringComparison.OrdinalIgnoreCase) < 0) continue;
            if (!name.StartsWith("pid_", StringComparison.Ordinal)) continue;
            var end = name.IndexOf('_', 4);
            if (end < 0 || !int.TryParse(name.AsSpan(4, end - 4), out var pid) || pid is 0 or 4) continue;
            byPid[pid] = byPid.GetValueOrDefault(pid) + value;
        }
        if (byPid.Count == 0) return null;

        if (_processNames.Count > 500) _processNames.Clear();
        return byPid
            .Select(kv => new GpuProcess(ProcessName(kv.Key), (long)kv.Value))
            .GroupBy(p => p.Name, StringComparer.OrdinalIgnoreCase) // aynı programın birden çok süreci (ör. chrome)
            .Select(g => new GpuProcess(g.Key, g.Sum(p => p.DedicatedBytes)))
            .OrderByDescending(p => p.DedicatedBytes)
            .Take(5)
            .ToList();
    }

    private string ProcessName(int pid)
    {
        if (_processNames.TryGetValue(pid, out var cached)) return cached;
        string name;
        try { using var p = Process.GetProcessById(pid); name = p.ProcessName; }
        catch { name = $"pid {pid}"; } // süreç az önce kapandı ya da erişilemiyor
        _processNames[pid] = name;
        return name;
    }

    /// <summary>
    /// Kart boştayken (kullanım %1'in altında) bir program onu 30 sn'den uzun süre tutuyorsa günlüğe yazar:
    /// "oyunu kapattım ama ekran kartı açık" sorusunun cevabı.
    /// </summary>
    private void ReportHeldWhileIdle(Dxgi.Adapter a, double usage, List<GpuProcess>? processes)
    {
        if (usage >= 1 || processes is null)
        {
            _heldIdle.Remove(a.LuidKey);
            return;
        }
        var names = string.Join(", ", processes.Select(p => $"{p.Name} ({p.DedicatedBytes / 1024d / 1024:0.#} MB)"));
        var key = string.Join(",", processes.Select(p => p.Name));
        if (!_heldIdle.TryGetValue(a.LuidKey, out var held) || held.Names != key)
        {
            _heldIdle[a.LuidKey] = (_clock.Elapsed, key);
            return;
        }
        if (_clock.Elapsed - held.Since >= HeldIdleReport)
            Log.Once($"gpu-held:{a.Name}:{key}", $"{a.Name} kullanılmadığı hâlde uyanık tutuluyor; kartı tutan programlar: {names}");
    }

    private readonly NvidiaTemperatureSensor _nvidia = new();

    public void Dispose() => _nvidia.Dispose();

    private static Dictionary<string, double> SumByLuid(PdhCounter? counter)
    {
        var d = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
        foreach (var (name, value) in counter?.Values() ?? [])
        {
            var luidAt = name.IndexOf("luid_", StringComparison.Ordinal);
            if (luidAt < 0 || name.Length < luidAt + 26) continue;
            var key = name.Substring(luidAt, 26); // luid_0x00000000_0x0000D1B4
            d[key] = d.GetValueOrDefault(key) + value;
        }
        return d;
    }
}

internal sealed class DiskSensor(PdhQuery q)
{
    private readonly PdhCounter? _idle = q.TryAdd(@"\PhysicalDisk(_Total)\% Idle Time");
    private readonly PdhCounter? _read = q.TryAdd(@"\PhysicalDisk(_Total)\Disk Read Bytes/sec");
    private readonly PdhCounter? _write = q.TryAdd(@"\PhysicalDisk(_Total)\Disk Write Bytes/sec");

    public DiskMetrics Read()
    {
        var active = _idle?.Value() is double idle ? Math.Clamp(100 - idle, 0, 100) : 0;
        return new DiskMetrics(Math.Round(active, 1), _read?.Value() ?? 0, _write?.Value() ?? 0);
    }
}

/// <summary>
/// Bağdaştırıcıların bayt sayaçlarının farkından anlık hız hesaplanır.
/// Dikkat: Windows her kartın üstündeki filtre katmanlarını (WFP, QoS, Native WiFi...)
/// ayrı arayüz olarak listeler ve hepsi aynı trafiği taşır. Yalnızca IP adresi ve
/// ağ geçidi olan (gerçekten yönlendirilen) bağlantılar sayılır; yoksa trafik katlanır.
/// </summary>
internal sealed class NetworkSensor
{
    private static readonly TimeSpan EligibleRefresh = TimeSpan.FromSeconds(10);
    private readonly Dictionary<string, (long Rx, long Tx)> _last = new();
    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private TimeSpan _lastTime;
    private HashSet<string> _eligible = [];
    private TimeSpan _eligibleAt = TimeSpan.MinValue;

    private static bool IsRoutedConnection(NetworkInterface nic)
    {
        if (nic.OperationalStatus != OperationalStatus.Up) return false;
        if (nic.NetworkInterfaceType is NetworkInterfaceType.Loopback or NetworkInterfaceType.Tunnel) return false;
        try
        {
            var ip = nic.GetIPProperties();
            return ip.UnicastAddresses.Count > 0 && ip.GatewayAddresses.Count > 0;
        }
        catch { return false; }
    }

    public NetworkMetrics Read()
    {
        var now = _clock.Elapsed;
        var seconds = (now - _lastTime).TotalSeconds;
        _lastTime = now;

        var nics = NetworkInterface.GetAllNetworkInterfaces();
        if (_eligibleAt == TimeSpan.MinValue || now - _eligibleAt > EligibleRefresh)
        {
            _eligible = nics.Where(IsRoutedConnection).Select(n => n.Id).ToHashSet();
            _eligibleAt = now;
        }

        double rx = 0, tx = 0;
        var seen = new HashSet<string>();
        foreach (var nic in nics)
        {
            if (!_eligible.Contains(nic.Id)) continue;

            IPInterfaceStatistics stats;
            try { stats = nic.GetIPStatistics(); } catch { continue; }

            seen.Add(nic.Id);
            var cur = (stats.BytesReceived, stats.BytesSent);
            if (_last.TryGetValue(nic.Id, out var prev) && seconds > 0)
            {
                rx += Math.Max(0, cur.BytesReceived - prev.Rx) / seconds;
                tx += Math.Max(0, cur.BytesSent - prev.Tx) / seconds;
            }
            _last[nic.Id] = cur;
        }
        foreach (var gone in _last.Keys.Where(k => !seen.Contains(k)).ToList()) _last.Remove(gone);

        return new NetworkMetrics(Math.Round(rx), Math.Round(tx));
    }
}
