using System.Windows.Media;

namespace Vaziyet.Desktop.ViewModels;

/// <summary>
/// Bir göstergenin tasarımdan bağımsız durumu. Saat tasarımı da, ileride yazılacak
/// başka tasarımlar da (çubuk, halka, sayısal...) aynı ViewModel'e bağlanır.
/// </summary>
public sealed class GaugeViewModel(string key, string title, Color accent) : DashboardItem(key)
{
    private string _subtitle = "";
    private double _value;
    private double _secondaryValue = double.NaN;
    private double _maximum = 100;
    private string _valueText = "–";
    private string _unit = "%";
    private string _detailText = "";
    private string _labelFormat = "0";
    private double _temperature = double.NaN;

    public string Title { get; } = title;
    public Color Accent { get; } = accent;
    public Color SecondaryAccent { get; init; } = Color.FromRgb(0xE0, 0xE0, 0xE0);

    /// <summary>Kadranda görünen alt yazı: program listesi açıksa onu, değilse asıl alt yazıyı (ör. kart adı) gösterir.</summary>
    public string Subtitle
    {
        get => ShowProcesses && SupportsProcesses ? _processText : _subtitle;
        set => Set(ref _subtitle, value);
    }

    /// <summary>Bu kadran "kartı kullanan programlar" düğmesini gösterir mi (yalnızca ekran kartları).</summary>
    public bool SupportsProcesses { get; init; }

    /// <summary>Küçük düğmenin durumu; tüm ekran kartı kadranlarında ortak, ayarlara kaydedilir.</summary>
    public bool ShowProcesses
    {
        get => _showProcesses;
        set
        {
            if (!Set(ref _showProcesses, value)) return;
            Notify(nameof(Subtitle));
            Notify(nameof(SubtitleEmphasis));
        }
    }

    /// <summary>Program listesi gösterilirken alt yazı vurgulu (büyük, parlak) çizilir.</summary>
    public bool SubtitleEmphasis => ShowProcesses && SupportsProcesses;
    private bool _showProcesses;

    /// <summary>"▸ steam, chrome" ya da "Kullanan program yok".</summary>
    public string ProcessText
    {
        get => _processText;
        set { if (Set(ref _processText, value)) Notify(nameof(Subtitle)); }
    }
    private string _processText = "";
    public double Value { get => _value; set => Set(ref _value, value); }
    public double SecondaryValue { get => _secondaryValue; set => Set(ref _secondaryValue, value); }
    public double Maximum { get => _maximum; set => Set(ref _maximum, value); }
    public string ValueText { get => _valueText; set => Set(ref _valueText, value); }
    public string Unit { get => _unit; set => Set(ref _unit, value); }
    public string DetailText { get => _detailText; set => Set(ref _detailText, value); }
    public string LabelFormat { get => _labelFormat; set => Set(ref _labelFormat, value); }
    /// <summary>Doğrusal olmayan ölçekler için büyük çizgi etiketleri (11 adet); null ise 0..Maximum.</summary>
    public IReadOnlyList<string>? ScaleLabels { get => _scaleLabels; set => Set(ref _scaleLabels, value); }
    private IReadOnlyList<string>? _scaleLabels;

    /// <summary>°C, okunamıyorsa NaN.</summary>
    public double Temperature { get => _temperature; set => Set(ref _temperature, value); }
}
