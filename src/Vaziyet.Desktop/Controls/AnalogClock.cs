using System.Globalization;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;
using static Vaziyet.Desktop.Controls.ClockGauge;

namespace Vaziyet.Desktop.Controls;

/// <summary>
/// Göstergelerle aynı kasada gerçek bir analog saat: akrep, yelkovan, saniye ibresi,
/// ortada dijital saat, altta tarih ve gün.
/// </summary>
public sealed class AnalogClock : FrameworkElement
{
    public static readonly DependencyProperty AccentProperty = DependencyProperty.Register(
        nameof(Accent), typeof(Color), typeof(AnalogClock),
        new FrameworkPropertyMetadata(Color.FromRgb(0x80, 0xCB, 0xC4), FrameworkPropertyMetadataOptions.AffectsRender));

    public Color Accent { get => (Color)GetValue(AccentProperty); set => SetValue(AccentProperty, value); }

    private readonly DispatcherTimer _timer = new(DispatcherPriority.Render);

    public AnalogClock()
    {
        _timer.Tick += (_, _) => { InvalidateVisual(); AlignTimer(); };
        Loaded += (_, _) => { AlignTimer(); _timer.Start(); };
        Unloaded += (_, _) => _timer.Stop();
    }

    /// <summary>Bir sonraki tik tam saniye başına denk gelsin (ibre saniyeyle aynı anda atlasın).</summary>
    private void AlignTimer() => _timer.Interval = TimeSpan.FromMilliseconds(1000 - DateTime.Now.Millisecond + 5);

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
        var culture = CultureInfo.CurrentCulture;
        var now = DateTime.Now;
        var accent = Accent;
        var accentBrush = new SolidColorBrush(accent);

        DrawCase(dc, c, r);

        // Dakika çizgileri ve saat rakamları (sade kadran: saat çizgileri biraz daha belirgin)
        for (var i = 0; i < 60; i++)
        {
            var hour = i % 5 == 0;
            var a = Deg(-90 + i * 6);
            var pen = new Pen(hour ? DimText : TickOff, hour ? r * 0.022 : r * 0.010);
            dc.DrawLine(pen, Polar(c, hour ? r * 0.855 : r * 0.875, a), Polar(c, r * 0.905, a));
            if (hour && i != 30) // 6'nın yerinde gün adı yazıyor (saatlerdeki tarih penceresi gibi)
            {
                var ft = Text((i == 0 ? 12 : i / 5).ToString(culture), LabelFace, r * 0.095, DimText, dip);
                var p = Polar(c, r * 0.68, a);
                dc.DrawText(ft, new Point(p.X - ft.Width / 2, p.Y - ft.Height / 2));
            }
        }

        // Sade kadran: saati ibreler söyler; altta yalnızca tarih ve gün
        var date = Text(now.ToString("d MMMM yyyy", culture), LabelFace, r * 0.085, BrightText, dip, r * 0.9);
        dc.DrawText(date, new Point(c.X - date.Width / 2, c.Y + r * 0.40));

        var day = Text(now.ToString("dddd", culture).ToUpper(culture), TitleFace, r * 0.095, accentBrush, dip);
        dc.DrawText(day, new Point(c.X - day.Width / 2, c.Y + r * 0.60));

        // İbreler: akrep, yelkovan, saniye
        var minutes = now.Minute + now.Second / 60.0;
        var hours = now.Hour % 12 + minutes / 60.0;
        var handColor = Color.FromRgb(0xEC, 0xEF, 0xF4);
        DrawHandAt(dc, c, r, -90 + hours * 30, handColor, r * 0.040, 0.48, 0.10);
        DrawHandAt(dc, c, r, -90 + minutes * 6, handColor, r * 0.030, 0.72, 0.12);
        DrawHandAt(dc, c, r, -90 + now.Second * 6, accent, r * 0.012, 0.80, 0.20);

        DrawHub(dc, c, r, accent);
    }
}
