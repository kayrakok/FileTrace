# Kurulum ve Kaldırma

## Sistem gereksinimleri

- Windows 10 (sürüm 1809 / derleme 17763 veya üstü) ya da Windows 11, 64 bit (x64)
- Yaklaşık 200 MB disk alanı (uygulama) + veritabanı için alan (tipik kullanımda birkaç yüz MB)
- .NET kurulumu **gerekmez**

## Kurulum EXE'si (önerilen)

1. `FileTrace-x.y.z-win-x64-setup.exe` dosyasını çalıştırın. Windows SmartScreen uyarı verirse
   "Ek bilgi → Yine de çalıştır" seçin (uygulama kod imzalı değildir).
2. Kurulum yönetici izni ister; bu izin yalnızca **FileTrace hizmetini** kurmak için gereklidir.
3. İsteğe bağlı: masaüstü kısayolu ve "oturum açıldığında başlat".

Kurulum şunları yapar:

| Öğe | Konum |
|---|---|
| Program dosyaları | `C:\Program Files\FileTrace` |
| Hizmet | `FileTraceService` (Yerel Sistem, gecikmeli otomatik başlatma, hata olursa yeniden başlar) |
| Veriler (veritabanı, ayarlar, günlükler, yedekler) | `C:\ProgramData\FileTrace` |
| Arayüz tercihleri | `%LOCALAPPDATA%\FileTrace\ui.json` |

Hizmet NTFS değişiklik günlüğünü okur. Uygulama (FileTrace.exe) yönetici izni olmadan çalışır ve verileri
hizmetin veritabanından okur.

> Not: Bu bilgisayardaki tüm kullanıcılar FileTrace verilerini okuyabilir (veri klasörü kullanıcılar için
> değiştirilebilir izinle oluşturulur). Paylaşılan bilgisayarlarda bunu göz önünde bulundurun.

### Sessiz kurulum

```
FileTrace-x.y.z-win-x64-setup.exe /VERYSILENT /SUPPRESSMSGBOXES /NORESTART /TASKS="autostart"
```

### Güncelleme

Yeni sürümün kurulum dosyasını çalıştırmanız yeterlidir. Hizmet ve uygulama otomatik durdurulur; veriler korunur.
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

Kaldırıcı:
- Uygulamayı kapatır, hizmeti durdurur ve siler,
- Program klasörünü ve "Windows ile başlat" kaydını kaldırır,
- **Verilerin silinip silinmeyeceğini sorar.** "Hayır" derseniz `C:\ProgramData\FileTrace` korunur ve yeniden
  kurulumda kullanılır.

Taşınabilir sürümde klasörü silmeniz yeterlidir. "Windows ile başlat" açtıysanız önce Ayarlar'dan kapatın.
