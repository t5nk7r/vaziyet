using System.Diagnostics;
using System.Management;
using Vaziyet.Collector.Windows.Native;
using Vaziyet.Core.Diagnostics;

namespace Vaziyet.Collector.Windows.Sensors;

/// <summary>
/// ACPI termal bölge sıcaklığı (anakart/BIOS'un bildirdiği, çoğu dizüstünde işlemciyi izler).
/// WMI performans sınıfı kullanılır: Türkçe Windows'ta da çalışır, yönetici yetkisi istemez.
/// Not: İşlemci çekirdeğinin kendi sensörü (MSR) sürücü + yönetici yetkisi gerektirir.
/// </summary>
internal sealed class ThermalZoneSensor
{
    private static readonly TimeSpan Period = TimeSpan.FromSeconds(2);
    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private TimeSpan _lastRead = TimeSpan.MinValue;
    private double? _cached;
    private bool _disabled;
    private bool _reported;

    public double? Read()
    {
        if (_disabled) return null;
        if (_lastRead != TimeSpan.MinValue && _clock.Elapsed - _lastRead < Period) return _cached;
        _lastRead = _clock.Elapsed;

        try
        {
            using var searcher = new ManagementObjectSearcher(@"root\CIMV2",
                "SELECT HighPrecisionTemperature, Temperature FROM Win32_PerfFormattedData_Counters_ThermalZoneInformation");
            double? max = null;
            foreach (var o in searcher.Get())
            {
                using (o)
                {
                    // HighPrecisionTemperature: Kelvin x10, Temperature: Kelvin
                    var k = o["HighPrecisionTemperature"] is uint hp && hp > 0 ? hp / 10.0
                          : o["Temperature"] is uint t ? t : 0;
                    var c = k - 273.15;
                    if (c is > 5 and < 125) max = Math.Max(max ?? c, c);
                }
            }
            _cached = max is double m ? Math.Round(m, 1) : null;
            if (!_reported)
            {
                _reported = true;
                if (_cached is double first) Log.Info($"İşlemci sıcaklığı okunuyor (ACPI termal bölge): {first:0.#} °C");
                else Log.Warn("İşlemci sıcaklığı okunamıyor: termal bölge yok ya da geçersiz değer veriyor (masaüstü PC'lerde yaygın). Kadranda sıcaklık gösterilmeyecek.");
            }
        }
        catch (Exception ex)
        {
            _disabled = true; // WMI sınıfı yok / erişim yok: bir daha deneme
            _cached = null;
            Log.Warn("İşlemci sıcaklığı okunamıyor (WMI termal bölge sorgusu başarısız); kadranda sıcaklık gösterilmeyecek.", ex);
        }
        return _cached;
    }
}

/// <summary>
/// NVIDIA ekran kartı sıcaklığı (NVML). Dizüstü (Optimus) sistemlerde kart boştayken uyur;
/// sorgulamak onu uyandırıp pil tüketir. Bu yüzden yalnızca kart kullanımdayken okunur,
/// 30 sn boşta kalınca kütüphaneler kapatılır.
/// Önce NVAPI denenir (Optimus dizüstülerde NVML sıcaklığı 0 verebiliyor), sonra NVML.
/// </summary>
internal sealed class NvidiaTemperatureSensor : IDisposable
{
    private static readonly TimeSpan IdleShutdown = TimeSpan.FromSeconds(30);
    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private readonly List<(string Name, Func<double?> Read)> _devices = [];
    private bool _initialized;
    private bool _nvapiOpen;
    private bool _nvmlOpen;
    private bool _unavailable;
    private TimeSpan _lastActive;

    public double? Read(string adapterName, bool active)
    {
        if (_unavailable || !adapterName.Contains("NVIDIA", StringComparison.OrdinalIgnoreCase)) return null;

        if (!active)
        {
            if (_initialized && _clock.Elapsed - _lastActive > IdleShutdown) Close();
            return null;
        }

        _lastActive = _clock.Elapsed;
        if (!_initialized && !TryInit()) return null;

        var key = Normalize(adapterName);
        foreach (var (name, read) in _devices)
        {
            if (Normalize(name) != key) continue;
            try
            {
                if (read() is double t) return t;
            }
            catch (Exception ex)
            {
                // bu arka uç bu kartta çalışmıyor; sıradakine geç
                Log.Once($"nvidia-read:{name}", $"NVIDIA sıcaklığı bir arka uçtan okunamadı ({name}); diğeri denenecek.", ex);
            }
        }
        Log.Once($"nvidia-none:{key}", $"NVIDIA sıcaklığı okunamıyor ({adapterName}); kadranda sıcaklık gösterilmeyecek.");
        return null;
    }

    private bool TryInit()
    {
        _devices.Clear();
        try
        {
            foreach (var (name, h) in NvApi.Open()) _devices.Add((name, () => NvApi.Temperature(h)));
            _nvapiOpen = true;
        }
        catch (Exception ex) { Log.Once("nvapi-init", "NVAPI başlatılamadı (nvapi64.dll yok ya da sürücü eski).", ex); }

        try
        {
            if (Nvml.Init() == Nvml.Success)
            {
                _nvmlOpen = true;
                if (Nvml.GetCount(out var count) == Nvml.Success)
                    for (uint i = 0; i < count; i++)
                        if (Nvml.GetHandle(i, out var h) == Nvml.Success)
                            _devices.Add((Nvml.Name(h), () =>
                                Nvml.GetTemperature(h, Nvml.TemperatureGpu, out var t) == Nvml.Success && t > 0 ? t : null));
            }
        }
        catch (Exception ex) { Log.Once("nvml-init", "NVML başlatılamadı (nvml.dll yok).", ex); }

        _initialized = _nvapiOpen || _nvmlOpen;
        if (!_initialized)
        {
            _unavailable = true;
            Log.Warn("NVIDIA sıcaklığı okunamıyor: ne NVAPI ne NVML kullanılabiliyor.");
        }
        else
        {
            Log.Once("nvidia-init", $"NVIDIA sıcaklık arka uçları: NVAPI {(_nvapiOpen ? "açık" : "yok")}, NVML {(_nvmlOpen ? "açık" : "yok")}; " +
                $"kartlar: {string.Join(", ", _devices.Select(d => d.Name).Distinct())}");
        }
        return _initialized;
    }

    private static string Normalize(string n) =>
        n.Replace("NVIDIA", "", StringComparison.OrdinalIgnoreCase).Trim().ToUpperInvariant();

    private void Close()
    {
        if (!_initialized) return;
        if (_nvmlOpen) { try { Nvml.Shutdown(); } catch { } }
        if (_nvapiOpen) NvApi.Close();
        _nvapiOpen = _nvmlOpen = _initialized = false;
        _devices.Clear();
    }

    public void Dispose() => Close();
}
