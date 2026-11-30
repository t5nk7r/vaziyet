using Velopack;

namespace Vaziyet.Desktop;

/// <summary>
/// Giriş noktası. Kurulum aracı (Velopack) kurulum/kaldırma/güncelleme sırasında programı özel
/// bağımsız değişkenlerle çalıştırır; <c>VelopackApp.Run()</c> bunları yakalayıp işini yapar ve
/// süreci kapatır. Normal açılışta hiçbir şey yapmadan WPF uygulamasına geçilir.
/// </summary>
public static class Program
{
    [STAThread]
    public static void Main(string[] args)
    {
        VelopackApp.Build()
            // Kaldırılırken Windows açılışında başlatma kaydını da sil (yalnızca bu kopyayı gösteriyorsa).
            .OnBeforeUninstallFastCallback(_ =>
            {
                try { if (AutoStart.IsEnabled) AutoStart.Set(false); } catch { }
            })
            .Run();

        var app = new App();
        app.InitializeComponent();
        app.Run();
    }
}
