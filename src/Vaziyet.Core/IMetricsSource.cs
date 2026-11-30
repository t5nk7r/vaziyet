using Vaziyet.Core.Models;

namespace Vaziyet.Core;

/// <summary>
/// Arayüzün tek bildiği soyutlama. Veri yerel toplayıcıdan da (WindowsMetricsCollector)
/// uzak bir ajandan da (RemoteMetricsSource) gelebilir; arayüz farkı bilmez.
/// Mobil uygulama da aynı sözleşmeyi RemoteMetricsSource ile kullanacak.
/// </summary>
public interface IMetricsSource : IAsyncDisposable
{
    SystemInfo? SystemInfo { get; }
    MetricsSnapshot? Latest { get; }
    bool IsConnected { get; }

    /// <summary>Herhangi bir iş parçacığından tetiklenebilir; UI kendi thread'ine aktarmalı.</summary>
    event EventHandler<MetricsSnapshot>? SnapshotReceived;
    event EventHandler? StatusChanged;

    Task StartAsync(CancellationToken cancellationToken = default);
}
