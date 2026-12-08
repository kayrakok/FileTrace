# Kurulum ve Kaldırma

## Sistem gereksinimleri

- Windows 10 (sürüm 1809 / derleme 17763 veya üstü) ya da Windows 11, 64 bit (x64)
- Yaklaşık 200 MB disk alanı (uygulama) + veritabanı için alan (tipik kullanımda birkaç yüz MB)
- .NET kurulumu **gerekmez**

## Tek dosya (önerilen)

FileTrace tek bir dosyadır: `FileTrace-x.y.z-win-x64.exe`. Ayrı bir kurulum ya da kaldırma programı yoktur; aynı dosya
uygulama, kendi kurulumu ve arka plan hizmetidir.

1. `FileTrace-x.y.z-win-x64.exe` dosyasını çalıştırın. Windows SmartScreen uyarı verirse
   "Ek bilgi → Yine de çalıştır" seçin (uygulama henüz kod imzalı değildir).
2. Açılan pencerede **Kur**'a basın. Windows yönetici izni ister; bu izin yalnızca programı `Program Files`'a
   kopyalamak ve **FileTrace hizmetini** kurmak için gereklidir.
3. Kurulumdan sonra FileTrace açılır ve oturum açıldığında bildirim alanında başlar (Ayarlar'dan kapatılabilir).

Kurulum şunları yapar:

| Öğe | Konum |
|---|---|
| Program | `C:\Program Files\FileTrace\FileTrace.exe` (tek dosya) |
| Hizmet | `FileTraceService` = `FileTrace.exe --service` (Yerel Sistem, gecikmeli otomatik başlatma, hata olursa yeniden başlar) |
| Başlat menüsü ve Ayarlar → Uygulamalar kaydı | Tüm kullanıcılar için |
| Veriler (veritabanı, ayarlar, günlükler, yedekler) | `C:\ProgramData\FileTrace` |
| Arayüz tercihleri | `%LOCALAPPDATA%\FileTrace\ui.json` |

Hizmet NTFS değişiklik günlüğünü okur. Uygulama (FileTrace.exe) yönetici izni olmadan çalışır ve verileri
hizmetin veritabanından okur. Kurulum ve kaldırma günlüğü: `%TEMP%\filetrace-setup.log`.

### Akıllı Uygulama Denetimi

Windows 11'de **Akıllı Uygulama Denetimi** açıksa Windows, henüz tanımadığı imzasız programları itibarına göre
engelleyebilir ve "Akıllı Uygulama Denetimi bu uygulamayı engelledi" der. FileTrace tek dosya olduğu için ya tamamen
çalışır ya da bu mesajla hiç açılmaz; yarım açılıp kapanmaz. Kalıcı çözüm kod imzalamadır: `build/publish.ps1`,
sertifika eklendiğinde dosyayı otomatik imzalar.

> Not: Bu bilgisayardaki tüm kullanıcılar FileTrace verilerini okuyabilir (veri klasörü kullanıcılar için
> değiştirilebilir izinle oluşturulur). Paylaşılan bilgisayarlarda bunu göz önünde bulundurun.

### Sessiz kurulum

```
FileTrace-x.y.z-win-x64.exe --install --silent
"C:\Program Files\FileTrace\FileTrace.exe" --uninstall --silent [--remove-data]
```

### Güncelleme

Yeni sürümün dosyasını çalıştırıp **Güncelle**'ye basmanız yeterlidir. Hizmet ve uygulama otomatik durdurulur; veriler
korunur. 1.0.x sürümlerinin (Inno Setup ile kurulan) dosyaları ve kaldırıcısı da bu sırada temizlenir.
Veritabanı sürüm geçişleri ilk açılışta otomatik uygulanır.

## Taşınabilir ZIP

1. `FileTrace-x.y.z-win-x64-portable.zip` dosyasını bir klasöre çıkarın (ör. USB bellek veya `D:\Araclar`).
2. `FileTrace.exe`'yi çalıştırın.

- Klasörde `portable.txt` dosyası olduğu sürece veriler `Data` alt klasöründe tutulur.
- Takip motoru uygulamanın içinde çalışır; uygulama kapalıyken (ve bildirim alanında değilken) canlı izleme yapılmaz,
  ancak NTFS günlüğünde kalan değişiklikler bir sonraki açılışta okunur.
- Yönetici olarak çalıştırılmazsa NTFS sürücüler **sınırlı modda** (canlı izleme) takip edilir. Uygulamadaki uyarı
  bandından "Yönetici olarak başlat" ile tam moda geçebilirsiniz.

## Kaldırma

**Ayarlar → Uygulamalar → FileTrace → Kaldır** (veya Denetim Masası).

Kaldırma işini FileTrace.exe'nin kendisi yapar (`FileTrace.exe --uninstall`):
- Uygulamayı kapatır, hizmeti durdurur ve siler,
- Program klasörünü, kısayolu ve "Windows ile başlat" kaydını kaldırır,
- **"Kaydedilen dosya geçmişini ve ayarları da sil"** kutusunu işaretlemezseniz `C:\ProgramData\FileTrace` korunur ve
  yeniden kurulumda kullanılır.

Taşınabilir sürümde klasörü silmeniz yeterlidir. "Windows ile başlat" açtıysanız önce Ayarlar'dan kapatın.
