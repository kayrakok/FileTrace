# Katkıda Bulunma

Katkılarınız için teşekkürler! Lütfen şu kurallara uyun:

## Geliştirme ortamı

- Windows 10/11 x64, .NET 10 SDK. Çekirdek, veri ve motor katmanları ile birim testleri Linux/macOS'ta da derlenip çalışır.
- Çözüm: `FileTrace.slnx`

```powershell
dotnet build FileTrace.slnx
dotnet test --project tests/FileTrace.Tests
# Gerçek sanal disk testleri (yönetici PowerShell):
$env:FILETRACE_IT = "1"; dotnet test --project tests/FileTrace.IntegrationTests
```

## Kurallar

- Kod tanımlayıcıları İngilizce, kullanıcıya görünen tüm metinler Türkçe (ve İngilizce karşılığı) olmalıdır.
  Metinler `src/FileTrace.App/Localization/Strings.cs` içindedir; yeni anahtar eklerken sekiz dili de doldurun
  (`LocalizationTests` eksik çeviriyi ve uyuşmayan `{0}` yer tutucularını yakalar). Almanca, Fransızca, İspanyolca,
  Portekizce, Rusça ve Çince çeviriler henüz ana dili konuşan biri tarafından gözden geçirilmedi; düzeltmeler memnuniyetle karşılanır.
- Ağ çağrısı, telemetri veya dış servis bağımlılığı eklenmez.
- Kullanıcıya tahmin, kesin bilgi gibi gösterilmez; belirsiz sonuçlar güven düzeyiyle işaretlenir.
- Yeni bağımlılık eklemeden önce bir issue açarak tartışın.
- Davranış değişiklikleri test ile gelmelidir. USN mantığı için `FakeNtfsVolume` sahte günlüğünü kullanın.
- Commit mesajları kısa ve açıklayıcı olsun; bir PR tek bir konuya odaklansın.

## Hata bildirimi

Hata bildirirken Windows sürümünü, FileTrace sürümünü ve mümkünse günlük dosyalarını
(Ayarlar → Gizlilik → Günlük klasörünü aç) ekleyin. Günlüklerde yollar varsayılan olarak gizlenir.
