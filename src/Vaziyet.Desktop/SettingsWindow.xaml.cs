using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using QRCoder;
using Vaziyet.Core.Diagnostics;
using Vaziyet.Server;

namespace Vaziyet.Desktop;

/// <summary>Ayarları uygulayan taraf (App). Pencere yalnızca ayarı değiştirip buna haber verir.</summary>
public interface ISettingsHost
{
    AppSettings Settings { get; }

    /// <summary>Bu bilgisayarı mı izliyoruz? (Uzak izleme modunda yayın ayarları geçersiz.)</summary>
    bool IsLocal { get; }

    /// <summary>Yayın sunucusunu güncel ayarlarla yeniden başlatır (erişim aç/kapa, yeni anahtar).</summary>
    Task ApplyServerSettingsAsync();

    /// <summary>Ölçüm aralığını hemen uygular.</summary>
    void ApplyInterval();
}

public partial class SettingsWindow : Window
{
    private readonly ISettingsHost _host;
    private bool _loading;
    private NetworkAccessState? _lastFirewallState;

    public SettingsWindow(ISettingsHost host)
    {
        _host = host;
        InitializeComponent();
        Load();
        Activated += (_, _) => { if (S.Server.AllowRemote) RefreshFirewall(); }; // ayarlardan dönünce durum tazelensin
    }

    private AppSettings S => _host.Settings;

    private void Load()
    {
        _loading = true;
        RemoteBox.IsChecked = S.Server.AllowRemote;
        if (!_host.IsLocal || !S.Server.Enabled)
        {
            RemoteBox.IsEnabled = false;
            RemoteHint.Text = _host.IsLocal
                ? "Yayın ayarlardan tamamen kapatılmış (Server.Enabled)."
                : "Şu an başka bir bilgisayarı izliyorsunuz; bu ayar o bilgisayarın Vaziyet'inden yapılır.";
        }
        AutoStartBox.IsChecked = AutoStart.IsEnabled;
        (S.IntervalMs switch { <= 500 => Interval500, >= 2000 => Interval2000, _ => Interval1000 }).IsChecked = true;
        _loading = false;
        RefreshRemote();
    }

    private void RefreshRemote()
    {
        var on = S.Server.AllowRemote && _host.IsLocal;
        RemotePanel.Visibility = FwBox.Visibility = on ? Visibility.Visible : Visibility.Collapsed;
        if (!on) return;

        var token = S.Server.AccessToken ?? "";
        var urls = MetricsServer.LanUrls(S.Server.Port);
        UrlText.Text = urls.Count > 0 ? string.Join("\n", urls) : $"Ağ bağlantısı bulunamadı (port {S.Server.Port})";
        KeyText.Text = token;
        // Bağlantı adresinin sonundaki #k=… sunucuya hiç gitmez; sayfa anahtarı oradan alıp saklar.
        QrImage.Source = urls.Count > 0 ? MakeQr($"{urls[0]}/#k={MetricsServer.NormalizeToken(token)}") : null;
        RefreshFirewall();
    }

    private async void RefreshFirewall()
    {
        var port = S.Server.Port;
        var r = await Task.Run(() => NetworkAccess.Check(port));
        if (r.State != _lastFirewallState)
        {
            _lastFirewallState = r.State;
            if (r.State == NetworkAccessState.Ready) Log.Info($"Güvenlik duvarı: {r.Message}");
            else Log.Warn($"Güvenlik duvarı: {r.Message}");
        }
        FwText.Text = r.Message;
        FwDot.Fill = r.State switch
        {
            NetworkAccessState.Ready => (Brush)FindResource("Good"),
            NetworkAccessState.Unknown => (Brush)FindResource("TextSecondary"),
            _ => (Brush)FindResource("Bad"),
        };
        var problem = r.State is NetworkAccessState.Blocked or NetworkAccessState.NotAllowed or NetworkAccessState.PublicNetwork;
        FixButton.Visibility = problem ? Visibility.Visible : Visibility.Collapsed;
        NetButton.Visibility = r.OnPublicNetwork ? Visibility.Visible : Visibility.Collapsed;
        FwButtons.Visibility = problem || r.OnPublicNetwork || r.State == NetworkAccessState.Unknown
            ? Visibility.Visible : Visibility.Collapsed;
    }

    private static BitmapSource MakeQr(string text)
    {
        using var generator = new QRCodeGenerator();
        using var data = generator.CreateQrCode(text, QRCodeGenerator.ECCLevel.M);
        var png = new PngByteQRCode(data).GetGraphic(6);
        var image = new BitmapImage();
        image.BeginInit();
        image.CacheOption = BitmapCacheOption.OnLoad;
        image.StreamSource = new MemoryStream(png);
        image.EndInit();
        image.Freeze();
        return image;
    }

    private async void RemoteBox_Changed(object sender, RoutedEventArgs e)
    {
        if (_loading) return;
        S.Server.AllowRemote = RemoteBox.IsChecked == true;
        if (S.Server.AllowRemote && string.IsNullOrWhiteSpace(S.Server.AccessToken))
            S.Server.AccessToken = MetricsServer.GenerateAccessToken();
        S.Save();

        RemoteBox.IsEnabled = false;
        try { await _host.ApplyServerSettingsAsync(); }
        finally { RemoteBox.IsEnabled = true; }
        RefreshRemote();
    }

    private async void NewKey_Click(object sender, RoutedEventArgs e)
    {
        S.Server.AccessToken = MetricsServer.GenerateAccessToken();
        S.Save();
        await _host.ApplyServerSettingsAsync(); // bağlı cihazlar kopar ve yeni anahtarı ister
        RefreshRemote();
    }

    private async void Fix_Click(object sender, RoutedEventArgs e)
    {
        FixButton.IsEnabled = false;
        FwText.Text = "Windows yönetici onayı istiyor…";
        try
        {
            if (!await NetworkAccess.FixAsync(S.Server.Port))
            {
                Log.Info("Güvenlik duvarı düzeltmesi: kullanıcı yönetici onayı vermedi.");
                FwText.Text = "Onay verilmedi; güvenlik duvarı değişmedi.";
            }
            else
            {
                Log.Info("Güvenlik duvarı düzeltmesi uygulandı (Özel ağ için izin kuralı).");
                RefreshFirewall();
            }
        }
        finally { FixButton.IsEnabled = true; }
    }

    private void Net_Click(object sender, RoutedEventArgs e) => NetworkAccess.OpenNetworkSettings();

    private void Recheck_Click(object sender, RoutedEventArgs e)
    {
        FwText.Text = "Güvenlik duvarı denetleniyor…";
        RefreshFirewall();
    }

    private void AutoStart_Click(object sender, RoutedEventArgs e)
    {
        try { AutoStart.Set(AutoStartBox.IsChecked == true); } catch { }
        AutoStartBox.IsChecked = AutoStart.IsEnabled;
        S.AutoStartConfigured = true;
        S.Save();
    }

    private void Interval_Checked(object sender, RoutedEventArgs e)
    {
        if (_loading || sender is not RadioButton { Tag: string tag } || !int.TryParse(tag, out var ms)) return;
        S.IntervalMs = ms;
        S.Save();
        _host.ApplyInterval();
    }

    private void ShowLog_Click(object sender, RoutedEventArgs e)
    {
        var path = Log.FilePath;
        if (path is null) return;
        try
        {
            if (File.Exists(path)) Process.Start("explorer.exe", $"/select,\"{path}\"");
            else Process.Start(new ProcessStartInfo(Path.GetDirectoryName(path)!) { UseShellExecute = true });
        }
        catch (Exception ex) { Log.Warn("Kayıt klasörü açılamadı.", ex); }
    }

    private void Close_Click(object sender, RoutedEventArgs e) => Close();
}
