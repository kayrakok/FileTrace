# QuickFlow Kullanım Kılavuzu

## 1. İlk adımlar

1. QuickFlow'u kurun veya taşınabilir ZIP'i açıp `QuickFlow.exe`yi çalıştırın.
2. İlk açılışta Stüdyo penceresi hoş geldiniz ekranıyla açılır. Sonra QuickFlow sistem tepsisinde bekler.
3. Herhangi bir yerde **Alt+Space** tuşlarına basın: başlatıcı imlecin bulunduğu ekranda açılır.
4. Yazın, okla seçin, **Enter** ile çalıştırın. **Esc** kapatır.

`Alt+Space` başka bir uygulama tarafından kullanılıyorsa QuickFlow bunu bildirir ve Ayarlar > Kısayol bölümünü açar;
burada boştaki alternatiflerden (ör. `Ctrl+Alt+Space`, `Alt+Shift+Space`, `Alt+Q`) birini seçebilir ya da kendi
birleşiminizi kaydedebilirsiniz.

## 2. Başlatıcı klavye kısayolları

| Tuş | İşlev |
|---|---|
| Enter | Seçili sonucu çalıştır (çoğu sonuç için: kopyala / aç) |
| Ctrl+Enter veya Shift+Enter | İkincil eylem (ör. klasörde göster, işlemle birlikte kopyala) |
| ↑ / ↓, PgUp / PgDn | Sonuçlar arasında gezin |
| Tab | Sonucu kutuya tamamla |
| Ctrl+C | Seçili sonucun metnini kopyala |
| Alt+1 … Alt+9 | 1.–9. sonucu doğrudan çalıştır |
| Ctrl+, | Ayarlar |
| Sağ tık | Sonucun tüm eylemleri |
| Esc | Önce kutuyu temizler, boşsa kapatır |

## 3. Komutlar

Çoğu şey anahtar kelime gerektirmez: `250/5`, `10 km mile`, `100 usd try` doğrudan çalışır. Belirli bir modülü
zorlamak için anahtar kelimeleri kullanın:

| Modül | Anahtar kelimeler | Örnek |
|---|---|---|
| Hesap | `=`, `hesap`, `calc` | `= 2^10`, `hesap 18% of 250` |
| Tarih | — | `bugün + 45 gün`, `01.01.2026 - 30.06.2026`, `yılbaşına kaç gün` |
| Finans | `kredi`, `loan`, `kdv`, `vat`, `faiz`, `indirim`, `değişim` | `kredi 100000 3 12`, `kdv 1500`, `indirim 800 25` |
| Birim | `çevir`, `convert` | `5 lb kg`, `72 f c`, `1 gb mb` |
| Döviz | `kur`, `döviz`, `fx` | `100 usd try`, `50 € $`, `kur eur` |
| Metin | `uuid`, `hash`, `md5`, `sha1`, `sha512`, `base64`, `b64d`, `url`, `urldecode`, `upper`, `lower`, `title`, `slug`, `camel`, `snake`, `kebab`, `pascal`, `say`, `count`, `json`, `ters` | `slug Merhaba Dünya` |
| QR | `qr`, `karekod` | `qr https://example.com` |
| Zamanlayıcı | `timer`, `zamanlayıcı`, `alarm`, `pomodoro`, `kronometre` | `timer 15m`, `timer 1s30dk çay`, `kronometre` |
| Not | `not`, `note`; listelemek için `notlar` | `not yarın faturayı öde` |
| Pano | `pano`, `clip`, `cb` | `pano fatura` |
| Uygulama | `app`, `uygulama`, `aç` | `app chrome` |
| Dosya | `file`, `dosya`, `bul`, `klasör` | `file rapor.pdf` |
| Web | `web`, `google`, `g` | `g wpf binding` |

Ayrıca sistem komutları (Kilitle, Uyku, Yeniden başlat, Kapat, Oturumu kapat, Geri Dönüşüm Kutusu'nu boşalt, Görev
Yöneticisi, Windows Ayarları…) adlarıyla bulunur. Kapatma, yeniden başlatma, oturum kapatma, uyku ve geri dönüşüm
kutusunu boşaltma her zaman onay ister.

### Özel komutlar ve takma adlar

Ayarlar > Komutlar ve takma adlar:

- **Özel komut:** bir anahtar kelimeyi dosya, klasör, program ya da web adresine bağlar. Web adresinde `{query}`
  yazdıklarınızla değiştirilir. Örnek: `gh` → `https://github.com/search?q={query}`; sonra `gh wpf`.
- **Takma ad:** bir komut için kısa kelime. Örnek: `z` → `timer`; sonra `z 10m`.

## 4. Stüdyo

Başlatıcıda “Stüdyo'yu aç”, sistem tepsisi menüsü veya Başlat menüsündeki QuickFlow kısayolu Stüdyo'yu açar.

- **Pano:** arama, Tümü/Metin/Bağlantı/Görüntü/Sabitlenen filtreleri. Enter veya çift tık kopyalar, Delete siler,
  Ctrl+P sabitler. “Geçmişi temizle” sabitlenenleri korur.
- **Notlar:** yazarken otomatik kaydedilir. Kategori alanı yazılan değeri kategori yapar; listeden kategoriye göre
  filtreleyin. Ctrl+N yeni not.
- **Hesap makinesi:** canlı sonuç, oturum geçmişi; kredi, KDV ve bileşik getiri hesaplayıcıları.
- **Dönüştürücü:** birim (10 kategori) ve döviz sekmeleri. Döviz sekmesindeki bant kurun durumunu gösterir:
  yeşil = güncel, sarı = güncel değil (kaç saat/gün önce alındığı yazılır), kırmızı = kur yok.
- **Metin araçları:** dönüştürme işlemleri ve satır satır karşılaştırma.
- **QR Stüdyo:** tür seçin, alanları doldurun; boyut ve hata düzeltme seviyesini ayarlayın; PNG kaydedin veya kopyalayın.
- **Zamanlayıcı:** süre (`10m`, `1s30dk`, `25:00`) ve isteğe bağlı etiket girin ya da hazır sürelere tıklayın.
  Zamanlayıcılar pencere kapalıyken de çalışır.
- **Dosyalar:** bir dosyayı sürükleyin; bilgileri görün, hash hesaplayın ve beklenen hash ile doğrulayın.
  **Toplu yeniden adlandırma** sekmesinde kurallar (bul/değiştir, regex, önek/sonek, şablon `{name} {n} {date} {ext}`,
  harf düzeni, uzantı) önce önizlenir. Çakışan ya da geçersiz adlar uygulanmaz; var olan dosyanın üzerine asla
  yazılmaz; “Geri al” son işlemi geri döndürür.

## 5. Ayarlar

| Bölüm | Seçenekler |
|---|---|
| Genel | Dil (Türkçe/English), tema (sistem/koyu/açık), animasyon (tam/azaltılmış/kapalı), Windows ile başlat, tepsi simgesi, odak kaybında gizle, son aramayı hatırla, bildirimler, zamanlayıcı sesi |
| Kısayol | Kısayol kaydedici, durum, boştaki alternatifler |
| Arama | Uygulama/pencere/dosya araması, web önerisi ve arama motoru, en fazla sonuç, kullanımdan öğrenme, trigonometri birimi, aranacak klasörler, derinlik, gizli dosyalar, yeniden tarama |
| Favoriler | Başlatıcı boşken gösterilen araçlar |
| Komutlar | Özel komutlar ve takma adlar |
| Pano | Aç/kapat, hassas veri filtresi, görüntüler, saklama süresi, en fazla öğe, çıkışta temizle, hariç tutulan uygulamalar, tüm geçmişi sil |
| Döviz | Çevrimiçi kur alma, varsayılan para birimi, kur durumu ve yenileme |
| Veri ve gizlilik | Veri klasörü (aç/değiştir), yedek al/geri yükle, kullanım geçmişini sil |

### Yedekleme ve geri yükleme

“Yedek al” notları, pano geçmişini, kullanım bilgisini, kur önbelleğini ve ayarları tek bir `.qfbackup` dosyasına
yazar. “Geri yükle” dosyayı önce doğrular (bozuk ya da yabancı dosyalar reddedilir), onayınızı alır ve QuickFlow'u
yeniden başlatır. Önceki dosyalar `.before-restore` uzantısıyla saklanır.

### Veri klasörünü değiştirme

Seçtiğiniz klasöre mevcut verileriniz kopyalanır ve QuickFlow yeniden başlar. Hedefte zaten QuickFlow verisi varsa
üzerine yazılmaz, o veriler kullanılır. Eski klasör silinmez.

## 6. Komut satırı

| Argüman | İşlev |
|---|---|
| `--minimized` | Pencere açmadan tepside başla (Windows ile başlatırken kullanılır) |
| `--show` | Başlatıcıyı aç (çalışan örneğe iletilir) |
| `--studio`, `--settings` | Stüdyo'yu / Ayarlar'ı aç |
| `--quit` | Çalışan QuickFlow'u kapat |
| `--data-dir <klasör>` | Bu çalıştırma için başka veri klasörü kullan |
| `--smoke-test <klasör>` | Yalıtılmış uçtan uca kendi kendini test (CI için) |

## 7. Sorun giderme

- **Kısayol çalışmıyor:** Ayarlar > Kısayol'daki duruma bakın; kullanımda ise bir alternatif seçin.
- **Uygulama bulunamıyor:** Ayarlar > Arama > Yeniden tara.
- **Kur “güncel değil”:** internet bağlantınızı kontrol edin ve Dönüştürücü'de “Kurları yenile”ye basın. Gösterilen
  tutarlar son başarılı indirmenin tarihini taşır.
- **Günlükler:** Ayarlar > Hakkında > Günlükleri aç (`%LOCALAPPDATA%\QuickFlow\logs`). Günlüklerde kişisel içerik yoktur.
