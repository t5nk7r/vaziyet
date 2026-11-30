using System.Collections.Concurrent;
using System.Text;

namespace Vaziyet.Core.Diagnostics;

/// <summary>
/// Basit dosya günlüğü: biri "bende çalışmıyor" dediğinde bakılacak yer.
/// - Uygulama <see cref="Initialize"/> ile klasör verir (masaüstü: %APPDATA%\Vaziyet, ayarların yanı).
/// - Dosya 1 MB'ı geçince log.old.txt'ye taşınır; disk dolmaz.
/// - Her saniye tekrar eden hatalar için <see cref="Once"/>: aynı anahtar bir kez yazılır.
/// - Günlüğe yazmak hiçbir zaman uygulamayı düşürmez.
/// Kişisel veri yazılmaz: yalnızca donanım/yazılım bilgisi ve hata ayrıntısı.
/// </summary>
public static class Log
{
    private const long MaxBytes = 1024 * 1024;
    private static readonly object Gate = new();
    private static readonly ConcurrentDictionary<string, byte> Seen = new();
    private static string? _path;

    /// <summary>Günlük dosyasının yolu (başlatılmadıysa null).</summary>
    public static string? FilePath => _path;

    public static void Initialize(string directory)
    {
        try
        {
            Directory.CreateDirectory(directory);
            _path = Path.Combine(directory, "log.txt");
        }
        catch { _path = null; }
    }

    public static void Info(string message) => Write("BİLGİ", message, null);
    public static void Warn(string message, Exception? ex = null) => Write("UYARI", message, ex);
    public static void Error(string message, Exception? ex = null) => Write("HATA", message, ex);

    /// <summary>Aynı <paramref name="key"/> için yalnızca ilk kez yazar (döngü içindeki tekrar eden hatalar).</summary>
    public static void Once(string key, string message, Exception? ex = null)
    {
        if (Seen.TryAdd(key, 0)) Write("UYARI", message + " (bu uyarı bir kez yazılır)", ex);
    }

    private static void Write(string level, string message, Exception? ex)
    {
        var line = new StringBuilder()
            .Append(DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff")).Append(' ')
            .Append(level.PadRight(5)).Append(' ')
            .Append(message);
        if (ex is not null) line.AppendLine().Append("    ").Append(ex.ToString().Replace("\n", "\n    "));
        var text = line.AppendLine().ToString();

        System.Diagnostics.Debug.Write(text);
        if (_path is null) return;
        lock (Gate)
        {
            try
            {
                var info = new FileInfo(_path);
                if (info.Exists && info.Length > MaxBytes)
                    File.Move(_path, Path.Combine(info.DirectoryName!, "log.old.txt"), overwrite: true);
                File.AppendAllText(_path, text, Encoding.UTF8);
            }
            catch { /* günlük yazılamazsa sessizce geç */ }
        }
    }
}
