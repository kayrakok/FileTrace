# Değişiklik Günlüğü

Bu projedeki önemli değişiklikler bu dosyada tutulur. Biçim [Keep a Changelog](https://keepachangelog.com/tr/1.1.0/),
sürümleme [Semantic Versioning](https://semver.org/lang/tr/) kurallarına uyar.

## [1.1.0] - 2026-12-09

### Değişti
- FileTrace artık tek bir dosya: `FileTrace-1.1.0-win-x64.exe`. Çalıştırıp **Kur**'a basınca kendini
  `C:\Program Files\FileTrace` klasörüne kurar ve arka plan hizmetini başlatır; yeni sürümü çalıştırmak günceller.
  Ayarlar → Uygulamalar'dan kaldırma da FileTrace'in kendisiyle yapılır. Ayrı kurulum programı (Inno Setup), kaldırıcı
  ve `FileTrace.Service.exe` yoktur; hizmet `FileTrace.exe --service` olarak çalışır.
- Sessiz kurulum ve kaldırma: `--install --silent`, `--uninstall --silent [--remove-data]`.

### Düzeltildi
- Akıllı Uygulama Denetimi açık bilgisayarlarda Windows, FileTrace'in imzasız DLL'lerini ve yardımcı programlarını tek
  tek engelleyebiliyordu; program kurulsa bile açılmayabiliyordu. Artık ayrı DLL yok: FileTrace ya tamamen çalışır ya da
  Windows'un açık bir uyarısıyla engellenir.

### Bilinen sınırlama
- Dosyalar henüz kod imzalı değildir. Akıllı Uygulama Denetimi açıksa Windows tanımadığı imzasız programları itibarına
  göre engelleyebilir. Derleme, bir kod imzalama sertifikası eklendiğinde dosyayı otomatik imzalar.

## [1.0.1] - 2026-12-08

### Değişti
- FileTrace ilk açılışta Windows ile başlamayı kendisi de ayarlar (kurulumda bu seçenek kaldırılmadıysa ya da
  Ayarlar'dan kapatılmadıysa). Oturum açıldığında pencere göstermeden yalnızca bildirim alanında, arka planda başlar.
- Uygulama başka bir klasöre taşınır ya da yeniden kurulursa Windows ile başlatma kaydı yeni konuma göre düzeltilir.
- Kurulumda “Windows ile başlat” işaretli değilse bu tercih kaydedilir; uygulama sonradan kendiliğinden açmaz.

## [1.0.0] - 2026-12-07

### Eklendi
- NTFS USN değişiklik günlüğü ile takip: kalıcı okuma konumu, günlük kimliği denetimi, sıfırlama ve taşma algılama,
  geçersiz konumdan güvenli kurtarma, takip boşluğu kaydı, ilk çalıştırmada mevcut günlük geçmişini içe aktarma.
- Yeniden adlandırma / taşıma / ad + klasör değişikliği / kopya / Geri Dönüşüm Kutusu / kalıcı silme / aynı adla
  yeniden oluşturma / sürücüler arası taşıma ayrımı; klasör taşındığında alt öğelerin yollarının güncellenmesi.
- FAT32 / exFAT sürücüler için canlı izleme ve anlık görüntü karşılaştırması.
- Birim kimliğiyle sürücü tanıma; sürücü çıkarma / takma ve harf değişikliği (sürücü bağlıyken Disk Yönetimi'nden
  yapılan harf değişikliği de birkaç saniye içinde algılanır).
- Yedi ekranlı WPF arayüzü (Genel Bakış, Dosyamı Bul, Dosya Zaman Çizelgesi, Klasör Geçmişi, Silinen Dosyalar,
  Sürücüler, Ayarlar), koyu ve açık tema.
- 8 arayüz dili: Türkçe, İngilizce, Almanca, Fransızca, İspanyolca, Portekizce (Brezilya), Rusça ve Çince
  (basitleştirilmiş). İlk açılışta Windows dili kullanılır; Ayarlar'dan anında değiştirilebilir. Kurulum programı
  Çince dışındaki dillerde de çalışır.
- Geri Dönüşüm Kutusu'ndan kopya olarak güvenli kurtarma (üzerine yazmaz, onay ister).
- SQLite veritabanı: sürüm geçişleri, otomatik yedek, geri yükleme, bozulma algılama ve kurtarma, taşıma.
- CSV / JSON dışa aktarma, ayarları içe / dışa aktarma, klasör bazlı ve tümüyle geçmiş silme.
- Windows hizmeti, kurulum EXE'si, taşınabilir ZIP, sistem tepsisi simgesi, Windows ile başlatma.
