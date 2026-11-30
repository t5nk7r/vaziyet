using System.Collections.ObjectModel;
using System.Globalization;
using System.Windows;
using System.Windows.Media;
using Vaziyet.Core;
using Vaziyet.Core.Models;

namespace Vaziyet.Desktop.ViewModels;

public sealed class MainViewModel : ObservableObject
{
    private static readonly Color CpuColor = Color.FromRgb(0x4F, 0xC3, 0xF7);
    private static readonly Color RamColor = Color.FromRgb(0xB3, 0x88, 0xFF);
    private static readonly Color GpuColor = Color.FromRgb(0x69, 0xF0, 0xAE);
    private static readonly Color DiskColor = Color.FromRgb(0xFF, 0xD5, 0x4F);
    private static readonly Color NetColor = Color.FromRgb(0xFF, 0x8A, 0x65);
    private static readonly Color UploadColor = Color.FromRgb(0x4D, 0xD0, 0xE1);

    private readonly IMetricsSource _source;
    private string _machineName = "";
    private string _systemLine = "Ölçüm başlatılıyor…";
    private string _connectionText = "";
    private string _serverText = "";
    private int _gpuCount = -1;
    private readonly IReadOnlyList<string> _savedOrder;
    private readonly Action<IReadOnlyList<string>> _saveOrder;
    private bool _showGpuProcesses;
    private readonly Action<bool> _saveShowGpuProcesses;

    /// <param name="savedOrder">Kullanıcının daha önce sürükleyerek belirlediği sıra (anahtarlar).</param>
    /// <param name="saveOrder">Sıra değişince çağrılır; kalıcı kayıt dışarıda yapılır.</param>
    /// <param name="showGpuProcesses">Ekran kartı kadranındaki "kullanan programlar" düğmesinin kayıtlı durumu.</param>
    /// <param name="saveShowGpuProcesses">Düğme değişince çağrılır.</param>
    public MainViewModel(IMetricsSource source, string connectionLabel,
        IReadOnlyList<string>? savedOrder = null, Action<IReadOnlyList<string>>? saveOrder = null,
        bool showGpuProcesses = false, Action<bool>? saveShowGpuProcesses = null)
    {
        _source = source;
        _connectionText = connectionLabel;
        _savedOrder = savedOrder ?? [];
        _saveOrder = saveOrder ?? (_ => { });
        _showGpuProcesses = showGpuProcesses;
        _saveShowGpuProcesses = saveShowGpuProcesses ?? (_ => { });
        source.SnapshotReceived += (_, s) => Application.Current?.Dispatcher.BeginInvoke(() => Apply(s));
        source.StatusChanged += (_, _) => Application.Current?.Dispatcher.BeginInvoke(UpdateHeader);
    }

    /// <summary>Kadranlar: GaugeViewModel veya ClockViewModel (MainWindow türüne göre şablon seçer).</summary>
    public ObservableCollection<DashboardItem> Gauges { get; } = [];

    /// <summary>Sürükle-bırak sırasında kadranı yeni yerine taşır.</summary>
    public void Move(DashboardItem item, DashboardItem target)
    {
        var from = Gauges.IndexOf(item);
        var to = Gauges.IndexOf(target);
        if (from >= 0 && to >= 0 && from != to) Gauges.Move(from, to);
    }

    public void SaveOrder() => _saveOrder(Gauges.Select(g => g.Key).ToList());

    public string MachineName { get => _machineName; private set => Set(ref _machineName, value); }
    public string SystemLine { get => _systemLine; private set => Set(ref _systemLine, value); }
    public string ConnectionText { get => _connectionText; set => Set(ref _connectionText, value); }
    public string ServerText { get => _serverText; set => Set(ref _serverText, value); }
    public bool IsConnected => _source.IsConnected;

    private void UpdateHeader()
    {
        if (_source.SystemInfo is { } info)
        {
            MachineName = info.MachineName;
            SystemLine = $"{info.CpuName}  ·  {info.LogicalProcessors} mantıksal işlemci  ·  {Gb(info.TotalMemoryBytes):0.#} GB RAM";
        }
        Notify(nameof(IsConnected));
    }

    private void EnsureGauges(MetricsSnapshot s)
    {
        if (_gpuCount == s.Gpus.Count) return;
        _gpuCount = s.Gpus.Count;
        var items = new List<DashboardItem>
        {
            new GaugeViewModel("cpu", "İşlemci", CpuColor),
            new GaugeViewModel("ram", "Bellek", RamColor),
            new ClockViewModel(),
        };
        for (var i = 0; i < s.Gpus.Count; i++)
        {
            if (IsIntegratedBesideDiscrete(s.Gpus, i)) continue;
            var gpu = new GaugeViewModel($"gpu{i}", "Ekran Kartı", GpuColor)
            {
                Subtitle = ShortGpuName(s.Gpus[i].Name),
                SupportsProcesses = true,
                ShowProcesses = _showGpuProcesses,
            };
            gpu.PropertyChanged += OnGpuGaugeChanged;
            items.Add(gpu);
        }
        items.Add(new GaugeViewModel("disk", "Disk", DiskColor));
        items.Add(new GaugeViewModel("net", "Ağ", NetColor) { SecondaryAccent = UploadColor, Unit = "Mbps" });

        // Kayıtlı sıraya göre diz; kayıtta olmayan (yeni) kadranlar varsayılan sırayla sona eklenir.
        var rank = _savedOrder.Select((key, idx) => (key, idx)).DistinctBy(x => x.key).ToDictionary(x => x.key, x => x.idx);
        Gauges.Clear();
        foreach (var item in items.OrderBy(it => rank.GetValueOrDefault(it.Key, int.MaxValue)))
            Gauges.Add(item);
        UpdateHeader();
    }

    /// <summary>
    /// İşlemciye gömülü ekran kartı (az ayrılmış belleği olan), yanında ayrı bir ekran kartı
    /// varsa gösterilmez. Tek kart varsa (ör. yalnızca Intel) o her zaman gösterilir.
    /// Veri API'de yine yayınlanır; bu yalnızca masaüstü görünüm tercihi.
    /// </summary>
    private static bool IsIntegratedBesideDiscrete(IReadOnlyList<GpuMetrics> gpus, int index)
    {
        const long DiscreteMinBytes = 512L * 1024 * 1024;
        return gpus[index].DedicatedTotalBytes < DiscreteMinBytes
            && gpus.Any(g => g.DedicatedTotalBytes >= DiscreteMinBytes);
    }

    /// <summary>Bir ekran kartı kadranındaki düğmeye basılınca hepsi aynı duruma gelir ve tercih kaydedilir.</summary>
    private void OnGpuGaugeChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(GaugeViewModel.ShowProcesses) || sender is not GaugeViewModel changed) return;
        if (changed.ShowProcesses == _showGpuProcesses) return;
        _showGpuProcesses = changed.ShowProcesses;
        foreach (var g in Gauges.OfType<GaugeViewModel>().Where(g => g.SupportsProcesses))
            g.ShowProcesses = _showGpuProcesses;
        _saveShowGpuProcesses(_showGpuProcesses);
    }

    private static string ProcessText(GpuMetrics gpu) =>
        gpu.Processes is { Count: > 0 } list
            ? "▸ " + string.Join(", ", list.Select(p => p.Name))
            : "Kullanan program yok";

    private void Apply(MetricsSnapshot s)
    {
        EnsureGauges(s);
        foreach (var g in Gauges.OfType<GaugeViewModel>())
        {
            switch (g.Key)
            {
                case "cpu":
                    g.Subtitle = _source.SystemInfo is { } info ? ShortCpuName(info.CpuName) : "";
                    SetPercent(g, s.Cpu.UsagePercent);
                    g.DetailText = s.Cpu.FrequencyMHz is double f ? $"{f / 1000:0.00} GHz" : "";
                    g.Temperature = s.Cpu.TemperatureC ?? double.NaN;
                    break;

                case "ram":
                    SetPercent(g, s.Memory.UsagePercent);
                    g.DetailText = $"{Gb(s.Memory.UsedBytes):0.0} / {Gb(s.Memory.TotalBytes):0.0} GB";
                    break;

                case "disk":
                    SetPercent(g, s.Disk.ActivePercent);
                    g.DetailText = $"Oku {Rate(s.Disk.ReadBytesPerSec)} · Yaz {Rate(s.Disk.WriteBytesPerSec)}";
                    break;

                case "net":
                    ApplyNetwork(g, s.Network);
                    break;

                case var k when k.StartsWith("gpu") && int.TryParse(k[3..], out var i) && i < s.Gpus.Count:
                    var gpu = s.Gpus[i];
                    SetPercent(g, gpu.UsagePercent);
                    g.Temperature = gpu.TemperatureC ?? double.NaN;
                    g.ProcessText = ProcessText(gpu);
                    g.DetailText = gpu.DedicatedTotalBytes >= 256L * 1024 * 1024
                        ? $"VRAM {Gb(gpu.DedicatedUsedBytes):0.0} / {Gb(gpu.DedicatedTotalBytes):0.0} GB"
                        : $"Paylaşımlı bellek {Gb(gpu.SharedUsedBytes):0.0} GB";
                    break;
            }
        }
    }

    private static void SetPercent(GaugeViewModel g, double pct)
    {
        g.Value = pct;
        g.ValueText = pct.ToString("0", CultureInfo.CurrentCulture);
    }

    /// <summary>
    /// Ağ göstergesi hız testi sitelerindeki gibi sabit, doğrusal olmayan bir ölçek kullanır:
    /// her büyük çizgi aralığı bir sonraki durağa kadar eşit yer kaplar. Böylece 50 Kbps de
    /// 500 Mbps de okunabilir ve ölçek hiç zıplamaz.
    /// Değerler üstel ortalama ile yumuşatılır (anlık patlamalar ibreyi titretmesin).
    /// </summary>
    private void ApplyNetwork(GaugeViewModel g, NetworkMetrics n)
    {
        var down = n.DownloadBytesPerSec * 8 / 1_000_000;
        var up = n.UploadBytesPerSec * 8 / 1_000_000;

        _downSmooth = Smooth(_downSmooth, down);
        _upSmooth = Smooth(_upSmooth, up);

        g.Maximum = 100;
        g.ScaleLabels = NetLabels;
        g.Value = NetPosition(_downSmooth.Value);
        g.SecondaryValue = NetPosition(_upSmooth.Value);
        (g.ValueText, g.Unit) = SpeedParts(_downSmooth.Value);
        g.Subtitle = "indirme · yükleme (ince)";
        g.DetailText = $"↓ {Speed(_downSmooth.Value)}   ↑ {Speed(_upSmooth.Value)}";
    }

    private const double SmoothingFactor = 0.3; // 0..1 — küçük = daha sakin, büyük = daha hızlı tepki
    private static readonly double[] NetStopsMbps = [0, 0.1, 0.5, 1, 5, 10, 25, 50, 100, 250, 1000];
    private static readonly string[] NetLabels =
        NetStopsMbps.Select(v => v.ToString("0.#", CultureInfo.CurrentCulture)).ToArray();
    private double? _downSmooth;
    private double? _upSmooth;

    private static double Smooth(double? previous, double current) =>
        previous is double p ? p + SmoothingFactor * (current - p) : current;

    /// <summary>Mbps değerini 0..100 kadran konumuna çevirir (durak başına 10 birim).</summary>
    private static double NetPosition(double mbps)
    {
        for (var i = 0; i < NetStopsMbps.Length - 1; i++)
        {
            var (lo, hi) = (NetStopsMbps[i], NetStopsMbps[i + 1]);
            if (mbps < hi) return (i + Math.Max(0, mbps - lo) / (hi - lo)) * 10;
        }
        return 100;
    }

    private static (string Value, string Unit) SpeedParts(double mbps) => mbps switch
    {
        < 1 => ((mbps * 1000).ToString("0", CultureInfo.CurrentCulture), "Kbps"),
        < 10 => (mbps.ToString("0.0", CultureInfo.CurrentCulture), "Mbps"),
        _ => (mbps.ToString("0", CultureInfo.CurrentCulture), "Mbps"),
    };

    private static string Speed(double mbps) => SpeedParts(mbps) is var (v, u) ? $"{v} {u}" : "";

    private static double Gb(long bytes) => bytes / 1024d / 1024 / 1024;

    private static string Rate(double bytesPerSec) => bytesPerSec switch
    {
        >= 1024 * 1024 => $"{bytesPerSec / 1024 / 1024:0.0} MB/s",
        >= 1024 => $"{bytesPerSec / 1024:0} KB/s",
        _ => $"{bytesPerSec:0} B/s",
    };

    private static string ShortCpuName(string name) => name
        .Replace("(R)", "").Replace("(TM)", "").Replace("CPU", "").Replace("  ", " ").Trim();

    private static string ShortGpuName(string name) => name
        .Replace("NVIDIA ", "").Replace("(R)", "").Replace("AMD ", "").Trim();
}
