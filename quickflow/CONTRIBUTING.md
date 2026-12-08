# Katkıda bulunma / Contributing

Teşekkürler! / Thank you!

## Geliştirme ortamı / Setup

- .NET 10 SDK (`global.json`). Windows'ta Visual Studio 2022 17.14+ veya Rider; diğer sistemlerde `dotnet` CLI ile
  Windows hedefli derleme yapılabilir (uygulama yalnızca Windows'ta çalışır).
- `dotnet test --project tests/QuickFlow.Tests` her platformda; `tests/QuickFlow.WindowsTests` yalnızca Windows'ta çalışır.
- Uygulamayı gerçek verilerinize dokunmadan çalıştırın: `QuickFlow.exe --data-dir C:\temp\qf-dev`.

## Kurallar / Guidelines

- **Mimari:** iş mantığı `QuickFlow.Core`'da (platformdan bağımsız, test edilebilir); kalıcılık `QuickFlow.Data`'da;
  `QuickFlow.App` yalnızca arayüz ve Windows entegrasyonudur. Yeni bir başlatıcı özelliği bir `ICommandProvider`
  olarak eklenir ve `DefaultProviders`'a kaydedilir.
- **Güvenlik:** kullanıcı girdisi asla kod ya da kabuk komutu olarak çalıştırılmaz. Sonuçlar yalnızca `Actions.cs`'deki
  eylem türlerini döndürür; süreç başlatan tek yer `ActionExecutor`'dır. SQL her zaman parametrelidir. Dosya
  işlemleri onaysız silmez veya üzerine yazmaz.
- **Gizlilik:** telemetri yok. Günlüklere (`Log`) kullanıcı içeriği (pano, not, sorgu metni) yazılmaz.
- **Yerelleştirme:** her metin `Strings.cs`/`Strings.App.cs`'de Türkçe ve İngilizce olarak bulunur. Testler kaynakta
  kullanılan her anahtarın var olduğunu denetler.
- **Testler:** yeni davranış için test ekleyin. README ve kılavuzdaki örnekler `DocExamplesTests` ile doğrulanır;
  belgeye örnek eklerseniz oraya da ekleyin.
- **Stil:** dosya kapsamlı namespace, nullable açık, açıklayıcı adlar; yorumlar “neden”i anlatır.

## Sürüm / Release

1. `Directory.Build.props` içindeki `Version` ve `CHANGELOG.md` güncellenir.
2. `build/build.sh` (veya `build/build.ps1`) `dist/` altında uygulama klasörünü, ZIP'i, kurulumu ve SHA256SUMS'u üretir.
3. `quickflow-vX.Y.Z` etiketi itildiğinde GitHub Actions Windows'ta test eder, smoke test çalıştırır ve paketleri
   yayın taslağı olarak yükler.
