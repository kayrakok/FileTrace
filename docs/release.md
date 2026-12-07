# Sürüm Yayınlama

1. `Directory.Build.props` içindeki `<Version>` değerini güncelleyin.
2. `CHANGELOG.md` dosyasına yeni sürüm bölümünü ekleyin.
3. Değişiklikleri gönderin ve CI'ın yeşil olduğunu doğrulayın.
   Varsayılan dala gönderilen ve henüz yayınlanmamış bir `<Version>` için CI, tüm testler geçtikten sonra sürümü
   **kendiliğinden yayınlar** (etiketi de oluşturur); aşağıdaki 4. adım bu durumda gerekmez. Yayınlanmış bir sürüm
   tekrar yayınlanmaz.
4. Etiket oluşturun ve gönderin **ya da** GitHub'da **Actions → CI → Run workflow** ile "release" alanına
   sürüm adını (ör. `v1.0.1`) girin; bu durumda etiketi iş akışı kendisi oluşturur:

   ```bash
   git tag v1.0.1
   git push origin v1.0.1
   ```

5. `.github/workflows/ci.yml` tam hattı (testler dahil) bu sürüm numarasıyla çalıştırır; her şey geçerse son iş
   (`release`) şu dosyalarla bir GitHub Release oluşturur:
   - `FileTrace-1.0.1-win-x64-setup.exe`
   - `FileTrace-1.0.1-win-x64-portable.zip`
   - `SHA256SUMS.txt`

   Sürüm notları `CHANGELOG.md` içindeki ilgili bölümden alınır.

## Yerel yayınlama

```powershell
./build/publish.ps1 -Version 1.0.1
# Inno Setup yoksa:
./build/publish.ps1 -SkipInstaller
```

Çıktılar `dist/` klasörüne yazılır.

## Kod imzalama

Uygulama şu anda imzasızdır; Windows SmartScreen ilk indirmelerde uyarı gösterebilir. Bir kod imzalama sertifikası
edinildiğinde `signtool` adımı `publish.ps1` içinde ISCC'den önce (EXE'ler) ve sonra (kurulum dosyası) eklenmelidir.
Sertifika ve parolası depoya **konulmamalı**, GitHub Actions gizli değişkenlerinde tutulmalıdır.
