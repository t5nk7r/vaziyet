using System.IO;
using Microsoft.Win32;
using Forms = System.Windows.Forms;

namespace Vaziyet.Desktop;

/// <summary>
/// Saat yanındaki sistem tepsisi simgesi. Pencere kapatılınca Vaziyet buraya iner ve ölçüm ile
/// tablet yayını sürer. Çift tık: pencereyi aç. Sağ tık: Göster / Windows açılınca başlat / Çıkış.
/// </summary>
public sealed class TrayIcon : IDisposable
{
    private readonly Forms.NotifyIcon _icon;
    private readonly Forms.ToolStripMenuItem _autoStart;
    private bool _hintShown;

    public TrayIcon(Action show, Action settings, Action exit)
    {
        var menu = new Forms.ContextMenuStrip();
        menu.Items.Add("Göster", null, (_, _) => show());
        menu.Items.Add("Ayarlar", null, (_, _) => settings());
        _autoStart = new Forms.ToolStripMenuItem("Windows açılınca başlat") { Checked = AutoStart.IsEnabled };
        _autoStart.Click += (_, _) =>
        {
            AutoStart.Set(!AutoStart.IsEnabled);
            _autoStart.Checked = AutoStart.IsEnabled;
        };
        menu.Items.Add(_autoStart);
        menu.Items.Add(new Forms.ToolStripSeparator());
        menu.Items.Add("Çıkış", null, (_, _) => exit());
        menu.Opening += (_, _) => _autoStart.Checked = AutoStart.IsEnabled;

        _icon = new Forms.NotifyIcon
        {
            Icon = LoadIcon(),
            Text = "Vaziyet",
            ContextMenuStrip = menu,
            Visible = true,
        };
        _icon.MouseClick += (_, e) => { if (e.Button == Forms.MouseButtons.Left) show(); };
    }

    /// <summary>Simgenin üzerine gelince görünen kısa özet (Windows en fazla 127 karakter gösterir).</summary>
    public string Text
    {
        set => _icon.Text = value.Length > 127 ? value[..127] : value;
    }

    /// <summary>Pencere ilk kez tepsiye indiğinde nerede olduğunu bir kez hatırlatır.</summary>
    public void ShowHiddenHint()
    {
        if (_hintShown) return;
        _hintShown = true;
        _icon.ShowBalloonTip(4000, "Vaziyet arka planda çalışıyor",
            "Tablet veri almaya devam ediyor. Kapatmak için simgeye sağ tıklayıp Çıkış'ı seçin.",
            Forms.ToolTipIcon.Info);
    }

    private static System.Drawing.Icon LoadIcon()
    {
        var res = System.Windows.Application.GetResourceStream(new Uri("pack://application:,,,/Assets/vaziyet.ico"));
        using var stream = res!.Stream;
        return new System.Drawing.Icon(stream, Forms.SystemInformation.SmallIconSize);
    }

    public void Dispose()
    {
        _icon.Visible = false;
        _icon.Dispose();
    }
}

/// <summary>Oturum açılınca başlatma: HKCU\...\Run kaydı (yönetici yetkisi gerekmez).</summary>
public static class AutoStart
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string Name = "Vaziyet";
    public const string MinimizedArg = "--minimized";

    private static string Command => $"\"{Environment.ProcessPath}\" {MinimizedArg}";

    public static bool IsEnabled
    {
        get
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunKey);
            return key?.GetValue(Name) is string s && s.Equals(Command, StringComparison.OrdinalIgnoreCase);
        }
    }

    /// <summary>
    /// Kayıt, artık var olmayan bir Vaziyet.exe'yi gösteriyorsa (program başka yere kuruldu/taşındı)
    /// bu kopyaya çevirir. Kullanıcı başlatmayı kapattıysa (kayıt yoksa) dokunmaz.
    /// </summary>
    public static void RepairIfMoved()
    {
        using var key = Registry.CurrentUser.OpenSubKey(RunKey);
        if (key?.GetValue(Name) is not string current || current.Equals(Command, StringComparison.OrdinalIgnoreCase)) return;
        var oldExe = current.StartsWith('"') ? current[1..current.IndexOf('"', 1)] : current.Split(' ')[0];
        if (!File.Exists(oldExe)) Set(true);
    }

    public static void Set(bool enabled)
    {
        using var key = Registry.CurrentUser.CreateSubKey(RunKey);
        if (enabled) key.SetValue(Name, Command);
        else key.DeleteValue(Name, throwOnMissingValue: false);
    }
}
