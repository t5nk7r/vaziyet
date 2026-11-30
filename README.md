# Vaziyet — Sistem İzleyici

Windows bilgisayarın işlemci, bellek, ekran kartı, disk ve ağ kullanımını saat tasarımlı
göstergelerle canlı gösteren bir masaüstü uygulaması. Mimari, ileride telefondan uzaktan
izlemeye hazır olacak şekilde kuruldu.

## Çalıştırma

```powershell
dotnet run --project src/Vaziyet.Desktop
```

Başka bir bilgisayardaki ajanı izlemek için:

```powershell
dotnet run --project src/Vaziyet.Desktop -- --remote http://192.168.1.20:5100 --token GIZLI
```

**Arka planda çalışma:** Pencereyi kapatmak programı sonlandırmaz; Vaziyet sistem tepsisine iner,
ölçüm ve tablet yayını sürer. Tepsi simgesi: tıklayınca pencere açılır; sağ tık menüsünde
"Windows açılınca başlat" (HKCU `Run` kaydı, `--minimized` ile pencere açmadan başlar) ve "Çıkış" var.
Bu bilgisayarı izleyen kopyadan yalnızca bir tane çalışır; ikinci açılış, açık olanın penceresini öne getirir.
`tools\install.ps1` güncellemeden önce çalışan kopyayı `Local\Vaziyet.Exit` sinyaliyle kapatır.

## Mimari

```
┌──────────────────────── Windows PC ────────────────────────┐
│                                                            │
│  Vaziyet.Collector.Windows      Vaziyet.Server             │
│  (PDH sayaçları, DXGI, Win32)──▶(REST + WebSocket :5100)───┼──▶ Mobil uygulama (ileride)
│            │                                               │      RemoteMetricsSource
│            ▼                                               │
│  Vaziyet.Desktop (WPF, saat göstergeleri)                  │
└────────────────────────────────────────────────────────────┘
              Hepsi Vaziyet.Core sözleşmesini paylaşır
```

| Proje | Görev | Platform |
|---|---|---|
| `Vaziyet.Core` | Veri modelleri, `IMetricsSource` sözleşmesi, JSON protokolü, `RemoteMetricsSource` (WebSocket istemcisi) | Her yer (net10.0) — mobil de kullanacak |
| `Vaziyet.Collector.Windows` | Ölçüm: PDH (Görev Yöneticisi'nin sayaçları), DXGI (ekran kartları), `GlobalMemoryStatusEx`, ağ arayüzleri | Windows |
| `Vaziyet.Server` | Herhangi bir `IMetricsSource`'u ağa yayınlar | net10.0 + ASP.NET Core |
| `Vaziyet.Desktop` | WPF arayüz; `IMetricsSource` dışında hiçbir şey bilmez | Windows |

Önemli fikir: **arayüz verinin nereden geldiğini bilmez.** Yerelde `WindowsMetricsCollector`,
uzaktan `RemoteMetricsSource` kullanılır; ikisi de `IMetricsSource`. Mobil uygulama (ör. .NET MAUI)
`Vaziyet.Core`'u doğrudan referans alıp aynı modelleri ve istemciyi kullanacak.

## Ajan API'si (protokol v1)

| Uç nokta | Açıklama |
|---|---|
| `GET /` | Tablet/telefon tarayıcı arayüzü (anahtarsız açılır, veriyi anahtarla ister) |
| `GET /api/v1/agent` | Ajan kimliği |
| `GET /api/v1/layout` | Kadran sırası `{"order":[…]}` (masaüstünde sürükleyerek belirlenen) |
| `GET /api/v1/system` | Makine bilgisi (`SystemInfo`) |
| `GET /api/v1/snapshot` | Son ölçüm (`MetricsSnapshot`) |
| `WS /ws/v1/metrics` | Önce `{"type":"hello","system":{…}}`, sonra her saniye `{"type":"snapshot","snapshot":{…}}` |

Varsayılan olarak yalnızca `localhost`'tan erişilir. Telefondan erişim için
`%APPDATA%\Vaziyet\settings.json` içinde:

```json
{ "Server": { "Enabled": true, "Port": 5100, "AllowRemote": true, "AccessToken": "uzun-rastgele-bir-anahtar" } }
```

Uzaktan erişim açıkken token zorunludur; istemci `Authorization: Bearer <token>` başlığı gönderir.
Token boş bırakılırsa Vaziyet `ABCD-EFGH` biçiminde okunması kolay bir anahtar üretir ve pencerenin
altında adresle birlikte gösterir. Karşılaştırmada boşluk, tire ve harf büyüklüğü yok sayılır.
Windows Güvenlik Duvarı'nda 5100 portuna izin vermek gerekir.

### Tablette / telefonda tarayıcıdan izleme

Ayarlar penceresinden (⚙ ya da tepsi menüsü → Ayarlar) "Aynı Wi-Fi'deki cihazlar bağlanabilsin"
açılır; pencere adresi, anahtarı ve bir QR kod gösterir. QR'daki bağlantı `http://…:5100/#k=ANAHTAR`
biçimindedir: `#` sonrası sunucuya gitmez, sayfa anahtarı alıp saklar ve adresten siler.
Ayarlar penceresi Windows Güvenlik Duvarı'nı da denetler (`NetworkAccess.cs`, yönetici yetkisi
gerekmez); ağ "Genel" ise ağ ayarlarına yönlendirir, kural eksik/engelliyorsa "Düzelt" düğmesi
yönetici onayıyla Özel ağ için izin kuralı ekler.
Elle bağlanmak için aynı Wi-Fi'deki cihazın tarayıcısına adresi (ör. `http://192.168.1.20:5100`)
yazın ve anahtarı girin. Sayfa (`src/Vaziyet.Server/Web/index.html`) tek dosyadır, yalnızca ES5 kullanır
(Android 4.4 tarayıcısında da çalışsın diye). Veriyi WebSocket ile alır, anahtarı alt protokol adı
(`vaziyet.token.<anahtar>`) olarak gönderir; WebSocket çalışmazsa saniyede bir HTTP ile sorar.
Kadran sırası masaüstündekiyle aynıdır.

## Kayıt dosyası (sorun giderme)

Vaziyet olanları `%APPDATA%\Vaziyet\log.txt` dosyasına (ayarların yanına) yazar (1 MB'ı geçince `log.old.txt`
olur). İçinde sürüm, Windows/işlemci/ekran kartı bilgisi, hangi sıcaklıkların okunabildiği, yayın
durumu, güvenlik duvarı durumu ve beklenmeyen hatalar bulunur; anahtar yazılmaz. Döngüde tekrar eden
hatalar bir kez yazılır (`Log.Once`). Ayarlar → "Kayıt dosyasını göster" dosyayı Gezgin'de açar.

## Sıcaklıklar

Göstergenin üst ortasındaki küçük kadranda gösterilir (okunamıyorsa gizlenir). Yönetici yetkisi gerekmez.

| Kaynak | Yöntem | Not |
|---|---|---|
| İşlemci | WMI `Win32_PerfFormattedData_Counters_ThermalZoneInformation` (ACPI termal bölge) | BIOS'un bildirdiği değer; çekirdek sensörü değil ama dizüstülerde işlemciyi yakından izler |
| NVIDIA ekran kartı | NVAPI (`nvapi64.dll`), olmazsa NVML (`nvml.dll`) — ikisi de sürücüyle gelir | Yalnızca kart kullanımdayken okunur; boştaki kartı uyandırıp pil harcamamak için. Optimus dizüstülerde NVML 0 °C verebiliyor, NVAPI doğru değeri veriyor |
| Intel/AMD tümleşik GPU, disk | — | Yönetici yetkisi + çekirdek sürücüsü gerektirir, şimdilik yok |

## Gösterge tasarımları

`GaugeViewModel` tasarımdan bağımsızdır. Saat tasarımı `Controls/ClockGauge.cs`'dir.
Yeni bir tasarım için aynı özelliklere bağlanan yeni bir kontrol yazıp
`MainWindow.xaml`'daki `DataTemplate`'i değiştirmek yeterli.



## Lisans

[MIT](LICENSE) — serbestçe kullanılabilir, değiştirilebilir ve dağıtılabilir; telif satırı korunmalıdır.

