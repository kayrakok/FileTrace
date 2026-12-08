namespace QuickFlow.Core.Localization;

/// <summary>String tables: [0] = Türkçe (default), [1] = English.</summary>
public static partial class Strings
{
    public static readonly Dictionary<string, string[]> Table = Build();

    private static Dictionary<string, string[]> Build()
    {
        var t = new Dictionary<string, string[]>(StringComparer.Ordinal);
        AddCore(t);
        AddApp(t);
        return t;
    }

    private static void A(Dictionary<string, string[]> t, string key, string tr, string en)
    {
        if (!t.TryAdd(key, [tr, en])) throw new InvalidOperationException("Duplicate string key: " + key);
    }

    private static void AddCore(Dictionary<string, string[]> t)
    {
        // Actions
        A(t, "action.copy", "Kopyala", "Copy");
        A(t, "action.copyExpression", "İşlemle birlikte kopyala", "Copy with expression");
        A(t, "action.copyPath", "Yolu kopyala", "Copy path");
        A(t, "action.copyWithUnit", "Birimle birlikte kopyala", "Copy with unit");
        A(t, "action.fileDetails", "Dosya bilgileri", "File details");
        A(t, "action.openCalculator", "Hesap makinesinde aç", "Open in calculator");
        A(t, "action.openConverter", "Dönüştürücüde aç", "Open in converter");
        A(t, "action.openTextTools", "Metin Araçları'nda aç", "Open in Text Tools");
        A(t, "action.reveal", "Klasörde göster", "Show in folder");

        // Calculator
        A(t, "calc.subtitle", "{0} · Sonucu kopyalamak için Enter", "{0} · Press Enter to copy");
        A(t, "calc.error.args", "Fonksiyon için argüman sayısı yanlış", "Wrong number of arguments");
        A(t, "calc.error.divZero", "Sıfıra bölme tanımsız", "Division by zero is undefined");
        A(t, "calc.error.empty", "İfade boş", "Expression is empty");
        A(t, "calc.error.factorial", "Faktöriyel yalnızca negatif olmayan tam sayılar için", "Factorial needs a non-negative integer");
        A(t, "calc.error.log", "Logaritma yalnızca pozitif sayılar için", "Logarithm needs a positive number");
        A(t, "calc.error.negativeRoot", "Negatif sayının karekökü gerçel değil", "Square root of a negative number is not real");
        A(t, "calc.error.overflow", "Sonuç çok büyük", "Result is too large");
        A(t, "calc.error.paren", "Parantezler eşleşmiyor", "Parentheses do not match");
        A(t, "calc.error.syntax", "İfade anlaşılamadı", "Could not understand the expression");
        A(t, "calc.error.tooDeep", "İfade çok karmaşık", "Expression is too complex");
        A(t, "calc.error.tooLong", "İfade çok uzun", "Expression is too long");
        A(t, "calc.error.undefined", "Sonuç tanımsız", "Result is undefined");
        A(t, "calc.error.unknown", "Bilinmeyen fonksiyon veya sabit", "Unknown function or constant");

        // Dates
        A(t, "date.days", "{0} gün", "{0} days");
        A(t, "date.daysShort", "{0} gün", "{0} d");
        A(t, "date.months", "{0} ay", "{0} mo");
        A(t, "date.years", "{0} yıl", "{0} y");
        A(t, "date.weeks", "{0} hafta {1} gün", "{0} weeks {1} days");
        A(t, "date.offsetSubtitle", "{0} tarihinden {1} gün sonra/önce", "{1} days from/before {0}");
        A(t, "date.passed", "{0} geçti ({1} önce)", "{0} has passed ({1} ago)");
        A(t, "date.since", "{0} tarihinden bu yana · {1}", "Since {0} · {1}");
        A(t, "date.until", "{0} tarihine kadar · {1} · {2}", "Until {0} · {1} · {2}");

        // Finance
        A(t, "finance.loan.title", "Aylık taksit: {0} ({1} ay)", "Monthly payment: {0} ({1} months)");
        A(t, "finance.loan.subMonthly", "{0} kredi · aylık %{1} faiz · toplam geri ödeme {2} · toplam faiz {3}", "{0} loan · {1}% monthly interest · total repayment {2} · total interest {3}");
        A(t, "finance.loan.subYearly", "{0} kredi · yıllık %{1} faiz · toplam geri ödeme {2} · toplam faiz {3}", "{0} loan · {1}% yearly interest · total repayment {2} · total interest {3}");
        A(t, "finance.loan.hint", "Kredi: kredi <tutar> <aylık faiz %> <ay>  ·  örnek: kredi 100000 %3,5 12", "Loan: loan <amount> <yearly rate %> <months>  ·  e.g. loan 100000 5% 36");
        A(t, "finance.compound.hint", "Bileşik faiz: bileşik <anapara> <yıllık %> <yıl>  ·  örnek: bileşik 10000 %40 2", "Compound interest: compound <principal> <yearly %> <years>  ·  e.g. compound 10000 5% 10");
        A(t, "finance.compound.sub", "{0} anapara · yıllık %{1} · {2} yıl (yıllık bileşik) · faiz {3}", "{0} principal · {1}% yearly · {2} years (compounded yearly) · interest {3}");
        A(t, "finance.vat.hint", "KDV: kdv <tutar> [oran]  ·  örnek: kdv 1000 %20", "VAT: vat <amount> [rate]  ·  e.g. vat 1000 20%");
        A(t, "finance.vat.plus", "KDV dahil: {0}", "Including VAT: {0}");
        A(t, "finance.vat.plusSub", "{0} + %{1} KDV ({2})", "{0} + {1}% VAT ({2})");
        A(t, "finance.vat.minus", "KDV hariç: {0}", "Excluding VAT: {0}");
        A(t, "finance.vat.minusSub", "{0} tutarı %{1} KDV içeriyorsa · KDV {2}", "If {0} includes {1}% VAT · VAT {2}");
        A(t, "finance.discount.hint", "İndirim: indirim <fiyat> <yüzde>  ·  örnek: indirim 250 %15", "Discount: discount <price> <percent>  ·  e.g. discount 250 15%");
        A(t, "finance.discount.sub", "{0} fiyatına %{1} indirim · kazanç {2}", "{1}% off {0} · you save {2}");
        A(t, "finance.change.sub", "{0} → {1} yüzde değişim", "Percent change {0} → {1}");

        // Units
        A(t, "unitcat.length", "Uzunluk", "Length");
        A(t, "unitcat.mass", "Ağırlık", "Weight");
        A(t, "unitcat.temperature", "Sıcaklık", "Temperature");
        A(t, "unitcat.area", "Alan", "Area");
        A(t, "unitcat.volume", "Hacim", "Volume");
        A(t, "unitcat.speed", "Hız", "Speed");
        A(t, "unitcat.data", "Veri depolama", "Data storage");
        A(t, "unitcat.time", "Zaman", "Time");
        A(t, "unitcat.energy", "Enerji", "Energy");
        A(t, "unitcat.pressure", "Basınç", "Pressure");

        // Currency
        A(t, "currency.current", "{0} · {1} tarihli kur · {2} güncellendi", "{0} · rates of {1} · updated {2}");
        A(t, "currency.lastKnown", "Son bilinen kur · {0} · {1} tarihli · {2} alındı", "Last known rates · {0} · of {1} · fetched {2}");
        A(t, "currency.staleWarning", "Güncel değil: kurlar {0} alındı (bağlantı yok veya kaynak yanıt vermiyor).", "Not current: rates were fetched {0} (no connection or the source is not responding).");
        A(t, "currency.unavailable", "Kur bilgisi henüz yok", "No exchange rates yet");
        A(t, "currency.unavailableSub", "Kurlar internetten alınıyor; bağlantınızı kontrol edin. Sonra tekrar deneyin.", "Rates are being downloaded; check your connection and try again.");
        A(t, "currency.offlineDisabled", "Çevrimiçi kur alma Ayarlar'da kapalı.", "Online rates are turned off in Settings.");
        A(t, "time.daysAgo", "{0} gün önce", "{0} days ago");
        A(t, "time.hoursAgo", "{0} saat önce", "{0} hours ago");

        // Text
        A(t, "text.uuid.v4", "Yeni UUID (v4) · kopyalamak için Enter", "New UUID (v4) · Enter to copy");
        A(t, "text.uuid.upper", "UUID büyük harf", "UUID upper case");
        A(t, "text.uuid.v7", "Zaman sıralı UUID (v7)", "Time-ordered UUID (v7)");
        A(t, "text.hash.hint", "Örnek: hash merhaba  ·  md5, sha1, sha256, sha512", "Example: hash hello  ·  md5, sha1, sha256, sha512");
        A(t, "text.hash.sub", "{0} özeti (UTF-8)", "{0} hash (UTF-8)");
        A(t, "text.base64.hint", "Örnek: base64 merhaba", "Example: base64 hello");
        A(t, "text.base64.encoded", "Base64 kodlanmış", "Base64 encoded");
        A(t, "text.base64.decoded", "Base64 çözülmüş", "Base64 decoded");
        A(t, "text.base64.invalid", "Geçerli bir Base64 metni değil", "Not valid Base64 text");
        A(t, "text.url.hint", "Örnek: url a b&c", "Example: url a b&c");
        A(t, "text.url.encoded", "URL kodlanmış", "URL encoded");
        A(t, "text.url.decoded", "URL çözülmüş", "URL decoded");
        A(t, "text.case.upper", "BÜYÜK HARF", "UPPER CASE");
        A(t, "text.case.lower", "küçük harf", "lower case");
        A(t, "text.case.title", "Baş Harfleri Büyük", "Title Case");
        A(t, "text.case.camel", "camelCase", "camelCase");
        A(t, "text.case.snake", "snake_case", "snake_case");
        A(t, "text.case.kebab", "kebab-case", "kebab-case");
        A(t, "text.case.pascal", "PascalCase", "PascalCase");
        A(t, "text.slug", "URL dostu metin (slug)", "URL slug");
        A(t, "text.reverse", "Ters çevrilmiş metin", "Reversed text");
        A(t, "text.count.hint", "Örnek: say Bugün hava güzel.", "Example: count The weather is nice.");
        A(t, "text.count.title", "{0} karakter · {1} kelime", "{0} characters · {1} words");
        A(t, "text.count.sub", "{0} boşluksuz karakter · {1} cümle · {2} bayt (UTF-8)", "{0} characters without spaces · {1} sentences · {2} bytes (UTF-8)");
        A(t, "text.json.hint", "JSON yapıştırın: json {\"a\":1}", "Paste JSON: json {\"a\":1}");
        A(t, "text.json.valid", "Geçerli JSON · biçimlendirilmiş hâli kopyalamak için Enter", "Valid JSON · Enter to copy formatted");
        A(t, "text.json.invalid", "Geçersiz JSON (satır {0}, konum {1})", "Invalid JSON (line {0}, position {1})");
        A(t, "text.json.copyCompact", "Sıkıştırılmış JSON'u kopyala", "Copy minified JSON");

        // QR
        A(t, "qr.result", "QR kod oluştur · Stüdyoda aç", "Create QR code · open in studio");
        A(t, "qr.openStudio", "QR Stüdyosu'nu aç", "Open QR Studio");
        A(t, "qr.hint", "Örnek: qr https://example.com", "Example: qr https://example.com");
        A(t, "qr.wifi", "Wi-Fi QR kodu oluştur", "Create a Wi-Fi QR code");
        A(t, "qr.tooLong", "Metin bir QR kod için çok uzun", "Text is too long for a QR code");
        A(t, "qr.copyImage", "QR görüntüsünü kopyala", "Copy QR image");
        A(t, "qr.make", "QR kod yap", "Make a QR code");

        // Timer
        A(t, "timer.start", "{0} zamanlayıcı başlat", "Start a {0} timer");
        A(t, "timer.endsAt", "{0} saatinde biter", "Ends at {0}");
        A(t, "timer.preset", "Hazır zamanlayıcı", "Preset timer");
        A(t, "timer.open", "Zamanlayıcı ve kronometreyi aç", "Open timer & stopwatch");
        A(t, "timer.startStopwatch", "Kronometreyi başlat", "Start the stopwatch");
        A(t, "timer.pomodoro", "Pomodoro odak süresi", "Pomodoro focus session");
        A(t, "timer.invalid", "Süre anlaşılamadı", "Could not understand the duration");
        A(t, "timer.hint", "Örnek: timer 15m · zamanlayıcı 1sa 30dk · timer 5:00 çay", "Example: timer 15m · timer 1h 30m · timer 5:00 tea");

        // Notes
        A(t, "notes.create", "Not oluştur: {0}", "Create note: {0}");
        A(t, "notes.createSub", "Enter ile kaydedilir · Notlar'da düzenleyebilirsiniz", "Saved with Enter · edit it in Notes");
        A(t, "notes.open", "Notları aç", "Open notes");
        A(t, "notes.hint", "Hızlı not için: not yeni fikir", "Quick note: note new idea");
        A(t, "notes.match", "Not · {0} · {1}", "Note · {0} · {1}");
        A(t, "notes.uncategorized", "Kategorisiz", "Uncategorized");

        // Clipboard
        A(t, "clip.disabled", "Pano geçmişi kapalı · Ayarlar'dan açabilirsiniz", "Clipboard history is off · turn it on in Settings");
        A(t, "clip.empty", "Pano geçmişi boş", "Clipboard history is empty");
        A(t, "clip.image", "Görüntü {0}×{1}", "Image {0}×{1}");
        A(t, "clip.sub", "{0} · {1} · {2}", "{0} · {1} · {2}");
        A(t, "clip.openHistory", "Pano geçmişini aç", "Open clipboard history");
        A(t, "clip.kind.text", "Metin", "Text");
        A(t, "clip.kind.link", "Bağlantı", "Link");
        A(t, "clip.kind.image", "Görüntü", "Image");
        A(t, "clip.kind.files", "Dosyalar", "Files");

        // Apps & files
        A(t, "apps.application", "Uygulama", "Application");
        A(t, "apps.storeApp", "Microsoft Store uygulaması", "Microsoft Store app");
        A(t, "apps.switchTo", "Açık pencereye geç · {0}", "Switch to open window · {0}");
        A(t, "apps.typeName", "Uygulama adını yazın", "Type an application name");
        A(t, "files.indexed", "{0} dosya ve klasör dizinde", "{0} files and folders indexed");
        A(t, "files.indexing", "Dosyalar dizine ekleniyor…", "Indexing files…");
        A(t, "files.none", "Eşleşen dosya bulunamadı", "No matching files");
        A(t, "files.typeName", "Dosya adının bir kısmını yazın", "Type part of a file name");
        A(t, "custom.sub", "Kısayol \"{0}\" · {1}", "Shortcut \"{0}\" · {1}");
        A(t, "web.open", "Aç: {0}", "Open {0}");
        A(t, "web.search", "Web'de ara: \"{0}\" ({1})", "Search the web for \"{0}\" ({1})");

        // System commands
        A(t, "sys.command", "Sistem komutu", "System command");
        A(t, "sys.confirmNote", "Sistem komutu · onay istenir", "System command · asks for confirmation");
        A(t, "sys.Lock", "Bilgisayarı kilitle", "Lock the computer");
        A(t, "sys.Sleep", "Uyku moduna al", "Sleep");
        A(t, "sys.Restart", "Yeniden başlat", "Restart");
        A(t, "sys.Shutdown", "Bilgisayarı kapat", "Shut down");
        A(t, "sys.SignOut", "Oturumu kapat", "Sign out");
        A(t, "sys.EmptyRecycleBin", "Geri Dönüşüm Kutusu'nu boşalt", "Empty the Recycle Bin");
        A(t, "sys.OpenRecycleBin", "Geri Dönüşüm Kutusu'nu aç", "Open the Recycle Bin");
        A(t, "sys.TaskManager", "Görev Yöneticisi", "Task Manager");
        A(t, "sys.WindowsSettings", "Windows Ayarları", "Windows Settings");
        A(t, "sys.ControlPanel", "Denetim Masası", "Control Panel");
        A(t, "sys.FileExplorer", "Dosya Gezgini", "File Explorer");
        A(t, "sys.QuickFlowSettings", "QuickFlow ayarları", "QuickFlow settings");
        A(t, "sys.QuickFlowQuit", "QuickFlow'dan çık", "Quit QuickFlow");

        // Tools
        A(t, "tool.Home", "QuickFlow Stüdyo", "QuickFlow Studio");
        A(t, "tool.Home.desc", "Tüm araçlar tek yerde", "All tools in one place");
        A(t, "tool.Clipboard", "Pano Geçmişi", "Clipboard History");
        A(t, "tool.Clipboard.desc", "Kopyaladıklarınızı bulun, sabitleyin, yeniden kopyalayın", "Find, pin and re-copy what you copied");
        A(t, "tool.TextTools", "Metin Araçları", "Text Tools");
        A(t, "tool.TextTools.desc", "Dönüştür, temizle, karşılaştır, JSON, Base64, hash", "Convert, clean, compare, JSON, Base64, hash");
        A(t, "tool.QrStudio", "QR Stüdyosu", "QR Studio");
        A(t, "tool.QrStudio.desc", "Metin, bağlantı, Wi-Fi, e-posta ve telefon için QR kod", "QR codes for text, links, Wi-Fi, e-mail and phone");
        A(t, "tool.Notes", "Hızlı Notlar", "Quick Notes");
        A(t, "tool.Notes.desc", "Otomatik kaydedilen notlar ve kategoriler", "Auto-saved notes with categories");
        A(t, "tool.Timer", "Zamanlayıcı ve Kronometre", "Timer & Stopwatch");
        A(t, "tool.Timer.desc", "Geri sayım, tur süreleri ve bildirimler", "Countdowns, laps and notifications");
        A(t, "tool.Files", "Dosya İşlemleri", "File Actions");
        A(t, "tool.Files.desc", "Dosya bilgisi, hash ve toplu yeniden adlandırma", "File details, hashes and batch rename");
        A(t, "tool.Converter", "Dönüştürücü", "Converter");
        A(t, "tool.Converter.desc", "Birim ve döviz dönüştürme", "Unit and currency conversion");
        A(t, "tool.Calculator", "Hesap Makinesi", "Calculator");
        A(t, "tool.Calculator.desc", "İfadeler, yüzde, tarih ve finans hesapları", "Expressions, percentages, dates and finance");
        A(t, "tool.Settings", "Ayarlar", "Settings");
        A(t, "tool.Settings.desc", "Kısayol, tema, dil, gizlilik ve yedekleme", "Hotkey, theme, language, privacy and backup");

        // File errors
        A(t, "file.error.access", "Erişim reddedildi", "Access denied");
        A(t, "file.error.emptyName", "Ad boş olamaz", "Name cannot be empty");
        A(t, "file.error.invalidChars", "Ad geçersiz karakter içeriyor (\\ / : * ? \" < > |)", "Name contains invalid characters (\\ / : * ? \" < > |)");
        A(t, "file.error.invalidName", "Ad nokta veya boşlukla bitemez", "Name cannot end with a dot or space");
        A(t, "file.error.nameTooLong", "Ad çok uzun", "Name is too long");
        A(t, "file.error.outside", "Hedef klasör dışına çıkılamaz", "Target must stay in the same folder");
        A(t, "file.error.reservedName", "Bu ad Windows tarafından ayrılmış", "This name is reserved by Windows");
        A(t, "rename.error.duplicate", "Aynı ad birden fazla dosyaya verilecek", "The same name would be used twice");
        A(t, "rename.error.exists", "Bu adda bir dosya zaten var", "A file with this name already exists");
        A(t, "rename.error.io", "Dosya kullanımda veya yeniden adlandırılamadı", "File is in use or could not be renamed");
        A(t, "rename.error.missing", "Dosya artık yok", "File no longer exists");
        A(t, "rename.error.regex", "Düzenli ifade geçersiz", "Invalid regular expression");
    }
}
