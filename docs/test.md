# Testler

## Birim testleri (`tests/FileTrace.Tests`)

Her platformda çalışır (`dotnet test --project tests/FileTrace.Tests`). Kapsam:

- USN V2/V3 kayıt çözümleme, bozuk tampon dayanıklılığı
- Oturum mantığı: yeniden adlandırma, taşıma, ad + klasör değişikliği, geçici dosyalar, Geri Dönüşüm Kutusu, kutu boşaltma
- Sahte NTFS günlüğü (`FakeNtfsVolume`) üzerinde motor: ilk çalıştırma içe aktarımı, yeniden başlatmada sürekliliği,
  günlük sıfırlama, taşma (okuma sırasında dahil), geçersiz konum, sürücü çıkarma / takma, harf değişikliği
- Veritabanı: sürüm geçişi, arama (FTS ve kısa sorgular), yinelenen olay birleştirme, sürücüler arası taşıma ve kopya
  eşleştirme, saklama süresi, dışa aktarma, yedek / geri yükleme, bozulma kurtarma
- `FileSystemWatcher` izleyicisi ve anlık görüntü karşılaştırması (gerçek dosya sistemiyle)

## Entegrasyon testleri (`tests/FileTrace.IntegrationTests`)

Yalnızca Windows'ta, **yönetici** olarak ve `FILETRACE_IT=1` ile çalışır; aksi halde "atlandı" raporlanır.
Her test `diskpart` ile gerçek bir VHDX oluşturur, biçimlendirir, bağlar ve sonunda kaldırır.

| Test | Doğruladığı |
|---|---|
| TracksCreateRenameMoveModifyDeleteAndFolderMoves | Gerçek USN günlüğünden tüm olay türleri, klasör taşınınca alt öğe yolu, eski adla arama |
| SameNameRecreatedIsANewFileAndCopyIsDetected | Aynı adla yeniden oluşturmanın yeni dosya olması, kopya eşleştirme (özet ile) |
| RecycleBinIsDistinguishedAndRecoveryMakesACopy | Gerçek Geri Dönüşüm Kutusu, `$I` çözümleme, üzerine yazmayan kurtarma |
| ChangesWhileStoppedAreRecoveredFromTheJournalWithoutGap | Motor kapalıyken olan değişikliklerin günlükten okunması, çift kayıt olmaması |
| JournalResetCreatesAGapAndTrackingContinues | `fsutil usn deletejournal` sonrası boşluk kaydı ve devam |
| JournalWrapWhileStoppedCreatesAGap | Küçük günlüğün taşması sonrası boşluk kaydı |
| DriveDetachReattachWithNewLetterKeepsIdentityAndHistory | Sürücü çıkarma / takma, yeni harfle aynı kimlik |
| IdleEngineDoesNotSpinAndStopsPromptly | Boşta CPU harcamaması, hızlı kapanma (iptal) |
| Fat32UsesWatcherAndFindsOfflineChangesBySnapshot | FAT32'de canlı izleme ve çevrimdışı değişikliklerin anlık görüntüyle bulunması |

```powershell
# Yönetici PowerShell
$env:FILETRACE_IT = "1"
dotnet test --project tests/FileTrace.IntegrationTests
```

## Sürekli tümleştirme

`.github/workflows/ci.yml` her gönderimde `windows-latest` üzerinde:

1. Derleme, birim testleri, entegrasyon testleri
2. Gerçek motorla demo verisi üretimi (`DemoScenario`)
3. Yayınlama: uygulama klasörü, taşınabilir ZIP, kurulum EXE
4. Yayınlanan uygulamayla **ekran görüntüleri** (TR/EN, koyu/açık); WPF bağlama hataları dosyaya yazılır
5. Kurulum **duman testi**: sessiz kurulum → hizmet çalışıyor ve veritabanı oluşturuyor → sessiz kaldırma →
   hizmet ve program klasörü kalmamış olmalı

Ekran görüntüleri ve test sonuçları iş çıktısı (artifact) olarak indirilebilir.
