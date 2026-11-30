# Vaziyet — Kurulum ve kullanım

Vaziyet, Windows bilgisayarınızın işlemci, bellek, ekran kartı, disk ve ağ kullanımını saat
kadranları şeklinde canlı gösterir. İsterseniz aynı Wi-Fi'deki bir tablet ya da telefondan da
izleyebilirsiniz.

**Gerekenler:** Windows 10 veya 11 (64 bit). Başka bir şey kurmanız gerekmez.

## Kurulum

1. `Vaziyet-win-Setup.exe` dosyasına çift tıklayın.
2. Windows uyarı gösterirse aşağıdaki **"Windows bilgisayarınızı korudu" uyarısı** bölümüne bakın.
3. Kurulum birkaç saniye sürer, yönetici izni istemez. Bittiğinde Vaziyet kendiliğinden açılır.
   Masaüstüne ve Başlat menüsüne kısayol eklenir.

### "Windows bilgisayarınızı korudu" uyarısı

Vaziyet'in ücretli bir dijital imzası (kod imzalama sertifikası) yok. Windows, imzasız ve henüz
az indirilmiş programlarda bu mavi uyarıyı gösterir. Uyarı programın zararlı olduğu anlamına gelmez;
Windows'un programı "tanımadığı" anlamına gelir.

1. Mavi pencerede **"Ek bilgi"** yazısına tıklayın (düğme değil, metnin altındaki bağlantı).
2. Pencerede **Uygulama: Vaziyet-win-Setup.exe** ve **Yayımcı: Bilinmeyen yayımcı** satırları görünür;
   altta **"Yine de çalıştır"** düğmesi belirir. Ona tıklayın.
3. Kurulum başlar. Bu uyarı yalnızca kurulum dosyasında bir kez çıkar; kurulan program her açılışta
   uyarı vermez.

**Tarayıcı indirmeyi engellerse** ("yaygın olarak indirilmiyor" / "tehlikeli olabilir"):

- **Edge:** İndirilenler listesinde dosyanın yanındaki **⋯ → Koru**'ya, sonra **Daha fazla göster →
  Yine de koru**'ya tıklayın.
- **Chrome:** İndirilenler listesinde **Yine de indir / Koru**'yu seçin.

**"Yine de çalıştır" düğmesi hiç çıkmıyorsa:**

- **Windows 11'de "Akıllı Uygulama Denetimi" açık olabilir.** Bu özellik imzasız programları
  tamamen engeller ve izin verme seçeneği sunmaz. Kapatmak için:
  **Windows Güvenliği → Uygulama ve tarayıcı denetimi → Akıllı Uygulama Denetimi ayarları → Kapalı**.
  Dikkat: Bu özellik bir kez kapatılınca Windows yeniden kurulmadan tekrar açılamaz. Emin değilseniz
  kapatmayın.
- **Şirket veya okul bilgisayarlarında** yönetici imzasız programları engellemiş olabilir; bu durumda
  bilgisayarın yöneticisine danışın.

Alternatif: `Vaziyet-win-Portable.zip` için de aynı uyarı çıkabilir. Zip'e sağ tıklayıp
**Özellikler**'i açın, en alttaki **"Engellemeyi kaldır"** kutusunu işaretleyip **Tamam** deyin,
sonra zip'i açın.

Kurmadan denemek isterseniz `Vaziyet-win-Portable.zip` dosyasını bir klasöre açıp içindeki
`Vaziyet.exe`'yi çalıştırabilirsiniz.

## Kullanım

- **Kadranların yerini değiştirmek:** Bir kadranı tutup başka bir kadranın üzerine sürükleyin.
- **Pencereyi kapatmak:** Program kapanmaz; saatin yanındaki simgeye iner ve çalışmaya devam eder.
  Simge görünmüyorsa görev çubuğundaki **^** okuna bakın.
- **Tamamen kapatmak:** Simgeye sağ tıklayın ve **Çıkış**'ı seçin.
- **Windows açılınca başlatma:** Varsayılan olarak açık. **⚙ Ayarlar**'dan kapatabilirsiniz.
- **Sıcaklıklar:** Bilgisayar izin veriyorsa kadranda küçük bir sıcaklık göstergesi çıkar.
  Birçok masaüstü PC'de işlemci sıcaklığı bu yolla okunamaz; o zaman gösterge görünmez.

## Tablet veya telefondan izleme

1. Vaziyet'te **⚙ Ayarlar**'ı açın ve **"Aynı Wi-Fi'deki cihazlar bağlanabilsin"** seçeneğini açın.
2. Windows ağ erişimi için izin isterse **Özel ağlar**'a izin verin.
3. Telefon/tablet kamerasıyla ekrandaki **QR kodu** okutun. Ya da cihazın tarayıcısına ekranda
   yazan adresi (ör. `http://192.168.1.20:5100`) yazıp **anahtarı** girin.
4. Cihaz ile bilgisayar **aynı Wi-Fi'de** olmalı.

Ayarlar penceresindeki nokta **yeşil** değilse, altında yazan öneriyi izleyin:

- **"Ağınız Genel olarak ayarlı":** **Ağ ayarlarını aç**'a tıklayın ve ağ profilini **Özel** yapın
  (yalnızca ev/iş ağınız için).
- **"Güvenlik duvarı engelliyor" / "izin yok":** **Düzelt**'e tıklayın. Windows yönetici onayı ister.

İpucu: Eski bir tableti sürekli açık bir gösterge paneli yapmak için, tabletin
**Geliştirici seçenekleri → Uyanık kal** ayarını açın (şarjdayken ekran kapanmaz).

## Gizlilik

Vaziyet internete hiçbir veri göndermez. Tablet erişimi açıksa yalnızca kullanım bilgileri (yüzdeler,
sıcaklıklar, hızlar) aynı ağdaki ve **anahtarı bilen** cihazlara gösterilir. Erişim varsayılan olarak
kapalıdır.

## Sorun giderme

**⚙ Ayarlar → Kayıt dosyasını göster** düğmesi `log.txt` dosyasını açar. Bir sorun bildirirken bu
dosyayı da gönderin. Dosyada bilgisayarın donanım bilgisi ve hatalar yer alır; anahtar yer almaz.

Dosyaların yeri:

| Ne | Nerede |
|---|---|
| Program | `%LOCALAPPDATA%\Vaziyet` |
| Ayarlar ve kayıt dosyası | `%APPDATA%\Vaziyet` (`settings.json`, `log.txt`) |

## Kaldırma

**Ayarlar → Uygulamalar** (veya Denetim Masası → Program ekle/kaldır) bölümünde **Vaziyet**'i
seçip kaldırın. Ayarlarınızı da silmek isterseniz `%APPDATA%\Vaziyet` klasörünü silin.
