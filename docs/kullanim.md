# Kullanım Kılavuzu

## İlk çalıştırma

FileTrace açıldığında bağlı sürücüleri bulur ve takibe başlar. NTFS sürücülerde Windows'un değişiklik günlüğünde
hâlâ bulunan **son değişiklikler de içe aktarılır** (bu kayıtlar "orta güven" ile işaretlenir). Büyük sürücülerde
klasör yapısının okunması birkaç dakika sürebilir; bu sırada Sürücüler ekranında "Başlatılıyor" görünür.

## Dosyamı Bul

En önemli ekran budur.

1. Arama kutusuna dosyanın **eski adını, adının bir parçasını veya uzantısını** yazın (ör. `teklif`, `.xlsx`).
   Arama dosyanın sahip olduğu **tüm adlarda** yapılır.
2. Gerekirse **Filtreler** ile eski klasör, uzantı, sürücü, durum, tarih ve boyut aralığı belirleyin.
3. Soldan bir sonuç seçin. Sağ panelde:
   - **Bilinen son konum** ve "Gezginde göster" düğmesi,
   - Dosyanın **şu anda orada olup olmadığı** (diskte o an kontrol edilir),
   - Durum (mevcut, Geri Dönüşüm Kutusu'nda, silindi, başka sürücüde, bilinmiyor) ve **güven düzeyi**,
   - Konum geçmişi, eski adlar ve tüm olaylar.

FileTrace emin olmadığı durumda bunu açıkça yazar. Örneğin dosya kayıtlı yerinde yoksa ve nereye gittiği
kaydedilmemişse "bilinmiyor" der; tahmin yürütmez. Sürücüler arası taşıma ve kopya gibi eşleştirmeler
"olası" olarak gösterilir.

## Dosya Zaman Çizelgesi

Kaydedilen tüm olaylar yeniden eskiye listelenir. Olay türüne, sürücüye, tarih aralığına ve ad/yol metnine göre
süzebilirsiniz. Bir olaya çift tıklayınca dosyanın ayrıntısı açılır; sağ tık menüsünde "Gezginde göster" ve
"Yolu kopyala" vardır. **Takip boşlukları** da burada görünür: FileTrace'in çalışmadığı veya değişiklik günlüğünün
sıfırlandığı aralıklarda değişiklikler eksik olabilir.

## Klasör Geçmişi

Bir klasör yolu yazın veya seçin. O klasörde (isterseniz alt klasörlerinde de) olan değişiklikler listelenir.
Klasör taşınmışsa **eski yolunu** yazarak geçmişini görebilir ve yeni yerini öğrenebilirsiniz.

## Silinen Dosyalar

- **Geri Dönüşüm Kutusu** sekmesi: kutudaki öğeleri, asıl yollarıyla gösterir. **Kopya olarak kurtar**, seçtiğiniz
  klasöre ayrı bir kopya çıkarır; kutudaki öğeye dokunmaz, var olan hiçbir dosyanın üzerine yazmaz ve önce onay ister.
- **Kalıcı silinenler** sekmesi: kalıcı silinen veya kutu boşaltılırken silinen dosyaların nerede olduklarını ve
  ne zaman silindiklerini gösterir. FileTrace bir yedekleme aracı değildir; bu dosyaların içeriğini geri getiremez.

## Sürücüler

Her sürücünün takip yöntemi (değişiklik günlüğü veya canlı izleme), günlük boyutu, en eski kayıt tarihi, son olay ve
süreklilik (boşluk sayısı) görünür. Sürücü bazında takibi açıp kapatabilir, yeniden tarama başlatabilir ve kapalıysa
değişiklik günlüğünü açabilirsiniz. Sürücüler harfe göre değil **birim kimliğine** göre tanınır; USB bellek farklı
bir harfle takılsa da geçmişi korunur.

## Ayarlar

| Bölüm | Ayarlar |
|---|---|
| Takip | Yeni sürücüleri otomatik takip, gerekirse günlüğü açma, ilk çalıştırmada geçmişi içe aktarma, NTFS olmayan sürücüleri karşılaştırma, SHA-256 özet ve en büyük dosya boyutu, geçmişi saklama süresi |
| Takip edilen sürücüler | Sürücü bazında aç / kapat |
| Hariç tutulanlar | Klasörler ve uzantılar (geçici ve sistem dosyaları varsayılan olarak hariç) |
| Uygulama | Windows ile başlat, kapatınca arka planda çalış, bildirimler, tema, dil |
| Gizlilik | Günlüklerde yolları gizle, günlük ayrıntısı, bir klasörün veya tüm geçmişin silinmesi |
| Veritabanı | Yedek al, yedekten geri yükle, taşı, bütünlük denetimi, iyileştirme |
| Dışa aktar | Olaylar CSV, dosyalar JSON, ayarları dışa / içe aktar |

Ayarlar değiştirildiği anda kaydedilir ve takip motoru (hizmet dahil) otomatik olarak yeniden yükler.

## Sistem tepsisi

"Kapatınca arka planda çalış" açıksa pencereyi kapatmak uygulamayı bildirim alanına küçültür. Simgeye sağ
tıklayarak FileTrace'i açabilir, doğrudan "Dosyamı Bul"a gidebilir veya çıkabilirsiniz.

## Sorun giderme

| Durum | Çözüm |
|---|---|
| "Hizmet durdu" uyarısı | Uyarıdaki "Hizmeti başlat" düğmesi (yönetici onayı ister) |
| "Sınırlı takip" | Taşınabilir sürümü yönetici olarak başlatın veya kurulum sürümünü kullanın |
| Sürücüde "Değişiklik günlüğü kapalı" | Sürücüler ekranında "Değişiklik günlüğünü aç" |
| Veritabanı bozuldu | FileTrace açılışta bunu algılar, bozuk dosyayı ayırır ve son yedekten kurtarır; bu bir takip boşluğu olarak kaydedilir |
