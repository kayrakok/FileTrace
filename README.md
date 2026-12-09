> **Bu hesaptaki ücretsiz Windows uygulamaları / Free Windows apps**
>
> | Uygulama | Ne yapar | İndir |
> |---|---|---|
> | **[QuickFlow](https://github.com/kayrakok/quickflow)** | `Alt+Space` evrensel başlatıcı: uygulama ve dosya arama, hesap makinesi, birim ve döviz çevirici, pano geçmişi, notlar, zamanlayıcı, QR kod | **[⬇ QuickFlow](https://github.com/kayrakok/quickflow/releases/latest)** |
> | **[FileTrace](https://github.com/kayrakok/FileTrace)** (bu sayfa) | Dosya hareket geçmişi: kaybolan dosyayı eski adıyla veya klasörüyle bulun | **[⬇ FileTrace](https://github.com/kayrakok/FileTrace/releases/latest)** |
> | **[ANSWER](https://github.com/kayrakok/ANSWER)** | Belgelerinize Türkçe veya İngilizce soru sorun, kaynaklı cevap alın: PDF, Word, Excel, PowerPoint ve daha fazlası; tamamen yerel | **[⬇ ANSWER](https://github.com/kayrakok/ANSWER/releases/latest)** |

# FileTrace

**Dosyalarınız nereye gitti? FileTrace hatırlar.**

FileTrace, Windows 10 ve Windows 11 (x64) için bir dosya hareket geçmişi uygulamasıdır. Dosya ve klasörlerin
oluşturulmasını, yeniden adlandırılmasını, taşınmasını, değiştirilmesini ve silinmesini kaydeder; kaybettiğiniz
bir dosyayı **eski adıyla, adının bir parçasıyla veya eski klasörüyle** bulmanızı sağlar.

- Tüm veriler **yalnızca bilgisayarınızda** kalır. İnternet bağlantısı, hesap veya telemetri yoktur.
- Kaydedilen bilgi ile tahmin edilen bilgi her zaman ayrı gösterilir; her kayıt bir **güven düzeyi** taşır.
- Dosya içeriklerini okumaz (isteğe bağlı SHA-256 özet hesaplama hariç).
- **8 dil:** Türkçe, English, Deutsch, Français, Español, Português (Brasil), Русский, 中文（简体）. İlk açılışta
  Windows'un dili seçilir; Ayarlar'dan istediğiniz zaman değiştirebilirsiniz.

![Dosyamı Bul](docs/images/dark-tr-Find.png)

<details>
<summary>Diğer ekranlar</summary>

| | |
|---|---|
| ![Genel Bakış](docs/images/dark-tr-Overview.png) | ![Dosya Zaman Çizelgesi](docs/images/dark-tr-Timeline.png) |
| ![Klasör Geçmişi](docs/images/dark-tr-Folders.png) | ![Silinen Dosyalar](docs/images/dark-tr-Deleted.png) |
| ![Sürücüler](docs/images/dark-tr-Drives.png) | ![Ayarlar](docs/images/dark-tr-Settings.png) |
| ![Açık tema](docs/images/light-tr-Find.png) | ![English](docs/images/dark-en-Overview.png) |
| ![Deutsch](docs/images/dark-de-Find.png) | ![中文](docs/images/dark-zh-Overview.png) |

Ekran görüntüleri CI'da, gerçek FileTrace motorunun sanal bir NTFS diskte kaydettiği örnek verilerle otomatik alınır.
</details>

## Özellikler

| Ekran | Ne işe yarar |
|---|---|
| **Genel Bakış** | Takip durumu, sürücüler, son etkinlik, takip boşlukları için uyarı |
| **Dosyamı Bul** | Eski ad, ad parçası, uzantı, eski klasör, tarih, boyut ve sürücüye göre arama. Bilinen son konum, şu an orada olup olmadığı, konum geçmişi, eski adlar, olay geçmişi |
| **Dosya Zaman Çizelgesi** | Tüm olaylar; türe, sürücüye, tarihe ve metne göre süzme |
| **Klasör Geçmişi** | Bir klasörde (ve alt klasörlerinde) ne olduğu; taşınmış klasörün yeni yeri |
| **Silinen Dosyalar** | Geri Dönüşüm Kutusu ile kalıcı silmeyi ayırır; Geri Dönüşüm Kutusu'ndan **kopya olarak** güvenli kurtarma |
| **Sürücüler** | Her sürücünün takip yöntemi, günlük bilgisi, süreklilik durumu; USB sürücüler harf değişse de tanınır |
| **Ayarlar** | Takip, hariç tutulanlar, saklama süresi, özet hesaplama, gizlilik, yedekleme/geri yükleme, dışa aktarma, tema ve dil |

### Nasıl takip eder?

- **NTFS sürücüler:** Windows'un **NTFS USN değişiklik günlüğü** okunur. Uygulama kapalıyken olan değişiklikler de
  (günlükte durdukları sürece) sonradan okunur. Günlük sıfırlanırsa veya taşarsa bu durum **takip boşluğu** olarak açıkça kaydedilir.
- **FAT32 / exFAT sürücüler (USB bellekler):** canlı izleme + sürücü takıldığında anlık görüntü karşılaştırması.
- Yeniden adlandırma, taşıma, ad + klasör değişikliği, kopyalama, Geri Dönüşüm Kutusu'na gönderme, kalıcı silme,
  aynı adla yeniden oluşturma ve sürücüler arası taşıma birbirinden ayrılır.

## Kurulum

[Releases](../../releases) sayfasından indirin:

- **`FileTrace-x.y.z-win-x64.exe`** — önerilen. Tek dosya: çalıştırıp **Kur**'a basın, FileTrace kendini kurar ve
  tam geçmiş için arka planda çalışan Windows hizmetini başlatır. Yönetici izni yalnızca kurulumda istenir; uygulamanın
  kendisi yönetici izni istemez. Kaldırma: Ayarlar → Uygulamalar → FileTrace.
- **`FileTrace-x.y.z-win-x64-portable.zip`** — kurulumsuz. Klasörü açıp `FileTrace.exe`'yi çalıştırın.
  Veriler aynı klasördeki `Data` altında tutulur. Yönetici olarak çalıştırmazsanız sınırlı mod (canlı izleme) kullanılır.

.NET kurmanız gerekmez; uygulama kendi çalışma zamanıyla gelir.

Dosyalar henüz kod imzalı değildir. Windows 11'de **Akıllı Uygulama Denetimi** açıksa Windows, henüz tanımadığı imzasız
programları engelleyebilir ("Akıllı Uygulama Denetimi bu uygulamayı engelledi"). Ayrıntılar: [docs/kurulum.md](docs/kurulum.md).

Ayrıntılar: [docs/kurulum.md](docs/kurulum.md) · Kullanım: [docs/kullanim.md](docs/kullanim.md)

## Kaynaktan derleme

Gereksinimler: Windows 10/11 x64, [.NET 10 SDK](https://dotnet.microsoft.com/).

```powershell
./build/build.ps1                 # derle + birim testleri
./build/build.ps1 -Integration    # + gerçek sanal disk testleri (yönetici PowerShell)
./build/publish.ps1               # dist/ altına tek dosyalık FileTrace EXE, taşınabilir ZIP ve SHA256SUMS
```

## Belgeler

- [Kurulum ve kaldırma](docs/kurulum.md)
- [Kullanım kılavuzu](docs/kullanim.md)
- [Mimari](docs/mimari.md)
- [Testler](docs/test.md)
- [Sürüm yayınlama](docs/release.md)
- [Katkıda bulunma](CONTRIBUTING.md) · [Değişiklik günlüğü](CHANGELOG.md)

## Lisans

[MIT](LICENSE) © 2026 kayrakok
