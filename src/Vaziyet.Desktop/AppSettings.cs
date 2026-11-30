using System.IO;
using System.Text.Json;
using Vaziyet.Server;

namespace Vaziyet.Desktop;

/// <summary>%APPDATA%\Vaziyet\settings.json — ilk açılışta varsayılanlarla oluşturulur.</summary>
public sealed class AppSettings
{
    public int IntervalMs { get; set; } = 1000;
    public ServerSettings Server { get; set; } = new();

    /// <summary>Kadranların sürükle-bırakla belirlenen sırası (anahtarlar: cpu, ram, clock, gpu1, disk, net...).</summary>
    public List<string> GaugeOrder { get; set; } = [];

    /// <summary>Windows açılışında başlatma ilk çalıştırmada bir kez açılır; sonra tepsi menüsündeki seçim geçerli.</summary>
    public bool AutoStartConfigured { get; set; }

    /// <summary>Ekran kartı kadranında kartı kullanan programlar gösterilsin mi (kadrandaki küçük düğme).</summary>
    public bool ShowGpuProcesses { get; set; }

    public sealed class ServerSettings
    {
        /// <summary>Ajan API'si açık mı? (varsayılan: yalnızca bu bilgisayardan erişilir)</summary>
        public bool Enabled { get; set; } = true;
        public int Port { get; set; } = Core.Protocol.ProtocolInfo.DefaultPort;
        /// <summary>Telefondan izlemek için true yapın; AccessToken zorunlu olur.</summary>
        public bool AllowRemote { get; set; }
        public string? AccessToken { get; set; }

        public MetricsServerOptions ToOptions() => new()
        {
            Port = Port, AllowRemote = AllowRemote, AccessToken = AccessToken,
        };
    }

    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true };

    public static string FilePath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Vaziyet", "settings.json");

    public static AppSettings Load()
    {
        try
        {
            if (File.Exists(FilePath))
                return JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(FilePath)) ?? new();

            var defaults = new AppSettings();
            defaults.Save();
            return defaults;
        }
        catch (Exception ex)
        {
            Core.Diagnostics.Log.Error($"Ayarlar okunamadı ({FilePath}); varsayılanlarla devam ediliyor.", ex);
            return new AppSettings();
        }
    }

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
            File.WriteAllText(FilePath, JsonSerializer.Serialize(this, Json));
        }
        catch (Exception ex)
        {
            // ayar kaydedilemezse uygulama çalışmaya devam etsin
            Core.Diagnostics.Log.Once("settings-save", $"Ayarlar kaydedilemedi ({FilePath}).", ex);
        }
    }
}
