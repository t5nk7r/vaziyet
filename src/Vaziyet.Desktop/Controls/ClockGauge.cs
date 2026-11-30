using System.Globalization;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace Vaziyet.Desktop.Controls;

/// <summary>
/// Analog saat görünümlü gösterge: metal kasa, dakika çizgileri, akrep benzeri ibre,
/// değer kadar aydınlanan çizgiler ve altta dijital okuma.
/// Yeni tasarımlar için aynı özellikleri (Value, Maximum, Title...) kullanan başka bir
/// kontrol yazıp MainWindow'daki DataTemplate'i değiştirmek yeterli.
/// </summary>
public sealed class ClockGauge : FrameworkElement
{
    private const double StartAngle = 135;   // saat 7.30 yönü
    private const double SweepAngle = 270;   // saat 4.30 yönüne kadar
    private const int MajorTicks = 10;
    private const int MinorPerMajor = 5;

    #region Dependency properties

    // İbrenin ekranda gösterilen (animasyonlu) değerleri
    private static readonly DependencyProperty DisplayValueProperty = DependencyProperty.Register(
        "DisplayValue", typeof(double), typeof(ClockGauge),
        new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender));

    private static readonly DependencyProperty DisplaySecondaryProperty = DependencyProperty.Register(
        "DisplaySecondary", typeof(double), typeof(ClockGauge),
        new FrameworkPropertyMetadata(double.NaN, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty ValueProperty = DependencyProperty.Register(
        nameof(Value), typeof(double), typeof(ClockGauge),
        new PropertyMetadata(0.0, (d, e) => ((ClockGauge)d).AnimateTo(DisplayValueProperty, (double)e.NewValue)));

    public static readonly DependencyProperty SecondaryValueProperty = DependencyProperty.Register(
        nameof(SecondaryValue), typeof(double), typeof(ClockGauge),
        new PropertyMetadata(double.NaN, (d, e) => ((ClockGauge)d).AnimateTo(DisplaySecondaryProperty, (double)e.NewValue)));

    /// <summary>°C; NaN ise sıcaklık kadrancığı gizlenir.</summary>
    public static readonly DependencyProperty TemperatureProperty = Reg(nameof(Temperature), double.NaN);
    public static readonly DependencyProperty MaximumProperty = Reg(nameof(Maximum), 100.0);
    /// <summary>Verilirse büyük çizgilerde sayı yerine bu etiketler yazılır (doğrusal olmayan ölçekler için).</summary>
    public static readonly DependencyProperty ScaleLabelsProperty = Reg<IReadOnlyList<string>?>(nameof(ScaleLabels), null);
    public static readonly DependencyProperty TitleProperty = Reg(nameof(Title), "");
    public static readonly DependencyProperty SubtitleProperty = Reg(nameof(Subtitle), "");
    public static readonly DependencyProperty ValueTextProperty = Reg(nameof(ValueText), "");
    public static readonly DependencyProperty UnitProperty = Reg(nameof(Unit), "");
    public static readonly DependencyProperty DetailTextProperty = Reg(nameof(DetailText), "");
    public static readonly DependencyProperty LabelFormatProperty = Reg(nameof(LabelFormat), "0");
    public static readonly DependencyProperty AccentProperty = Reg(nameof(Accent), Color.FromRgb(0x4F, 0xC3, 0xF7));
    public static readonly DependencyProperty SecondaryAccentProperty = Reg(nameof(SecondaryAccent), Color.FromRgb(0xE0, 0xE0, 0xE0));

    private static DependencyProperty Reg<T>(string name, T def) => DependencyProperty.Register(
        name, typeof(T), typeof(ClockGauge),
        new FrameworkPropertyMetadata(def, FrameworkPropertyMetadataOptions.AffectsRender));

    public double Value { get => (double)GetValue(ValueProperty); set => SetValue(ValueProperty, value); }
    public double SecondaryValue { get => (double)GetValue(SecondaryValueProperty); set => SetValue(SecondaryValueProperty, value); }
    public double Temperature { get => (double)GetValue(TemperatureProperty); set => SetValue(TemperatureProperty, value); }
    public IReadOnlyList<string>? ScaleLabels { get => (IReadOnlyList<string>?)GetValue(ScaleLabelsProperty); set => SetValue(ScaleLabelsProperty, value); }
    public double Maximum { get => (double)GetValue(MaximumProperty); set => SetValue(MaximumProperty, value); }
    public string Title { get => (string)GetValue(TitleProperty); set => SetValue(TitleProperty, value); }
    public string Subtitle { get => (string)GetValue(SubtitleProperty); set => SetValue(SubtitleProperty, value); }
    /// <summary>Alt yazı bilgi taşıyorsa (ör. kartı kullanan programlar) daha büyük ve parlak çizilir.</summary>
    public static readonly DependencyProperty SubtitleEmphasisProperty = Reg(nameof(SubtitleEmphasis), false);
    public bool SubtitleEmphasis { get => (bool)GetValue(SubtitleEmphasisProperty); set => SetValue(SubtitleEmphasisProperty, value); }
    public string ValueText { get => (string)GetValue(ValueTextProperty); set => SetValue(ValueTextProperty, value); }
    public string Unit { get => (string)GetValue(UnitProperty); set => SetValue(UnitProperty, value); }
    public string DetailText { get => (string)GetValue(DetailTextProperty); set => SetValue(DetailTextProperty, value); }
    public string LabelFormat { get => (string)GetValue(LabelFormatProperty); set => SetValue(LabelFormatProperty, value); }
    public Color Accent { get => (Color)GetValue(AccentProperty); set => SetValue(AccentProperty, value); }
    public Color SecondaryAccent { get => (Color)GetValue(SecondaryAccentProperty); set => SetValue(SecondaryAccentProperty, value); }

    #endregion

    private void AnimateTo(DependencyProperty display, double target)
    {
        if (double.IsNaN(target)) { BeginAnimation(display, null); SetValue(display, double.NaN); return; }
        var from = (double)GetValue(display);
        if (double.IsNaN(from)) SetValue(display, 0.0);
        BeginAnimation(display, new DoubleAnimation(target, TimeSpan.FromMilliseconds(700))
        {
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut },
        });
    }

    // ---- Sabit çizim kaynakları ----
    internal static readonly Typeface TitleFace = new(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal);
    internal static readonly Typeface LabelFace = new(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);
    internal static readonly Typeface DigitFace = new(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.Light, FontStretches.Normal);
    internal static readonly Brush DimText = Freeze(new SolidColorBrush(Color.FromRgb(0x8A, 0x93, 0xA6)));
    internal static readonly Brush BrightText = Freeze(new SolidColorBrush(Color.FromRgb(0xEC, 0xEF, 0xF4)));
    internal static readonly Brush TickOff = Freeze(new SolidColorBrush(Color.FromRgb(0x3A, 0x41, 0x52)));
    internal static readonly Color Danger = Color.FromRgb(0xFF, 0x52, 0x52);

    private static T Freeze<T>(T f) where T : Freezable { f.Freeze(); return f; }

    protected override Size MeasureOverride(Size available)
    {
        var s = Math.Min(
            double.IsInfinity(available.Width) ? 260 : available.Width,
            double.IsInfinity(available.Height) ? 260 : available.Height);
        return new Size(s, s);
    }

    protected override void OnRender(DrawingContext dc)
    {
        var size = Math.Min(ActualWidth, ActualHeight);
        if (size < 40) return;
        var r = size / 2;
        var c = new Point(ActualWidth / 2, ActualHeight / 2);
        var dip = VisualTreeHelper.GetDpi(this).PixelsPerDip;

        var max = Maximum > 0 ? Maximum : 100;
        var v = (double)GetValue(DisplayValueProperty);
        var ratio = Math.Clamp(v / max, 0, 1);
        var sec = (double)GetValue(DisplaySecondaryProperty);
        var accent = ratio >= 0.9 ? Danger : Accent;

        // 1) Kasa (bezel) ve kadran
        DrawCase(dc, c, r);

        // 2) Değer yayı (arka iz + parlayan dolgu)
        var arcR = r * 0.80;
        DrawArc(dc, c, arcR, StartAngle, SweepAngle, new Pen(TickOff, r * 0.035) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round });
        if (ratio > 0.002)
        {
            var glow = new SolidColorBrush(Color.FromArgb(0x40, accent.R, accent.G, accent.B));
            DrawArc(dc, c, arcR, StartAngle, SweepAngle * ratio, new Pen(glow, r * 0.09) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round });
            DrawArc(dc, c, arcR, StartAngle, SweepAngle * ratio, new Pen(new SolidColorBrush(accent), r * 0.035) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round });
        }

        // 3) Saat çizgileri: değerin geçtiği çizgiler renklenir
        var lit = new SolidColorBrush(accent);
        var total = MajorTicks * MinorPerMajor;
        for (var i = 0; i <= total; i++)
        {
            var t = (double)i / total;
            var major = i % MinorPerMajor == 0;
            var a = Deg(StartAngle + SweepAngle * t);
            var inner = major ? r * 0.855 : r * 0.875;
            var outer = r * 0.905;
            var pen = new Pen(t <= ratio + 1e-6 && ratio > 0 ? lit : TickOff, major ? r * 0.022 : r * 0.010);
            dc.DrawLine(pen, Polar(c, inner, a), Polar(c, outer, a));

            if (major)
            {
                var labels = ScaleLabels;
                var majorIndex = i / MinorPerMajor;
                var label = labels is not null && majorIndex < labels.Count
                    ? labels[majorIndex]
                    : (max * t).ToString(LabelFormat, CultureInfo.CurrentCulture);
                var ft = Text(label, LabelFace, r * 0.085, DimText, dip);
                var p = Polar(c, r * 0.68, a);
                dc.DrawText(ft, new Point(p.X - ft.Width / 2, p.Y - ft.Height / 2));
            }
        }

        // 4) Dijital okuma (göbeğin altında)
        var digits = Text(ValueText, DigitFace, r * 0.24, BrightText, dip);
        var unit = Text(Unit, LabelFace, r * 0.085, new SolidColorBrush(Accent), dip);
        var w = digits.Width + r * 0.03 + unit.Width;
        var baseY = c.Y + r * 0.12;
        dc.DrawText(digits, new Point(c.X - w / 2, baseY));
        dc.DrawText(unit, new Point(c.X - w / 2 + digits.Width + r * 0.03, baseY + digits.Baseline - unit.Baseline));
        if (!string.IsNullOrEmpty(DetailText))
        {
            var det = Text(DetailText, LabelFace, r * 0.06, DimText, dip, r * 0.8);
            dc.DrawText(det, new Point(c.X - det.Width / 2, c.Y + r * 0.42));
        }

        // 5) Başlık: kadranın alt boşluğunda, saatlerdeki marka yazısı gibi (ibre buraya uğramaz)
        var title = Text(Title.ToUpper(CultureInfo.CurrentCulture), TitleFace, r * 0.095, new SolidColorBrush(Accent), dip);
        dc.DrawText(title, new Point(c.X - title.Width / 2, c.Y + r * 0.60));
        if (!string.IsNullOrEmpty(Subtitle))
        {
            // Vurgulu alt yazı (ör. ekran kartını kullanan programlar): daha büyük, parlak ve vurgu renginde
            var sub = SubtitleEmphasis
                ? Text(Subtitle, TitleFace, r * 0.075, new SolidColorBrush(Accent), dip, r * 0.9)
                : Text(Subtitle, LabelFace, r * 0.06, DimText, dip, r * 0.8);
            dc.DrawText(sub, new Point(c.X - sub.Width / 2, c.Y + r * 0.73));
        }

        // 6) Sıcaklık: saatlerdeki küçük yardımcı kadran (komplikasyon) gibi, üst ortada
        if (!double.IsNaN(Temperature))
            DrawTemperatureDial(dc, new Point(c.X, c.Y - r * 0.40), r * 0.20, Temperature, dip);

        // 7) İbreler: ikincil (ince) önce, ana ibre üstte
        if (!double.IsNaN(sec))
            DrawHand(dc, c, r, Math.Clamp(sec / max, 0, 1), SecondaryAccent, r * 0.018, 0.66);
        DrawHand(dc, c, r, ratio, accent, r * 0.032, 0.76);

        // 8) Merkez göbeği
        DrawHub(dc, c, r, accent);
    }

    // ---- Ortak çizim parçaları (AnalogClock da kullanır: tüm kadranlar aynı ailede görünsün) ----

    internal static void DrawCase(DrawingContext dc, Point c, double r)
    {
        var bezel = new LinearGradientBrush(Color.FromRgb(0x4A, 0x51, 0x60), Color.FromRgb(0x14, 0x16, 0x1B), 60);
        dc.DrawEllipse(bezel, null, c, r, r);
        dc.DrawEllipse(null, new Pen(new SolidColorBrush(Color.FromArgb(0x60, 0, 0, 0)), r * 0.02), c, r * 0.955, r * 0.955);
        var face = new RadialGradientBrush(Color.FromRgb(0x23, 0x29, 0x37), Color.FromRgb(0x0C, 0x0E, 0x13))
        {
            GradientOrigin = new Point(0.5, 0.35), Center = new Point(0.5, 0.4), RadiusX = 0.7, RadiusY = 0.7,
        };
        dc.DrawEllipse(face, null, c, r * 0.93, r * 0.93);
    }

    internal static void DrawHub(DrawingContext dc, Point c, double r, Color accent)
    {
        var cap = new RadialGradientBrush(Color.FromRgb(0x6B, 0x73, 0x85), Color.FromRgb(0x1A, 0x1D, 0x24));
        dc.DrawEllipse(cap, new Pen(new SolidColorBrush(Color.FromArgb(0x80, 0, 0, 0)), 1), c, r * 0.075, r * 0.075);
        dc.DrawEllipse(new SolidColorBrush(accent), null, c, r * 0.028, r * 0.028);
    }

    /// <summary>0–100 °C ölçekli mini kadran; renk sıcaklığa göre yeşil → sarı → kırmızı.</summary>
    private static void DrawTemperatureDial(DrawingContext dc, Point c, double r, double celsius, double dip)
    {
        var color = celsius switch
        {
            < 60 => Color.FromRgb(0x69, 0xF0, 0xAE),
            < 80 => Color.FromRgb(0xFF, 0xD5, 0x4F),
            _ => Danger,
        };
        var ratio = Math.Clamp(celsius / 100.0, 0, 1);

        dc.DrawEllipse(new SolidColorBrush(Color.FromArgb(0xA0, 0x08, 0x0A, 0x0E)),
            new Pen(new SolidColorBrush(Color.FromRgb(0x2A, 0x30, 0x3D)), r * 0.06), c, r, r);
        DrawArc(dc, c, r * 0.78, StartAngle, SweepAngle, new Pen(TickOff, r * 0.12));
        if (ratio > 0)
            DrawArc(dc, c, r * 0.78, StartAngle, SweepAngle * ratio,
                new Pen(new SolidColorBrush(color), r * 0.12) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round });

        var num = Text($"{celsius:0}", TitleFace, r * 0.62, BrightText, dip);
        dc.DrawText(num, new Point(c.X - num.Width / 2, c.Y - num.Height / 2 - r * 0.06));
        var lbl = Text("°C", LabelFace, r * 0.34, new SolidColorBrush(color), dip);
        dc.DrawText(lbl, new Point(c.X - lbl.Width / 2, c.Y + r * 0.38));
    }

    private static void DrawHand(DrawingContext dc, Point c, double r, double ratio, Color color, double width, double length)
        => DrawHandAt(dc, c, r, StartAngle + SweepAngle * ratio, color, width, length);

    /// <summary>Açı derece cinsinden, ekran koordinatında (0° = saat 3, saat yönünde artar).</summary>
    internal static void DrawHandAt(DrawingContext dc, Point c, double r, double angleDeg, Color color, double width, double length, double tailLength = 0.16)
    {
        var a = Deg(angleDeg);
        var dir = new Vector(Math.Cos(a), Math.Sin(a));
        var normal = new Vector(-dir.Y, dir.X);
        var tip = c + dir * r * length;
        var tail = c - dir * r * tailLength;
        var baseL = c + normal * width;
        var baseR = c - normal * width;

        var g = new StreamGeometry();
        using (var ctx = g.Open())
        {
            ctx.BeginFigure(tail + normal * width * 0.6, true, true);
            ctx.LineTo(baseL, true, true);
            ctx.LineTo(tip + normal * width * 0.12, true, true);
            ctx.LineTo(tip - normal * width * 0.12, true, true);
            ctx.LineTo(baseR, true, true);
            ctx.LineTo(tail - normal * width * 0.6, true, true);
        }
        g.Freeze();

        // gölge
        dc.PushTransform(new TranslateTransform(r * 0.012, r * 0.02));
        dc.DrawGeometry(new SolidColorBrush(Color.FromArgb(0x70, 0, 0, 0)), null, g);
        dc.Pop();

        var brush = new LinearGradientBrush(
            Color.FromRgb((byte)(color.R * 0.55), (byte)(color.G * 0.55), (byte)(color.B * 0.55)), color,
            new Point(0.5, 0.5) - dir * 0.5, new Point(0.5, 0.5) + dir * 0.5);
        dc.DrawGeometry(brush, null, g);
    }

    internal static void DrawArc(DrawingContext dc, Point c, double radius, double startDeg, double sweepDeg, Pen pen)
    {
        if (sweepDeg <= 0) return;
        var start = Polar(c, radius, Deg(startDeg));
        var end = Polar(c, radius, Deg(startDeg + sweepDeg));
        var g = new StreamGeometry();
        using (var ctx = g.Open())
        {
            ctx.BeginFigure(start, false, false);
            ctx.ArcTo(end, new Size(radius, radius), 0, sweepDeg > 180, SweepDirection.Clockwise, true, false);
        }
        g.Freeze();
        dc.DrawGeometry(null, pen, g);
    }

    internal static double Deg(double d) => d * Math.PI / 180;
    internal static Point Polar(Point c, double radius, double rad) => new(c.X + radius * Math.Cos(rad), c.Y + radius * Math.Sin(rad));

    internal static FormattedText Text(string s, Typeface face, double size, Brush brush, double dip, double maxWidth = 0)
    {
        var ft = new FormattedText(s ?? "", CultureInfo.CurrentCulture, FlowDirection.LeftToRight, face, Math.Max(1, size), brush, dip);
        if (maxWidth > 0) { ft.MaxTextWidth = maxWidth; ft.MaxLineCount = 1; ft.Trimming = TextTrimming.CharacterEllipsis; }
        return ft;
    }
}
