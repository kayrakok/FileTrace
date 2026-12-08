# Mimari

```
FileTrace.exe (WPF, asInvoker)          FileTrace.exe --service (Windows hizmeti, LocalSystem)
      │  MVVM, 7 ekran, tepsi                 │
      │  (taşınabilir / kullanıcı modunda      │
      │   motoru kendi içinde çalıştırır)      │
      ▼                                        ▼
FileTrace.Engine ── TrackingEngine ── UsnTracker (NTFS) / WatcherTracker (FAT, sınırlı mod)
      │                 │                HashWorker, SnapshotDiff, komut kuyruğu, bakım
      ▼                 ▼
FileTrace.Platform.Windows   FileTrace.Data (SQLite)          FileTrace.Core
  DeviceIoControl / USN        şema + sürüm geçişleri           USN kayıt çözümleme, oturum mantığı,
  aygıt bildirimleri           TraceStore (yazma)               DirectoryMap, yol araçları, ayarlar,
  Geri Dönüşüm Kutusu          TraceQueries (okuma)             $I dosyası çözümleme, günlükleme
```

## Çalışma biçimleri

FileTrace tek bir dosya olarak yayımlanır (`PublishSingleFile`, sıkıştırmasız): arayüz, kurulum/kaldırma
(`Services/Installer.cs`) ve hizmet (`Hosting/FileTraceService.cs`) aynı `FileTrace.exe` içindedir; giriş noktası
`Program.Main` komut satırına göre seçer. Akıllı Uygulama Denetimi her dosyayı ayrı değerlendirdiği için ayrı DLL'ler
ve yardımcı programlar kullanılmaz.

| Biçim | Motor | Veri klasörü |
|---|---|---|
| Kurulum (hizmet) | `FileTrace.exe --service` | `%ProgramData%\FileTrace` |
| Taşınabilir (`portable.txt`) | Uygulama içinde | `<uygulama>\Data` |
| Kullanıcı (hizmet yok) | Uygulama içinde | `%LOCALAPPDATA%\FileTrace` |

Arayüz ile hizmet arasındaki tek bağlantı veri klasörüdür: arayüz SQLite veritabanını (WAL kipinde) okur, komutları
`commands` tablosuna yazar ve `engine.signal` dosyasına dokunur. Hizmet bu dosyayı `FileSystemWatcher` ile izler
(yoklama yok). `settings.json` değiştiğinde motor ayarları otomatik yeniden yükler. Ağ soketi veya adlandırılmış
kanal kullanılmaz.

## NTFS USN takibi

1. **Sürücü kimliği:** `dosya sistemi + birim seri numarası` (`NTFS-1A2B3C4D`). Harf değişse de aynı kayıt kullanılır.
   Yollar veritabanında **sürücü harfi olmadan** saklanır ve ekranda sürücünün o anki harfiyle gösterilir.
2. **İlk çalıştırma:** MFT `FSCTL_ENUM_USN_DATA` ile taranarak klasör haritası (FRN → üst FRN + ad) kurulur.
   Ardından günlükte kalan kayıtlar iki geçişte içe aktarılır: önce harita günlüğün başına "geri sarılır",
   sonra kayıtlar ileri doğru oynatılır (kaynak: Geçmiş içe aktarımı, güven: orta).
3. **Sürekli okuma:** `FSCTL_READ_USN_JOURNAL` bekleme kipinde (overlapped G/Ç, iptal olayı + `CancelIoEx`).
4. **Oturum mantığı:** Bir dosyanın kayıtları `CLOSE` gelene kadar birleştirilir. Yeniden adlandırma eski/yeni ad
   kayıtlarının eşlenmesiyle, taşıma üst FRN değişimiyle bulunur. Aynı oturumda oluşturulup silinen geçici
   dosyalar atılır.
5. **Kalıcı okuma konumu:** `next_usn` ve açık oturumlar için `resume_usn`. Olaylar, klasör haritası değişiklikleri
   ve konum **tek bir işlemde** kaydedilir; çökme sonrası çift kayıt veya kayıp olmaz.
6. **Süreklilik denetimi** (`JournalStateEvaluator`): günlük kimliği değişti (sıfırlama), en eski kayıt konumumuzu
   geçti (taşma), konum geçersiz. Her durumda bir **takip boşluğu** kaydedilir ve günlükte kalanlar yeniden içe aktarılır.
   Okuma sırasında taşma da algılanır.
7. **Aygıt olayları:** `CM_Register_Notification` ile birim takma/çıkarma; "kaldırma sorgusu" gelince tanıtıcılar
   kapatılır, böylece USB sürücü güvenle çıkarılabilir.

## Veritabanı düzeyinde ilişkilendirme

- Aynı olayın farklı kaynaklardan gelen kopyaları birleştirilir; art arda gelen "değiştirildi" olayları 10 dakikada birleştirilir.
- Sürücüler arası taşıma: bir sürücüde silinen ve 3 dakika içinde başka sürücüde aynı ad + boyutla oluşan dosya
  "olası taşıma" olarak bağlanır. Aynı ad + boyut (ve özet varsa özet) kopyayı gösterir.
- Klasör taşındığında takip edilen tüm alt öğelerin yolları güncellenir.

## Veri modeli (SQLite)

`volumes`, `dirs` (klasör haritası), `files` (bilinen her öğe, durumu ve son yolu), `names` (ad/yol geçmişi,
FTS5 trigram dizini), `events`, `gaps`, `commands`, `snapshots`, `meta`. Yollar için büyük/küçük harf duyarsız
`PATH` sıralaması tanımlıdır; alt klasör sorguları aralık taramasıyla yapılır. Milyonlarca kayıt için dizinler,
sayfalama ve sanallaştırılmış listeler kullanılır.

Açılışta `quick_check` yapılır; bozulma varsa dosya ayrılır, en yeni yedek geri yüklenir (veya yeni veritabanı
oluşturulur) ve bu bir takip boşluğu olarak kaydedilir. Haftalık otomatik yedek (`VACUUM INTO`, son 3 tanesi tutulur).

## Gizlilik

- Ağ çağrısı yoktur; telemetri yoktur.
- Dosya içerikleri yalnızca kullanıcı açarsa (SHA-256 özet) ve en düşük öncelikte okunur.
- Günlük dosyalarında yollar varsayılan olarak kısaltılır.
