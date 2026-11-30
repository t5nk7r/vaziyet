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

    public string Subtitle { get => _subtitle; set => Set(ref _subtitle, value); }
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
