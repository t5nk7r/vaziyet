# Vaziyet — Geliştirici notları

Kaynak koddan derlemek, mimariyi anlamak ve yeni sürüm hazırlamak için.
Kullanıcı rehberi için [KURULUM.md](KURULUM.md) dosyasına bakın.

## Derleme ve çalıştırma

Gereken: [.NET 10 SDK](https://dotnet.microsoft.com/download), Windows 10/11.

```powershell
dotnet run --project src/Vaziyet.Desktop
```

Başka bir bilgisayardaki Vaziyet'i izlemek için:

```powershell
dotnet run --project src/Vaziyet.Desktop -- --remote http://192.168.1.20:5100 --token ANAHTAR
```

| Betik | Ne yapar |
|---|---|
| `tools\install.ps1` | Geliştirme kopyasını `%LOCALAPPDATA%\Programs\Vaziyet`'e kurar, kısayol oluşturur |
| `tools\pack.ps1` | Dağıtım paketi: `dist\Vaziyet-win-Setup.exe`, taşınabilir zip ve Velopack sürüm dosyaları |
| `tools\make-icon.ps1` | `Assets\vaziyet.ico` simgesini üretir |

Yeni sürüm: `Directory.Build.props` içindeki `<Version>`'ı artırın, `tools\pack.ps1`'i çalıştırın.

## Mimari

```
┌──────────────────────── Windows PC ────────────────────────┐
│                                                            │
│  Vaziyet.Collector.Windows      Vaziyet.Server             │
│  (PDH sayaçları, DXGI, Win32)──▶(REST + WebSocket :5100)───┼──▶ Tablet/telefon tarayıcısı
│            │                                               │    (Web/index.html)
│            ▼                                               │
│  Vaziyet.Desktop (WPF, saat göstergeleri)                  │
└────────────────────────────────────────────────────────────┘
              Hepsi Vaziyet.Core sözleşmesini paylaşır
```

| Proje | Görev |
|---|---|
| `Vaziyet.Core` | Veri modelleri, `IMetricsSource` sözleşmesi, JSON protokolü, `RemoteMetricsSource` (WebSocket istemcisi), `Log` |
| `Vaziyet.Collector.Windows` | Ölçüm: PDH (Görev Yöneticisi'nin sayaçları), DXGI (ekran kartları), `GlobalMemoryStatusEx`, ağ arayüzleri, sıcaklıklar |
| `Vaziyet.Server` | Herhangi bir `IMetricsSource`'u ağa yayınlar; tarayıcı arayüzünü sunar |
| `Vaziyet.Desktop` | WPF arayüz, ayarlar, sistem tepsisi; `IMetricsSource` dışında ölçüm bilmez |

Arayüz verinin nereden geldiğini bilmez: yerelde `WindowsMetricsCollector`, uzaktan
`RemoteMetricsSource` kullanılır; ikisi de `IMetricsSource`.

## Ajan API'si (protokol v1)

| Uç nokta | Açıklama |
|---|---|
| `GET /` | Tablet/telefon tarayıcı arayüzü (anahtarsız açılır, veriyi anahtarla ister) |
| `GET /api/v1/agent` | Ajan kimliği |
| `GET /api/v1/layout` | Kadran sırası `{"order":[…]}` |
| `GET /api/v1/system` | Makine bilgisi (`SystemInfo`) |
| `GET /api/v1/snapshot` | Son ölçüm (`MetricsSnapshot`) |
| `WS /ws/v1/metrics` | Önce `{"type":"hello","system":{…}}`, sonra her ölçümde `{"type":"snapshot","snapshot":{…}}` |

- Varsayılan olarak yalnızca `localhost`'tan erişilir. Ağa açıkken (`AllowRemote`) anahtar zorunludur:
  `Authorization: Bearer <anahtar>` başlığı ya da (tarayıcılar WebSocket'e başlık ekleyemediği için)
  `vaziyet.token.<anahtar>` alt protokolü. Karşılaştırmada boşluk, tire ve harf büyüklüğü yok sayılır.
- QR koddaki bağlantı `http://…:5100/#k=ANAHTAR` biçimindedir: `#` sonrası sunucuya gitmez; sayfa
  anahtarı alıp saklar ve adresten siler.
- Tarayıcı sayfası (`src/Vaziyet.Server/Web/index.html`) tek dosyadır ve **yalnızca ES5** kullanır
  (Android 4.4 tarayıcısında da çalışsın diye). WebSocket çalışmazsa saniyede bir HTTP ile sorar.
- `NetworkAccess.cs` güvenlik duvarını yönetici yetkisi olmadan denetler (`HNetCfg.FwPolicy2`);
  "Düzelt" yönetici onayıyla Özel ağ için izin kuralı ekler.

## Ayarlar ve kayıt dosyası

`%APPDATA%\Vaziyet\settings.json` (ayarlar) ve `log.txt` (1 MB'ı geçince `log.old.txt`).
Günlükte sürüm, donanım bilgisi, okunabilen sıcaklıklar, yayın ve güvenlik duvarı durumu ile
beklenmeyen hatalar bulunur; anahtar yazılmaz. Döngüde tekrar eden hatalar `Log.Once` ile bir kez yazılır.

## Sıcaklıklar

| Kaynak | Yöntem | Not |
|---|---|---|
| İşlemci | WMI `Win32_PerfFormattedData_Counters_ThermalZoneInformation` (ACPI termal bölge) | Yönetici yetkisi gerekmez; birçok masaüstü PC'de yoktur |
| NVIDIA ekran kartı | NVAPI (`nvapi64.dll`), olmazsa NVML (`nvml.dll`) | Yalnızca kart kullanımdayken okunur (boştaki kartı uyandırmamak için) |
| AMD/Intel ekran kartı, disk | — | Şimdilik yok (yönetici yetkisi + sürücü gerektirir) |

## Gösterge tasarımları

`GaugeViewModel` tasarımdan bağımsızdır; saat tasarımı `Controls/ClockGauge.cs`'dir. Yeni bir tasarım
için aynı özelliklere bağlanan yeni bir kontrol yazıp `MainWindow.xaml`'daki `DataTemplate`'i
değiştirmek yeterli.
