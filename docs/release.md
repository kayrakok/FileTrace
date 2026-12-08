# Sürüm Yayınlama

1. `Directory.Build.props` içindeki `<Version>` değerini güncelleyin.
2. `CHANGELOG.md` dosyasına yeni sürüm bölümünü ekleyin.
3. Değişiklikleri gönderin ve CI'ın yeşil olduğunu doğrulayın.
4. Etiket oluşturun ve gönderin **ya da** GitHub'da **Actions → Release → Run workflow** ile sürüm adını
   (ör. `v1.0.1`) girin; bu durumda etiketi iş akışı kendisi oluşturur:

   ```bash
   git tag v1.0.1
   git push origin v1.0.1
   ```

5. `.github/workflows/release.yml` tam CI hattını (testler dahil) etiket sürümüyle çalıştırır ve şu dosyalarla bir
   GitHub Release oluşturur:
   - `FileTrace-1.1.0-win-x64.exe` (tek dosya; kendini kurar)
   - `FileTrace-1.1.0-win-x64-portable.zip`
   - `SHA256SUMS.txt`

   Sürüm notları `CHANGELOG.md` içindeki ilgili bölümden alınır.

   Sürüm oluşturmak için iş akışının depoya yazma izni gerekir. "Release" çalıştırması hemen
   **startup failure** ile biterse: **Settings → Actions → General → Workflow permissions** altında
   **Read and write permissions** seçeneğini işaretleyip kaydedin ve iş akışını yeniden çalıştırın.

## Yerel yayınlama

```powershell
./build/publish.ps1 -Version 1.1.0
```

Çıktılar `dist/` klasörüne yazılır.

## Kod imzalama

Uygulama şu anda imzasızdır; Windows SmartScreen ilk indirmelerde uyarı gösterebilir, Akıllı Uygulama Denetimi açık
bilgisayarlarda Windows tanımadığı imzasız dosyayı engelleyebilir. `publish.ps1`, `CODE_SIGN_PFX_BASE64` (PFX dosyasının
Base64 hali) ve `CODE_SIGN_PASSWORD` ortam değişkenleri varsa `FileTrace.exe`'yi `signtool` ile imzalar. CI bu
değerleri aynı adlı GitHub Actions gizli değişkenlerinden alır. Sertifika ve parolası depoya **konulmamalıdır**.
