using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Windows;
using Vaziyet.Collector.Windows;
using Vaziyet.Core;
using Vaziyet.Core.Diagnostics;
using Vaziyet.Core.Models;
using Vaziyet.Core.Remote;
using Vaziyet.Desktop.ViewModels;
using Vaziyet.Server;

namespace Vaziyet.Desktop;

/// <summary>
/// Kullanım:
///   Vaziyet.exe                                  → bu bilgisayarı izle (+ tablet/telefon için yayın)
///   Vaziyet.exe --minimized                      → pencere açmadan sistem tepsisinde başla (Windows açılışı)
///   Vaziyet.exe --remote http://192.168.1.20:5100 --token GIZLI
///                                                → başka bir bilgisayarın ajanını izle
///
/// Pencere kapatılınca program kapanmaz, sistem tepsisine iner (ölçüm ve yayın sürer);
/// tamamen kapatmak için tepsi simgesinin menüsünden "Çıkış".
/// Bu bilgisayarı izleyen kopyadan yalnızca bir tane çalışır: ikinci açılış, açık olanın penceresini öne getirir.
/// </summary>
public partial class App : Application, ISettingsHost
{
    // Aynı kullanıcı oturumunda tek kopya ve kopyalar arası sinyaller
    private const string InstanceMutexName = @"Local\Vaziyet.Instance";
    private const string ShowSignalName = @"Local\Vaziyet.Show";
    private const string ExitSignalName = @"Local\Vaziyet.Exit"; // kurulum betiği güncellemeden önce kullanır

    private IMetricsSource? _source;
    private MetricsServer? _server;
    private TrayIcon? _tray;
    private Mutex? _instance;
    private EventWaitHandle? _showSignal;
    private EventWaitHandle? _exitSignal;
    private bool _exiting;
    private AppSettings _settings = new();
    private MainViewModel? _vm;
    private SettingsWindow? _settingsWindow;

    public AppSettings Settings => _settings;
    public bool IsLocal => _source is WindowsMetricsCollector;

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        // Ayarlarla aynı klasör (%APPDATA%\Vaziyet). %LOCALAPPDATA%\Vaziyet kurulum aracının klasörü;
        // kaldırma/güncellemede oradaki dosyalar silinebilir.
        Log.Initialize(Path.GetDirectoryName(AppSettings.FilePath)!);
        HookCrashHandlers();
        Log.Info($"Vaziyet {AppVersion} başlıyor · .NET {Environment.Version} · {Environment.ProcessPath}" +
                 (e.Args.Length > 0 ? $" · bağımsız değişkenler: {RedactArgs(e.Args)}" : ""));

        var settings = _settings = AppSettings.Load();
        var remote = Arg(e.Args, "--remote");
        var startHidden = e.Args.Contains(AutoStart.MinimizedArg);

        string label;
        if (remote is not null && Uri.TryCreate(remote, UriKind.Absolute, out var uri))
        {
            var rs = new RemoteMetricsSource(uri, Arg(e.Args, "--token"));
            _source = rs;
            label = $"Uzak: {rs.Endpoint.Host}:{rs.Endpoint.Port}";
        }
        else
        {
            if (!ClaimSingleInstance())
            {
                Log.Info("Vaziyet zaten açık; açık olanın penceresi öne getirildi, bu kopya kapanıyor.");
                Shutdown();
                return;
            }
            _source = new WindowsMetricsCollector(TimeSpan.FromMilliseconds(Math.Max(250, settings.IntervalMs)));
            label = "Bu bilgisayar";

            // İlk çalıştırmada Windows açılışında başlatmayı aç; sonrasında kullanıcının tepsi menüsündeki seçimi geçerli.
            if (!settings.AutoStartConfigured)
            {
                try { AutoStart.Set(true); }
                catch (Exception ex) { Log.Warn("Windows açılışında başlatma ayarlanamadı.", ex); }
                settings.AutoStartConfigured = true;
                settings.Save();
            }
            else
            {
                try { AutoStart.RepairIfMoved(); }
                catch (Exception ex) { Log.Warn("Windows açılışında başlatma kaydı güncellenemedi.", ex); }
            }
        }

        var vm = _vm = new MainViewModel(_source, label, settings.GaugeOrder, order =>
        {
            settings.GaugeOrder = order.ToList();
            settings.Save();
        },
        settings.ShowGpuProcesses, show =>
        {
            settings.ShowGpuProcesses = show;
            settings.Save();
        });
        MainWindow = new MainWindow { DataContext = vm };
        MainWindow.Closing += OnMainWindowClosing;
        ((MainWindow)MainWindow).SettingsRequested += (_, _) => OpenSettings();

        _tray = new TrayIcon(ShowMainWindow, OpenSettings, ExitApp);
        _source.SnapshotReceived += (_, s) => Dispatcher.BeginInvoke(() => UpdateTrayText(s));

        if (!startHidden) MainWindow.Show();

        await _source.StartAsync();

        // Yerel ölçüm yapıyorsak, aynı veriyi ağ API'si olarak da yayınla (tablet/telefon için).
        await ApplyServerSettingsAsync();
    }

    /// <summary>Yayın sunucusunu (yeniden) başlatır: erişim aç/kapa ve anahtar değişikliklerinde çağrılır.</summary>
    public async Task ApplyServerSettingsAsync()
    {
        if (_source is not WindowsMetricsCollector || _vm is null) return;
        var settings = _settings;

        if (_server is not null)
        {
            await _server.DisposeAsync(); // açık bağlantılar kapanır; tablet yeniden bağlanır (gerekirse yeni anahtarı ister)
            _server = null;
        }
        if (!settings.Server.Enabled)
        {
            _vm.ServerText = "Yayın kapalı";
            return;
        }

        try
        {
            // Ağa açıkken anahtar şart: yoksa okunması kolay bir tane üretip kaydet.
            if (settings.Server.AllowRemote && string.IsNullOrWhiteSpace(settings.Server.AccessToken))
            {
                settings.Server.AccessToken = MetricsServer.GenerateAccessToken();
                settings.Save();
            }

            var options = settings.Server.ToOptions();
            options.LayoutProvider = () => settings.GaugeOrder; // tablet de masaüstündeki sırayı kullansın
            var server = new MetricsServer(_source, options);
            await server.StartAsync();
            _server = server;

            var lan = server.LanUrls();
            Log.Info(settings.Server.AllowRemote
                ? $"Yayın başladı: ağa açık, port {settings.Server.Port} ({(lan.Count > 0 ? string.Join(", ", lan) : "ağ adresi yok")})"
                : $"Yayın başladı: yalnızca bu bilgisayar, port {settings.Server.Port}");
            _vm.ServerText = settings.Server.AllowRemote
                ? $"Tablet / telefon tarayıcısı: {(lan.Count > 0 ? string.Join("  ", lan) : $"port {settings.Server.Port}")}   ·   Anahtar: {settings.Server.AccessToken}"
                : "Tablet / telefondan izleme kapalı · ⚙ Ayarlar'dan açılabilir";
        }
        catch (Exception ex)
        {
            Log.Error($"Yayın başlatılamadı (port {settings.Server.Port}; başka bir program kullanıyor olabilir).", ex);
            _vm.ServerText = $"Yayın başlatılamadı: {ex.Message}";
        }
    }

    private static string AppVersion =>
        (typeof(App).Assembly.GetCustomAttributes(typeof(AssemblyInformationalVersionAttribute), false)
            .FirstOrDefault() as AssemblyInformationalVersionAttribute)?.InformationalVersion.Split('+')[0] ?? "?";

    /// <summary>Günlüğe anahtar yazılmasın: --token değerini gizler.</summary>
    private static string RedactArgs(string[] args) =>
        string.Join(' ', args.Select((a, i) => i > 0 && args[i - 1] == "--token" ? "***" : a));

    private bool _crashNoticeShown;

    /// <summary>Beklenmeyen hatalar günlüğe yazılır; arayüz hatalarında program açık kalır ve kullanıcı bir kez bilgilendirilir.</summary>
    private void HookCrashHandlers()
    {
        DispatcherUnhandledException += (_, e) =>
        {
            Log.Error("Beklenmeyen hata (arayüz); program çalışmaya devam ediyor.", e.Exception);
            e.Handled = true;
            if (_crashNoticeShown) return;
            _crashNoticeShown = true;
            MessageBox.Show(
                $"Vaziyet'te beklenmeyen bir hata oluştu; program çalışmaya devam ediyor.\n\nAyrıntılar kayıt dosyasına yazıldı:\n{Log.FilePath}",
                "Vaziyet", MessageBoxButton.OK, MessageBoxImage.Warning);
        };
        AppDomain.CurrentDomain.UnhandledException += (_, e) =>
            Log.Error("Beklenmeyen hata; program kapanıyor.", e.ExceptionObject as Exception);
        TaskScheduler.UnobservedTaskException += (_, e) =>
        {
            Log.Once($"task:{e.Exception.InnerException?.Message}", "Arka plan işinde gözden kaçan hata.", e.Exception);
            e.SetObserved();
        };
    }

    public void ApplyInterval()
    {
        if (_source is WindowsMetricsCollector c)
            c.Interval = TimeSpan.FromMilliseconds(Math.Max(250, _settings.IntervalMs));
    }

    private void OpenSettings()
    {
        if (_exiting) return;
        if (_settingsWindow is { } open)
        {
            open.Activate();
            return;
        }
        var w = new SettingsWindow(this);
        if (MainWindow is { IsVisible: true }) w.Owner = MainWindow;
        else w.WindowStartupLocation = WindowStartupLocation.CenterScreen;
        w.Closed += (_, _) => _settingsWindow = null;
        _settingsWindow = w;
        w.Show();
    }

    /// <summary>
    /// İlk kopya mıyız? Değilsek açık olana "pencereni göster" der ve false döner.
    /// İlk kopya, diğer kopyalardan ve kurulum betiğinden gelen sinyalleri dinlemeye başlar.
    /// </summary>
    private bool ClaimSingleInstance()
    {
        _instance = new Mutex(true, InstanceMutexName, out var first);
        if (!first)
        {
            try { using var show = EventWaitHandle.OpenExisting(ShowSignalName); show.Set(); } catch { }
            _instance.Dispose();
            _instance = null;
            return false;
        }

        _showSignal = new EventWaitHandle(false, EventResetMode.AutoReset, ShowSignalName);
        _exitSignal = new EventWaitHandle(false, EventResetMode.AutoReset, ExitSignalName);
        var listener = new Thread(() =>
        {
            var handles = new WaitHandle[] { _showSignal, _exitSignal };
            while (true)
            {
                int which;
                try { which = WaitHandle.WaitAny(handles); }
                catch (ObjectDisposedException) { return; }
                if (which == 0) Dispatcher.BeginInvoke(ShowMainWindow);
                else { Dispatcher.BeginInvoke(ExitApp); return; }
            }
        }) { IsBackground = true, Name = "Vaziyet sinyalleri" };
        listener.Start();
        return true;
    }

    private void OnMainWindowClosing(object? sender, CancelEventArgs e)
    {
        if (_exiting) return;
        // Kapat düğmesi programı sonlandırmaz: tepside çalışmaya devam eder (tablet veri almaya devam eder).
        e.Cancel = true;
        MainWindow.Hide();
        _tray?.ShowHiddenHint();
    }

    private void ShowMainWindow()
    {
        if (MainWindow is null || _exiting) return;
        MainWindow.Show();
        if (MainWindow.WindowState == WindowState.Minimized) MainWindow.WindowState = WindowState.Normal;
        MainWindow.Activate();
    }

    private void ExitApp()
    {
        if (_exiting) return;
        _exiting = true;
        _settingsWindow?.Close();
        MainWindow?.Close();
        Shutdown();
    }

    private void UpdateTrayText(MetricsSnapshot s)
    {
        if (_tray is null) return;
        var c = CultureInfo.CurrentCulture;
        _tray.Text = $"Vaziyet\nİşlemci %{s.Cpu.UsagePercent.ToString("0", c)} · Bellek %{s.Memory.UsagePercent.ToString("0", c)}"
            + (s.Cpu.TemperatureC is double t ? $" · {t.ToString("0", c)} °C" : "");
    }

    protected override void OnExit(ExitEventArgs e)
    {
        if (_source is not null) Log.Info("Vaziyet kapanıyor.");
        _tray?.Dispose();
        // UI thread'ini kilitlememek için kapatmayı arka planda bekle.
        Task.Run(async () =>
        {
            if (_server is not null) await _server.DisposeAsync();
            if (_source is not null) await _source.DisposeAsync();
        }).Wait(TimeSpan.FromSeconds(3));
        _showSignal?.Dispose();
        _exitSignal?.Dispose();
        if (_instance is not null)
        {
            try { _instance.ReleaseMutex(); } catch { }
            _instance.Dispose();
        }
        base.OnExit(e);
    }

    private static string? Arg(string[] args, string name)
    {
        var i = Array.IndexOf(args, name);
        return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
    }
}
