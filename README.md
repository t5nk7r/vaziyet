<p align="center">
  <img src="docs/vaziyet.png" alt="Vaziyet: bilgisayarda, tablette ve telefonda" width="900">
</p>

<h1 align="center">Vaziyet</h1>

<p align="center">
  Bilgisayarınızın işlemci, bellek, ekran kartı, disk ve ağ kullanımını saat kadranlarıyla canlı gösterir.<br>
  İsterseniz aynı Wi-Fi'deki tablet ya da telefonunuzdan da izleyebilirsiniz.
</p>

---

## Kurulum

**Gerekenler:** Windows 10 veya 11 (64 bit). Başka bir şey kurmanız gerekmez.

1. ⬇️ **[Vaziyet-win-Setup.exe dosyasını indirin](https://github.com/t5nk7r/vaziyet/releases/latest/download/Vaziyet-win-Setup.exe)** (~95 MB).
   Tüm sürümler ve notlar: [Releases](https://github.com/t5nk7r/vaziyet/releases)
2. Dosyaya çift tıklayın. Windows **"Windows bilgisayarınızı korudu"** uyarısı gösterirse
   **Ek bilgi → Yine de çalıştır**'a tıklayın ([neden?](#windows-bilgisayarınızı-korudu-uyarısı-neden-çıkıyor)).
3. Kurulum birkaç saniye sürer ve yönetici izni istemez. Bitince Vaziyet açılır; masaüstüne ve
   Başlat menüsüne kısayol eklenir.

Kurmadan denemek için **[Vaziyet-win-Portable.zip](https://github.com/t5nk7r/vaziyet/releases/latest/download/Vaziyet-win-Portable.zip)**
dosyasını indirip açın ve `Vaziyet.exe`'yi çalıştırın.

### Tablet veya telefondan izleme

1. Vaziyet'te sağ üstteki **⚙ Ayarlar**'ı açın ve **"Aynı Wi-Fi'deki cihazlar bağlanabilsin"** seçeneğini açın.
2. Windows ağ erişimi için izin isterse **Özel ağlar**'a izin verin.
3. Telefon ya da tablet kamerasıyla ekrandaki **QR kodu** okutun. Ya da cihazın tarayıcısına
   ekranda yazan adresi yazıp anahtarı girin.

Uygulama kurmanız gerekmez; sayfa tarayıcıda açılır, eski tabletlerde de çalışır.

### Kaldırma

**Ayarlar → Uygulamalar** bölümünde **Vaziyet**'i seçip **Kaldır**'a tıklayın.

Ayrıntılı kullanım rehberi: [docs/KURULUM.md](docs/KURULUM.md)

---

## Soru – Cevap

### Kurulum dosyası neden bu kadar büyük (~95 MB)?

Vaziyet'in kendi kodu 1 MB'tan küçüktür. Boyutun neredeyse tamamı, programın üzerinde çalıştığı
**.NET** altyapısıdır. Bu altyapı pakete dahil edildi; böylece sizden ayrıca bir şey indirip kurmanız
istenmez ve program her bilgisayarda aynı şekilde çalışır. Kurulduktan sonra diskte yaklaşık 200 MB yer kaplar.

### "Windows bilgisayarınızı korudu" uyarısı neden çıkıyor?

Windows, **dijital imzası olmayan** ve henüz az indirilmiş programlarda bu uyarıyı gösterir.
İmza sertifikaları yıllık ücretlidir; Vaziyet ücretsiz bir proje olduğu için şimdilik imzasızdır.
Uyarı programın zararlı olduğu anlamına gelmez, Windows'un onu "tanımadığı" anlamına gelir.
**Ek bilgi → Yine de çalıştır** ile devam edebilirsiniz. Bu uyarı yalnızca kurulumda bir kez çıkar.

Kaynak kodun tamamı bu sayfada açıktır; isterseniz inceleyip kendiniz derleyebilirsiniz.

### Tarayıcı "bu dosya yaygın olarak indirilmiyor" diyor

Aynı nedenle (imzasız ve yeni bir dosya). Edge'de indirilenler listesinde **⋯ → Koru → Yine de koru**,
Chrome'da **Yine de indir** seçeneğini kullanın.

### "Yine de çalıştır" düğmesi hiç çıkmıyor

Windows 11'de **Akıllı Uygulama Denetimi** açık olabilir; bu özellik imzasız programları seçenek
sunmadan engeller. Şirket veya okul bilgisayarlarında ise yönetici imzasız programları engellemiş
olabilir. Ayrıntılar: [docs/KURULUM.md](docs/KURULUM.md#windows-bilgisayarınızı-korudu-uyarısı)

### Windows güvenlik duvarı neden izin istiyor?

Yalnızca tablet/telefon erişimini açtığınızda istenir: tabletin bilgisayara bağlanabilmesi için
Vaziyet'in ev ağından gelen bağlantıları kabul etmesi gerekir. **Yalnızca Özel ağlara** (ev/iş)
izin verin; kafe gibi genel ağlarda kapalı kalır. Erişim kapalıyken Vaziyet ağa hiçbir şey açmaz.
Bir sorun olursa Ayarlar'daki **Düzelt** düğmesi kuralı onarır.

### Verilerim bir yere gönderiliyor mu?

Hayır. Vaziyet internete hiçbir veri göndermez. Tablet erişimi açıksa kullanım bilgileri (yüzdeler,
sıcaklıklar, hızlar) yalnızca aynı ağdaki ve **anahtarı bilen** cihazlara gösterilir.

### Sıcaklık neden görünmüyor?

İşlemci sıcaklığı, bilgisayarın bu bilgiyi Windows'a bildirdiği durumlarda gösterilir; bu
dizüstülerde yaygındır, birçok masaüstü PC'de yoktur. NVIDIA ekran kartının sıcaklığı yalnızca kart
kullanımdayken okunur. AMD ve Intel ekran kartları için sıcaklık henüz desteklenmiyor.

### Pencereyi kapattım ama program kapanmadı

Vaziyet, tabletin veri almaya devam etmesi için saatin yanındaki simgeye iner. Tamamen kapatmak için
simgeye sağ tıklayıp **Çıkış**'ı seçin. Windows açılınca başlamasını **⚙ Ayarlar**'dan kapatabilirsiniz.

### Bir sorunla karşılaştım

[Issues](https://github.com/t5nk7r/vaziyet/issues) sayfasından bildirebilirsiniz. **⚙ Ayarlar →
Kayıt dosyasını göster** ile açılan `log.txt` dosyasını da eklerseniz sorunu bulmak kolaylaşır
(dosyada donanım bilgisi ve hatalar vardır, kişisel veri ya da anahtar yoktur).

---

<sub>Geliştiriciler için: [docs/GELISTIRME.md](docs/GELISTIRME.md) · Lisans: [MIT](LICENSE)</sub>
