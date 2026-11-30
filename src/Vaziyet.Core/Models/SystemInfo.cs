namespace Vaziyet.Core.Models;

/// <summary>Bağlantı başında bir kez gönderilen, sık değişmeyen makine bilgisi.</summary>
public sealed record SystemInfo(
    string MachineName,
    string OsDescription,
    string CpuName,
    int LogicalProcessors,
    long TotalMemoryBytes,
    IReadOnlyList<string> GpuNames);
