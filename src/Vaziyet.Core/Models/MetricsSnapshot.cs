namespace Vaziyet.Core.Models;

/// <summary>Belirli bir andaki tüm kaynak ölçümleri. Ağ üzerinden mobile giden ana veri.</summary>
public sealed record MetricsSnapshot(
    DateTimeOffset Timestamp,
    CpuMetrics Cpu,
    MemoryMetrics Memory,
    IReadOnlyList<GpuMetrics> Gpus,
    DiskMetrics Disk,
    NetworkMetrics Network);

public sealed record CpuMetrics(
    double UsagePercent,
    double? FrequencyMHz,
    IReadOnlyList<double> CoreUsagePercent,
    double? TemperatureC = null);

public sealed record MemoryMetrics(
    long TotalBytes,
    long UsedBytes,
    double UsagePercent);

public sealed record GpuMetrics(
    string Name,
    double UsagePercent,
    long DedicatedUsedBytes,
    long DedicatedTotalBytes,
    long SharedUsedBytes,
    long SharedTotalBytes,
    double? TemperatureC = null,
    IReadOnlyList<GpuProcess>? Processes = null);

/// <summary>Ekran kartında bellek tutan (kartı kullanan) bir program; çoktan aza sıralı gelir.</summary>
public sealed record GpuProcess(string Name, long DedicatedBytes);

public sealed record DiskMetrics(
    double ActivePercent,
    double ReadBytesPerSec,
    double WriteBytesPerSec);

public sealed record NetworkMetrics(
    double DownloadBytesPerSec,
    double UploadBytesPerSec);
