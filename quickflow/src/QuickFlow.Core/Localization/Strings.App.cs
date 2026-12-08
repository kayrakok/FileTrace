namespace QuickFlow.Core.Localization;

public static partial class Strings
{
    /// <summary>Strings used by the Windows application (launcher, studio pages, tray, dialogs).</summary>
    private static void AddApp(Dictionary<string, string[]> t)
    {
        // Common
        A(t, "app.name", "QuickFlow", "QuickFlow");
        A(t, "common.cancel", "Vazgeç", "Cancel");
        A(t, "common.ok", "Tamam", "OK");
        A(t, "common.yes", "Evet, devam et", "Yes, continue");
        A(t, "common.delete", "Sil", "Delete");
        A(t, "error.startup", "QuickFlow başlatılamadı. Ayrıntılar günlük dosyasında.", "QuickFlow could not start. Details are in the log file.");
        A(t, "error.title", "Beklenmeyen bir sorun oluştu", "Something went wrong");
        A(t, "error.unexpected", "İşlem tamamlanamadı. QuickFlow çalışmaya devam ediyor; ayrıntılar günlük dosyasına yazıldı.", "The operation could not be completed. QuickFlow keeps running; details were written to the log file.");
        A(t, "hotkey.conflictTitle", "Kısayol kullanılamıyor", "Shortcut unavailable");
        A(t, "hotkey.conflictBody", "{0} başka bir uygulama tarafından kullanılıyor. Ayarlar'dan başka bir kısayol seçin.", "{0} is used by another app. Pick a different shortcut in Settings.");

        // Launcher
        A(t, "launcher.placeholder", "Ara, hesapla, dönüştür… (ör. 100 usd try)", "Search, calculate, convert… (e.g. 100 usd eur)");
        A(t, "launcher.favorites", "Favoriler", "Favorites");
        A(t, "launcher.recentTitle", "Son kullanılanlar", "Recent");
        A(t, "launcher.recent", "Son kullanılan", "Recently used");
        A(t, "launcher.results", "Sonuçlar", "Results");
        A(t, "launcher.try", "Deneyin:", "Try:");
        A(t, "launcher.hintRun", "çalıştır", "run");
        A(t, "launcher.hintClose", "kapat", "close");
        A(t, "launcher.openStudio", "Stüdyo'yu aç", "Open Studio");
        A(t, "launcher.run", "Çalıştır", "Run");
        A(t, "launcher.copied", "Panoya kopyalandı", "Copied to clipboard");

        // Executor
        A(t, "exec.notFound", "Bulunamadı: {0}", "Not found: {0}");
        A(t, "exec.badUrl", "Bu adres güvenli değil; yalnızca http, https ve mailto açılır.", "This address is not allowed; only http, https and mailto can be opened.");
        A(t, "exec.badApp", "Uygulama kimliği geçersiz.", "Invalid application id.");
        A(t, "exec.windowGone", "Pencere artık açık değil.", "The window is no longer open.");
        A(t, "exec.clipGone", "Bu pano öğesi artık yok.", "This clipboard item no longer exists.");
        A(t, "exec.failed", "İşlem yapılamadı.", "Could not complete the action.");
        A(t, "timer.started", "Zamanlayıcı başladı", "Timer started");
        A(t, "timer.startedBody", "{0} sonra haber vereceğim.", "I'll let you know in {0}.");
        A(t, "timer.finished", "Süre doldu", "Time's up");
        A(t, "timer.finishedBody", "{0} zamanlayıcısı tamamlandı.", "Timer {0} has finished.");
        A(t, "sys.confirm.Restart", "Bilgisayar yeniden başlatılsın mı? Kaydedilmemiş işler kaybolabilir.", "Restart the computer? Unsaved work may be lost.");
        A(t, "sys.confirm.Shutdown", "Bilgisayar kapatılsın mı? Kaydedilmemiş işler kaybolabilir.", "Shut down the computer? Unsaved work may be lost.");
        A(t, "sys.confirm.SignOut", "Oturum kapatılsın mı? Açık uygulamalar kapanır.", "Sign out? Open apps will close.");
        A(t, "sys.confirm.EmptyRecycleBin", "Geri Dönüşüm Kutusu kalıcı olarak boşaltılsın mı? Bu işlem geri alınamaz.", "Permanently empty the Recycle Bin? This cannot be undone.");
        A(t, "sys.confirm.Sleep", "Bilgisayar uyku moduna alınsın mı?", "Put the computer to sleep?");

        // Tray
        A(t, "tray.open", "Başlatıcıyı aç ({0})", "Open launcher ({0})");
        A(t, "tray.studio", "Stüdyo", "Studio");
        A(t, "tray.pauseClipboard", "Pano geçmişini duraklat", "Pause clipboard history");
        A(t, "tray.quit", "Çıkış", "Quit");
        A(t, "tray.tooltip", "QuickFlow · {0}", "QuickFlow · {0}");

        // Studio shell
        A(t, "nav.home", "Ana sayfa", "Home");
        A(t, "nav.tools", "ARAÇLAR", "TOOLS");
        A(t, "studio.openLauncher", "Başlatıcı", "Launcher");

        // Home
        A(t, "home.title", "Akışınız hazır", "Your flow is ready");
        A(t, "home.welcomeTitle", "QuickFlow'a hoş geldiniz", "Welcome to QuickFlow");
        A(t, "home.welcomeBody", "{0} tuşlarına basın ve yazmaya başlayın: hesaplama, birim ve döviz çevirme, uygulama ve dosya açma, not alma, zamanlayıcı… Hepsi tek kutudan, tamamen bilgisayarınızda.", "Press {0} and start typing: calculations, unit and currency conversion, opening apps and files, notes, timers… All from one box, entirely on your computer.");
        A(t, "home.tryLauncher", "Başlatıcıyı dene", "Try the launcher");
        A(t, "home.changeHotkey", "Kısayolu değiştir", "Change shortcut");
        A(t, "home.hotkey", "Kısayol", "Shortcut");
        A(t, "home.hotkeyProblem", "{0} kısayolu şu anda kayıtlı değil (başka bir uygulama kullanıyor olabilir). Başka bir kısayol seçin.", "The {0} shortcut is not registered right now (another app may be using it). Pick another shortcut.");
        A(t, "home.tools", "Araçlar", "Tools");
        A(t, "home.examples", "Başlatıcıda deneyin", "Try in the launcher");
        A(t, "home.examplesHint", "Bu ifadeleri başlatıcıya yazın; sonuç anında görünür.", "Type these into the launcher; results appear instantly.");
        A(t, "home.ex.0", "Hesap makinesi", "Calculator");
        A(t, "home.ex.1", "Döviz çevirme (kayıtlı kur, tarihli)", "Currency conversion (dated rates)");
        A(t, "home.ex.2", "Birim çevirme", "Unit conversion");
        A(t, "home.ex.3", "QR kod oluştur", "Create a QR code");
        A(t, "home.ex.4", "15 dakikalık zamanlayıcı", "15-minute timer");
        A(t, "home.ex.5", "Yeni UUID", "New UUID");
        A(t, "home.ex.6", "Metnin hash değeri", "Hash of a text");
        A(t, "home.ex.7", "JSON doğrula ve biçimlendir", "Validate and format JSON");
        A(t, "home.ex.8", "Hızlı not al", "Quick note");
        A(t, "home.ex.9", "Uygulama aç", "Open an app");
        A(t, "home.ex.10", "Dosya bul", "Find a file");
        A(t, "home.ex.11", "Tarih hesabı", "Date math");
        A(t, "home.status", "Durum", "Status");
        A(t, "home.st.hotkeyOk", "{0} etkin", "{0} is active");
        A(t, "home.st.hotkeyOkSub", "Her yerden başlatıcıyı açar", "Opens the launcher from anywhere");
        A(t, "home.st.hotkeyBad", "Kısayol kayıtlı değil", "Shortcut not registered");
        A(t, "home.st.hotkeyBadSub", "Ayarlar'dan başka bir kısayol seçin", "Choose another shortcut in Settings");
        A(t, "home.st.clipOn", "Pano geçmişi açık", "Clipboard history on");
        A(t, "home.st.clipOnSub", "{0} öğe · hassas veriler kaydedilmez", "{0} items · sensitive data is not saved");
        A(t, "home.st.clipOff", "Pano geçmişi kapalı", "Clipboard history off");
        A(t, "home.st.clipOffSub", "Ayarlar'dan açabilirsiniz", "You can turn it on in Settings");
        A(t, "home.st.ratesOk", "Döviz kurları güncel", "Exchange rates up to date");
        A(t, "home.st.ratesStale", "Döviz kurları güncel değil", "Exchange rates are not current");
        A(t, "home.st.ratesNone", "Döviz kuru yok", "No exchange rates");
        A(t, "home.st.ratesSub", "{0} · {1} alındı", "{0} · fetched {1}");
        A(t, "home.st.files", "{0} dosya ve klasör dizinde", "{0} files and folders indexed");
        A(t, "home.st.filesOff", "Dosya araması kapalı", "File search off");
        A(t, "home.st.filesSub", "Dizin yalnızca bu bilgisayarda tutulur", "The index stays on this computer");
        A(t, "home.privacy", "Verileriniz yalnızca bu bilgisayarda saklanır. QuickFlow telemetri göndermez; internete yalnızca döviz kurlarını almak için bağlanır.", "Your data is stored only on this computer. QuickFlow sends no telemetry; it only goes online to fetch exchange rates.");

        // Clipboard page
        A(t, "clipPage.summary", "{0} öğe · yalnızca bu bilgisayarda", "{0} items · on this computer only");
        A(t, "clipPage.search", "Geçmişte ara…", "Search history…");
        A(t, "clipPage.all", "Tümü", "All");
        A(t, "clipPage.pinned", "Sabitlenen", "Pinned");
        A(t, "clipPage.pin", "Sabitle / çöz", "Pin / unpin");
        A(t, "clipPage.clear", "Geçmişi temizle", "Clear history");
        A(t, "clipPage.clearTitle", "Pano geçmişi temizlensin mi?", "Clear clipboard history?");
        A(t, "clipPage.clearBody", "Sabitlenmemiş tüm öğeler silinecek. Sabitlenen öğeler korunur.", "All unpinned items will be deleted. Pinned items are kept.");
        A(t, "clipPage.copyFailed", "Kopyalanamadı (pano başka bir uygulama tarafından kullanılıyor olabilir).", "Could not copy (another app may be using the clipboard).");
        A(t, "clipPage.enable", "Aç", "Turn on");
        A(t, "clipPage.settings", "Pano ayarları", "Clipboard settings");

        // Notes page
        A(t, "notesPage.new", "Yeni not", "New note");
        A(t, "notesPage.search", "Notlarda ara…", "Search notes…");
        A(t, "notesPage.allCategories", "Tüm kategoriler", "All categories");
        A(t, "notesPage.category", "Kategori", "Category");
        A(t, "notesPage.placeholder", "Yazmaya başlayın; not otomatik kaydedilir.", "Start typing; the note saves automatically.");
        A(t, "notesPage.empty", "Henüz not yok.\nYeni not oluşturun veya başlatıcıya “not …” yazın.", "No notes yet.\nCreate one, or type “note …” in the launcher.");
        A(t, "notesPage.untitled", "Adsız not", "Untitled note");
        A(t, "notesPage.editing", "Düzenleniyor…", "Editing…");
        A(t, "notesPage.saved", "Kaydedildi", "Saved");
        A(t, "notesPage.saveFailed", "Kaydedilemedi", "Could not save");
        A(t, "notesPage.deleteTitle", "Not silinsin mi?", "Delete note?");
        A(t, "notesPage.deleteBody", "“{0}” kalıcı olarak silinecek.", "“{0}” will be deleted permanently.");

        // Calculator page
        A(t, "calcPage.desc", "İfadeler, yüzdeler, tarih farkları ve finans hesapları.", "Expressions, percentages, date differences and finance.");
        A(t, "calcPage.placeholder", "Bir ifade yazın, ör. (12+8)*3 veya 250 + 18%", "Type an expression, e.g. (12+8)*3 or 250 + 18%");
        A(t, "calcPage.history", "Geçmiş", "History");
        A(t, "calcPage.historyHint", "Enter sonucu kopyalar ve buraya ekler (yalnızca bu oturumda).", "Enter copies the result and adds it here (this session only).");
        A(t, "calcPage.clearHistory", "Temizle", "Clear");
        A(t, "calcPage.loan", "Kredi taksiti", "Loan payment");
        A(t, "calcPage.principal", "Tutar", "Principal");
        A(t, "calcPage.ratePct", "Faiz %", "Rate %");
        A(t, "calcPage.annualPct", "Yıllık %", "Annual %");
        A(t, "calcPage.months", "Ay", "Months");
        A(t, "calcPage.years", "Yıl", "Years");
        A(t, "calcPage.amount", "Tutar", "Amount");
        A(t, "calcPage.monthlyRate", "Faiz aylık (kapalıysa yıllık)", "Rate is monthly (off = yearly)");
        A(t, "calcPage.loanResult", "Aylık taksit {0} · Toplam ödeme {1} · Toplam faiz {2}", "Monthly {0} · Total paid {1} · Total interest {2}");
        A(t, "calcPage.vat", "KDV", "VAT");
        A(t, "calcPage.vatIncluded", "Tutar KDV dahil", "Amount includes VAT");
        A(t, "calcPage.vatResult", "Net {0} · KDV {1} · Toplam {2}", "Net {0} · VAT {1} · Gross {2}");
        A(t, "calcPage.compound", "Bileşik getiri (aylık)", "Compound growth (monthly)");
        A(t, "calcPage.compoundResult", "Sonuç {0} · Getiri {1}", "Final {0} · Interest {1}");
        A(t, "calcPage.invalid", "Geçerli sayılar girin", "Enter valid numbers");

        // Converter page
        A(t, "convPage.units", "Birim", "Units");
        A(t, "convPage.currency", "Döviz", "Currency");
        A(t, "convPage.from", "Değer", "Value");
        A(t, "convPage.to", "Sonuç", "Result");
        A(t, "convPage.swap", "Yer değiştir", "Swap");
        A(t, "convPage.allUnits", "Tüm birimlerde", "In all units");
        A(t, "convPage.amount", "Tutar", "Amount");
        A(t, "convPage.result", "Karşılığı", "Converted");
        A(t, "convPage.refresh", "Kurları yenile", "Refresh rates");
        A(t, "convPage.refreshing", "Kurlar alınıyor…", "Fetching rates…");
        A(t, "convPage.ratesCurrent", "Kurlar güncel", "Rates are current");
        A(t, "convPage.notLive", "canlı değil, son bilinen kur", "not live, last known rate");
        A(t, "convPage.unsupported", "Bu para birimi için kur yok.", "No rate for this currency.");
        A(t, "convPage.disclaimer", "Kurlar Avrupa Merkez Bankası referans kurlarıdır (Frankfurter; yedek: open.er-api.com) ve günde bir kez yayımlanır. Bilgi amaçlıdır; alım-satım kuru değildir.", "Rates are European Central Bank reference rates (Frankfurter; fallback: open.er-api.com), published once a day. For information only; not trading rates.");

        // Text tools page
        A(t, "textPage.transform", "Dönüştür", "Transform");
        A(t, "textPage.compare", "Karşılaştır", "Compare");
        A(t, "textPage.input", "Girdi", "Input");
        A(t, "textPage.inputHint", "Metni buraya yapıştırın…", "Paste text here…");
        A(t, "textPage.output", "Çıktı", "Output");
        A(t, "textPage.paste", "Yapıştır", "Paste");
        A(t, "textPage.useAsInput", "Girdiye al", "Use as input");
        A(t, "textPage.grpCase", "BÜYÜK/KÜÇÜK HARF", "CASE");
        A(t, "textPage.grpLines", "SATIRLAR VE BOŞLUKLAR", "LINES & SPACES");
        A(t, "textPage.grpEncode", "KODLAMA", "ENCODING");
        A(t, "textPage.grpHash", "HASH", "HASH");
        A(t, "textPage.grpOther", "DİĞER", "OTHER");
        A(t, "textPage.sentence", "Cümle düzeni", "Sentence case");
        A(t, "textPage.toggle", "Tersine çevir (harf)", "Toggle case");
        A(t, "textPage.cleanSpaces", "Boşlukları düzelt", "Clean spaces");
        A(t, "textPage.removeSpaces", "Tüm boşlukları sil", "Remove all spaces");
        A(t, "textPage.sortAz", "Sırala A→Z", "Sort A→Z");
        A(t, "textPage.sortZa", "Sırala Z→A", "Sort Z→A");
        A(t, "textPage.dedupe", "Tekrarları kaldır", "Remove duplicates");
        A(t, "textPage.removeEmpty", "Boş satırları sil", "Remove empty lines");
        A(t, "textPage.reverseLines", "Satırları ters çevir", "Reverse lines");
        A(t, "textPage.numberLines", "Satır numarala", "Number lines");
        A(t, "textPage.shuffle", "Karıştır", "Shuffle");
        A(t, "textPage.jsonFormat", "JSON biçimlendir", "Format JSON");
        A(t, "textPage.jsonMinify", "JSON sıkıştır", "Minify JSON");
        A(t, "textPage.jsonAt", " (satır {0}, konum {1})", " (line {0}, position {1})");
        A(t, "textPage.invalidUrl", "Geçersiz URL kodlaması", "Invalid URL encoding");
        A(t, "textPage.applied", "{0} uygulandı · {1} karakter", "{0} applied · {1} characters");
        A(t, "textPage.tooLarge", "Metin bu işlem için çok büyük.", "The text is too large for this operation.");
        A(t, "textPage.stats", "{0} karakter · {1} boşluksuz · {2} kelime · {3} satır · {4} bayt · ~{5} dk okuma", "{0} characters · {1} without spaces · {2} words · {3} lines · {4} bytes · ~{5} min read");
        A(t, "textPage.original", "Orijinal", "Original");
        A(t, "textPage.changed", "Değiştirilmiş", "Changed");
        A(t, "textPage.ignoreCase", "Büyük/küçük harf yok say", "Ignore case");
        A(t, "textPage.ignoreWhitespace", "Boşlukları yok say", "Ignore whitespace");
        A(t, "textPage.identical", "Metinler aynı.", "The texts are identical.");
        A(t, "textPage.diffSummary", "+{0} eklenen · −{1} silinen · {2} aynı satır", "+{0} added · −{1} removed · {2} unchanged lines");

        // QR page
        A(t, "qrPage.text", "Metin", "Text");
        A(t, "qrPage.email", "E-posta", "Email");
        A(t, "qrPage.phone", "Telefon", "Phone");
        A(t, "qrPage.content", "İçerik", "Content");
        A(t, "qrPage.ssid", "Ağ adı (SSID)", "Network name (SSID)");
        A(t, "qrPage.password", "Parola", "Password");
        A(t, "qrPage.openNetwork", "Parolasız", "No password");
        A(t, "qrPage.hidden", "Gizli ağ", "Hidden network");
        A(t, "qrPage.wifiNote", "Parola yalnızca QR görüntüsüne yazılır; QuickFlow onu hiçbir yere kaydetmez.", "The password is only encoded into the QR image; QuickFlow never stores it.");
        A(t, "qrPage.address", "Adres", "Address");
        A(t, "qrPage.subject", "Konu", "Subject");
        A(t, "qrPage.body", "Mesaj", "Message");
        A(t, "qrPage.asSms", "SMS olarak", "As SMS");
        A(t, "qrPage.smsBody", "SMS metni (isteğe bağlı)", "SMS text (optional)");
        A(t, "qrPage.options", "Seçenekler", "Options");
        A(t, "qrPage.ecc", "Hata düzeltme", "Error correction");
        A(t, "qrPage.eccL", "Düşük (L, %7)", "Low (L, 7%)");
        A(t, "qrPage.eccM", "Orta (M, %15)", "Medium (M, 15%)");
        A(t, "qrPage.eccQ", "Yüksek (Q, %25)", "Quartile (Q, 25%)");
        A(t, "qrPage.eccH", "En yüksek (H, %30)", "High (H, 30%)");
        A(t, "qrPage.size", "Boyut: yaklaşık {0} px", "Size: about {0} px");
        A(t, "qrPage.savePng", "PNG kaydet", "Save PNG");
        A(t, "qrPage.saved", "{0} kaydedildi", "Saved {0}");
        A(t, "qrPage.emptyHint", "İçerik girin; QR kod anında oluşur.", "Enter content; the QR code appears instantly.");
        A(t, "qrPage.info", "{0}×{0} modül · {1} px · {2}/{3} bayt", "{0}×{0} modules · {1} px · {2}/{3} bytes");
        A(t, "qrPage.tooLong", "İçerik çok uzun: {0} bayt (bu seviyede en fazla {1}). Daha düşük hata düzeltme seçin veya metni kısaltın.", "Content too long: {0} bytes (max {1} at this level). Pick lower error correction or shorten it.");
        A(t, "qrPage.invalidUrl", "Geçerli bir adres girin.", "Enter a valid address.");
        A(t, "qrPage.invalidEmail", "Geçerli bir e-posta adresi girin.", "Enter a valid email address.");
        A(t, "qrPage.invalidPhone", "Geçerli bir telefon numarası girin.", "Enter a valid phone number.");

        // Timer page
        A(t, "timerPage.newTimer", "Yeni zamanlayıcı", "New timer");
        A(t, "timerPage.durationHint", "Süre: 10m, 1s30dk, 25:00", "Duration: 10m, 1h30m, 25:00");
        A(t, "timerPage.labelHint", "Etiket (isteğe bağlı)", "Label (optional)");
        A(t, "timerPage.active", "Zamanlayıcılar", "Timers");
        A(t, "timerPage.none", "Çalışan zamanlayıcı yok.", "No timers running.");
        A(t, "timerPage.clearFinished", "Bitenleri temizle", "Clear finished");
        A(t, "timerPage.pauseResume", "Duraklat / devam", "Pause / resume");
        A(t, "timerPage.paused", "Duraklatıldı", "Paused");
        A(t, "timerPage.done", "Tamamlandı", "Done");
        A(t, "timerPage.tooMany", "En fazla {0} zamanlayıcı çalışabilir.", "At most {0} timers can run.");
        A(t, "timerPage.stopwatch", "Kronometre", "Stopwatch");
        A(t, "timerPage.startSw", "Başlat", "Start");
        A(t, "timerPage.stop", "Durdur", "Stop");
        A(t, "timerPage.lap", "Tur", "Lap");
        A(t, "timerPage.laps", "Turlar", "Laps");
        A(t, "timerPage.reset", "Sıfırla", "Reset");
        A(t, "timerPage.keepsRunning", "Zamanlayıcılar pencere kapalıyken de çalışır; süre dolunca bildirim ve ses gelir.", "Timers keep running when this window is closed; you get a notification and a sound when they finish.");

        // Files page
        A(t, "filesPage.info", "Bilgi ve hash", "Info & hash");
        A(t, "filesPage.rename", "Toplu yeniden adlandır", "Batch rename");
        A(t, "filesPage.drop", "Bir dosya veya klasörü buraya sürükleyin.", "Drag a file or folder here.");
        A(t, "filesPage.chooseFile", "Dosya seç", "Choose file");
        A(t, "filesPage.chooseFolder", "Klasör seç", "Choose folder");
        A(t, "filesPage.open", "Aç", "Open");
        A(t, "filesPage.folder", "Klasör", "Folder");
        A(t, "filesPage.location", "Konum", "Location");
        A(t, "filesPage.size", "Boyut", "Size");
        A(t, "filesPage.bytes", "bayt", "bytes");
        A(t, "filesPage.items", "Öğe sayısı", "Items");
        A(t, "filesPage.kind", "Tür", "Kind");
        A(t, "filesPage.created", "Oluşturulma", "Created");
        A(t, "filesPage.modified", "Değiştirilme", "Modified");
        A(t, "filesPage.accessed", "Son erişim", "Accessed");
        A(t, "filesPage.attributes", "Öznitelikler", "Attributes");
        A(t, "filesPage.attrReadOnly", "Salt okunur", "Read-only");
        A(t, "filesPage.attrHidden", "Gizli", "Hidden");
        A(t, "filesPage.attrSystem", "Sistem", "System");
        A(t, "filesPage.attrArchive", "Arşiv", "Archive");
        A(t, "filesPage.attrCompressed", "Sıkıştırılmış", "Compressed");
        A(t, "filesPage.attrEncrypted", "Şifreli", "Encrypted");
        A(t, "filesPage.attrLink", "Bağlantı", "Link");
        A(t, "filesPage.hashes", "Hash değerleri", "Hashes");
        A(t, "filesPage.computeHash", "Hesapla", "Compute");
        A(t, "filesPage.verify", "Beklenen hash ile doğrula", "Verify against an expected hash");
        A(t, "filesPage.verifyHint", "Hash değerini yapıştırın", "Paste the expected hash");
        A(t, "filesPage.verifyFirst", "Önce hash değerlerini hesaplayın.", "Compute the hashes first.");
        A(t, "filesPage.verifyOk", "✓ Eşleşti ({0})", "✓ Match ({0})");
        A(t, "filesPage.verifyFail", "✗ Eşleşmedi", "✗ No match");
        A(t, "filesPage.rules", "Kurallar", "Rules");
        A(t, "filesPage.find", "Bul", "Find");
        A(t, "filesPage.replaceWith", "Şununla değiştir", "Replace with");
        A(t, "filesPage.matchCase", "Harf duyarlı", "Match case");
        A(t, "filesPage.prefix", "Önek", "Prefix");
        A(t, "filesPage.suffix", "Sonek", "Suffix");
        A(t, "filesPage.useTemplate", "Şablon kullan", "Use template");
        A(t, "filesPage.templateHelp", "{name} ad · {n} sıra no · {date} değişiklik tarihi · {ext} uzantı", "{name} name · {n} number · {date} modified date · {ext} extension");
        A(t, "filesPage.numberStart", "Başlangıç no", "Start number");
        A(t, "filesPage.numberPad", "Basamak", "Digits");
        A(t, "filesPage.case", "Harf düzeni", "Case");
        A(t, "filesPage.caseKeep", "Değiştirme", "Keep");
        A(t, "filesPage.newExt", "Yeni uzantı", "New extension");
        A(t, "filesPage.newExtHint", "Boş bırakılırsa korunur", "Kept when empty");
        A(t, "filesPage.addFiles", "Dosya ekle", "Add files");
        A(t, "filesPage.clearList", "Listeyi temizle", "Clear list");
        A(t, "filesPage.apply", "Yeniden adlandır", "Rename");
        A(t, "filesPage.undo", "Geri al", "Undo");
        A(t, "filesPage.renameEmpty", "Dosyaları buraya sürükleyin veya “Dosya ekle” ile seçin.\nÖnce önizleme gösterilir; hiçbir dosyanın üzerine yazılmaz.", "Drag files here or use “Add files”.\nYou see a preview first; no file is ever overwritten.");
        A(t, "filesPage.unchanged", "değişmiyor", "unchanged");
        A(t, "filesPage.planSummary", "{0} dosya · {1} yeniden adlandırılacak · {2} sorunlu", "{0} files · {1} to rename · {2} with problems");
        A(t, "filesPage.confirmTitle", "Dosyalar yeniden adlandırılsın mı?", "Rename files?");
        A(t, "filesPage.confirmBody", "{0} dosya yeniden adlandırılacak. Var olan hiçbir dosyanın üzerine yazılmaz; işlemi “Geri al” ile geri döndürebilirsiniz.", "{0} files will be renamed. No existing file is overwritten; you can revert with “Undo”.");
        A(t, "filesPage.applied", "{0} dosya yeniden adlandırıldı · {1} başarısız", "{0} files renamed · {1} failed");
        A(t, "filesPage.undone", "{0} dosya eski adına döndü · {1} başarısız", "{0} files restored · {1} failed");

        // Settings
        A(t, "set.general", "Genel", "General");
        A(t, "set.language", "Dil", "Language");
        A(t, "set.languageDesc", "Arayüz ve sonuçların dili", "Language of the interface and results");
        A(t, "set.theme", "Tema", "Theme");
        A(t, "set.themeSystem", "Sistemle aynı", "Match system");
        A(t, "set.themeDark", "Koyu", "Dark");
        A(t, "set.themeLight", "Açık", "Light");
        A(t, "set.animations", "Animasyonlar", "Animations");
        A(t, "set.animationsDesc", "Azaltılmış veya kapalı seçenekler hareket hassasiyeti için", "Reduced or off for motion sensitivity");
        A(t, "set.animFull", "Tam", "Full");
        A(t, "set.animReduced", "Azaltılmış", "Reduced");
        A(t, "set.animOff", "Kapalı", "Off");
        A(t, "set.startup", "Windows ile başlat", "Start with Windows");
        A(t, "set.startupDesc", "Oturum açıldığında arka planda hazır bekler", "Waits quietly in the background after sign-in");
        A(t, "set.tray", "Sistem tepsisi simgesi", "System tray icon");
        A(t, "set.trayDesc", "Kapalıyken QuickFlow kısayolla veya Başlat menüsünden açılır", "When off, open QuickFlow with the shortcut or from the Start menu");
        A(t, "set.hideOnBlur", "Odak kaybolunca başlatıcıyı gizle", "Hide launcher when it loses focus");
        A(t, "set.hideOnBlurDesc", "Başka bir pencereye tıklayınca kapanır", "Closes when you click another window");
        A(t, "set.rememberQuery", "Son aramayı hatırla", "Remember last search");
        A(t, "set.rememberQueryDesc", "Başlatıcı son yazdığınızla açılır", "The launcher opens with what you typed last");
        A(t, "set.notifications", "Bildirimler", "Notifications");
        A(t, "set.notificationsDesc", "Zamanlayıcı bildirimleri her zaman gösterilir", "Timer alerts are always shown");
        A(t, "set.timerSound", "Zamanlayıcı sesi", "Timer sound");

        A(t, "set.hotkey", "Kısayol", "Shortcut");
        A(t, "set.hotkeyRecord", "Başlatıcı kısayolu", "Launcher shortcut");
        A(t, "set.hotkeyRecordDesc", "Kutuya tıklayıp yeni tuş birleşimine basın; Esc iptal eder", "Click the box and press the new key combination; Esc cancels");
        A(t, "set.hotkeyPress", "Tuşlara basın…", "Press keys…");
        A(t, "set.hotkeyOk", "✓ {0} kayıtlı ve çalışıyor.", "✓ {0} is registered and working.");
        A(t, "set.hotkeyInUse", "{0} başka bir uygulama tarafından kullanılıyor.", "{0} is used by another app.");
        A(t, "set.hotkeyKept", "Önceki kısayol ({0}) etkin kalıyor.", "The previous shortcut ({0}) stays active.");
        A(t, "set.hotkeyFailed", "{0} kaydedilemedi. Başka bir birleşim deneyin.", "{0} could not be registered. Try another combination.");
        A(t, "set.hotkeyNeedsModifier", "Ctrl, Alt, Shift veya Win ile birlikte bir tuş seçin (F tuşları tek başına olabilir).", "Pick a key with Ctrl, Alt, Shift or Win (function keys can be used alone).");
        A(t, "set.hotkeyAlternatives", "Boştaki alternatifler", "Free alternatives");
        A(t, "set.hotkeyNoAlternatives", "Önerilen alternatiflerin hepsi kullanımda; kendi birleşiminizi kaydedin.", "All suggested alternatives are in use; record your own combination.");
        A(t, "set.reset", "Varsayılan", "Default");

        A(t, "set.search", "Arama", "Search");
        A(t, "set.searchApps", "Uygulamaları ara", "Search apps");
        A(t, "set.searchWindows", "Açık pencereleri ara", "Search open windows");
        A(t, "set.searchFiles", "Dosya ve klasörleri ara", "Search files and folders");
        A(t, "set.searchFilesDesc", "Aşağıdaki klasörler arka planda dizine eklenir (yalnızca adlar)", "The folders below are indexed in the background (names only)");
        A(t, "set.webFallback", "Web araması önerisi", "Offer web search");
        A(t, "set.webEngine", "Arama motoru", "Search engine");
        A(t, "set.maxResults", "En fazla sonuç", "Maximum results");
        A(t, "set.learn", "Kullanımdan öğren", "Learn from usage");
        A(t, "set.learnDesc", "Sık seçtikleriniz üstte çıkar (yalnızca bu bilgisayarda)", "What you pick often ranks higher (on this computer only)");
        A(t, "set.degrees", "Trigonometride derece", "Degrees for trigonometry");
        A(t, "set.degreesDesc", "Kapalıyken radyan kullanılır", "Radians when off");
        A(t, "set.roots", "Aranacak klasörler", "Folders to search");
        A(t, "set.rootsDesc", "Boşsa Masaüstü, Belgeler, İndirilenler, Resimler, Müzik, Videolar ve OneDrive kullanılır.", "When empty: Desktop, Documents, Downloads, Pictures, Music, Videos and OneDrive.");
        A(t, "set.addFolder", "Klasör ekle", "Add folder");
        A(t, "set.remove", "Kaldır", "Remove");
        A(t, "set.resetDefaults", "Varsayılana dön", "Reset to default");
        A(t, "set.depth", "Klasör derinliği", "Folder depth");
        A(t, "set.hidden", "Gizli dosyaları dahil et", "Include hidden files");
        A(t, "set.index", "Dizin", "Index");
        A(t, "set.indexStatus", "{0} öğe · {1}", "{0} items · {1}");
        A(t, "set.indexNever", "Henüz oluşturulmadı", "Not built yet");
        A(t, "set.rebuild", "Yeniden tara", "Rescan");

        A(t, "set.favorites", "Favoriler", "Favorites");
        A(t, "set.favoritesDesc", "Başlatıcı boşken gösterilen araçlar (Alt+1…9 ile açılır).", "Tools shown when the launcher is empty (open them with Alt+1…9).");

        A(t, "set.commands", "Komutlar ve takma adlar", "Commands & aliases");
        A(t, "set.customDesc", "Kendi anahtar kelimenizle dosya, klasör, program veya web adresi açın. Web adresinde {query} yazdıklarınızla değiştirilir (ör. gh → https://github.com/search?q={query}).", "Open a file, folder, program or web address with your own keyword. In a web address {query} is replaced with what you type (e.g. gh → https://github.com/search?q={query}).");
        A(t, "set.keyword", "Anahtar", "Keyword");
        A(t, "set.cmdTitle", "Başlık", "Title");
        A(t, "set.cmdTarget", "Hedef: yol veya https://…", "Target: path or https://…");
        A(t, "set.add", "Ekle", "Add");
        A(t, "set.removeSelected", "Seçileni kaldır", "Remove selected");
        A(t, "set.keywordInvalid", "Anahtar tek kelime olmalı.", "The keyword must be a single word.");
        A(t, "set.keywordExists", "Bu anahtar zaten var.", "This keyword already exists.");
        A(t, "set.targetInvalid", "Hedef var olan bir dosya/klasör yolu ya da http(s) adresi olmalı.", "The target must be an existing file/folder path or an http(s) address.");
        A(t, "set.aliases", "Takma adlar", "Aliases");
        A(t, "set.aliasesDesc", "Bir komut için kısa kelime: ör. “k” → “kur” ise “k 100 usd” çalışır.", "A short word for a command: e.g. “c” → “calc” makes “c 2+2” work.");
        A(t, "set.alias", "Takma ad", "Alias");
        A(t, "set.expansion", "Karşılığı (ör. timer)", "Expands to (e.g. timer)");
        A(t, "set.aliasInvalid", "Takma ad tek kelime olmalı ve karşılığı boş olmamalı.", "The alias must be one word and the expansion must not be empty.");

        A(t, "set.clipboard", "Pano", "Clipboard");
        A(t, "set.clipEnabled", "Pano geçmişi", "Clipboard history");
        A(t, "set.clipEnabledDesc", "Kopyaladığınız metin, bağlantı ve görüntüler yalnızca bu bilgisayarda saklanır", "Copied text, links and images are stored on this computer only");
        A(t, "set.clipSensitive", "Hassas verileri kaydetme", "Don't save sensitive data");
        A(t, "set.clipSensitiveDesc", "Parola benzeri metinler, kart no, IBAN, TC kimlik no, anahtar ve tokenlar atlanır", "Password-like text, card numbers, IBANs, ID numbers, keys and tokens are skipped");
        A(t, "set.clipImages", "Görüntüleri kaydet", "Save images");
        A(t, "set.clipRetention", "Saklama süresi", "Keep items for");
        A(t, "set.clipRetentionDesc", "Sabitlenen öğeler silinmez", "Pinned items are never removed");
        A(t, "set.days", "{0} gün", "{0} days");
        A(t, "set.forever", "Süresiz", "Forever");
        A(t, "set.clipMax", "En fazla öğe", "Maximum items");
        A(t, "set.clipClearOnExit", "Çıkışta temizle", "Clear on exit");
        A(t, "set.clipClearOnExitDesc", "Sabitlenmemiş öğeler QuickFlow kapanırken silinir", "Unpinned items are deleted when QuickFlow quits");
        A(t, "set.clipExcluded", "Hariç tutulan uygulamalar", "Excluded apps");
        A(t, "set.clipExcludedDesc", "Bu uygulamalardan kopyalananlar kaydedilmez. Her satıra bir program adı (ör. KeePass.exe).", "Nothing copied from these apps is saved. One program name per line (e.g. KeePass.exe).");
        A(t, "set.clipClearAll", "Tüm geçmişi sil", "Delete all history");
        A(t, "set.clipClearAllDesc", "Sabitlenenler dahil", "Including pinned items");
        A(t, "set.clipClearAllBody", "Sabitlenenler dahil tüm pano geçmişi kalıcı olarak silinecek.", "All clipboard history, including pinned items, will be deleted permanently.");

        A(t, "set.currency", "Döviz", "Currency");
        A(t, "set.currencyOnline", "Kurları internetten al", "Download exchange rates");
        A(t, "set.currencyOnlineDesc", "Yalnızca kur listesi indirilir; hiçbir veri gönderilmez. Kapalıyken son kaydedilen kurlar tarihleriyle gösterilir.", "Only the rate list is downloaded; nothing is sent. When off, the last saved rates are shown with their date.");
        A(t, "set.defaultCurrency", "Varsayılan para birimi", "Default currency");
        A(t, "set.rates", "Kur durumu", "Rate status");
        A(t, "set.ratesDesc", "12 saatte bir yenilenir", "Refreshed every 12 hours");
        A(t, "set.ratesError", "son deneme başarısız", "last attempt failed");

        A(t, "set.data", "Veri ve gizlilik", "Data & privacy");
        A(t, "set.dataFolder", "Veri klasörü", "Data folder");
        A(t, "set.portable", "taşınabilir mod", "portable mode");
        A(t, "set.openFolder", "Aç", "Open");
        A(t, "set.changeFolder", "Klasörü değiştir", "Change folder");
        A(t, "set.changeFolderCopy", "Verileriniz şu klasöre kopyalanacak ve QuickFlow yeniden başlayacak:\n{0}\n\nEski klasördeki dosyalar silinmez.", "Your data will be copied to this folder and QuickFlow will restart:\n{0}\n\nFiles in the old folder are not deleted.");
        A(t, "set.changeFolderExisting", "Bu klasörde zaten QuickFlow verisi var:\n{0}\n\nÜzerine yazılmayacak; QuickFlow yeniden başlayıp bu verileri kullanacak.", "This folder already contains QuickFlow data:\n{0}\n\nIt will not be overwritten; QuickFlow will restart and use that data.");
        A(t, "set.changeAndRestart", "Değiştir ve yeniden başlat", "Change and restart");
        A(t, "set.backup", "Yedekleme", "Backup");
        A(t, "set.backupDesc", "Notlar, pano geçmişi, ayarlar ve kurlar tek dosyada", "Notes, clipboard history, settings and rates in one file");
        A(t, "set.backupCreate", "Yedek al", "Create backup");
        A(t, "set.backupRestore", "Geri yükle", "Restore");
        A(t, "set.backupFilter", "QuickFlow yedeği", "QuickFlow backup");
        A(t, "set.backupDone", "Yedek kaydedildi:\n{0}", "Backup saved:\n{0}");
        A(t, "set.backupFailed", "Yedek alınamadı. Ayrıntılar günlük dosyasında.", "The backup failed. Details are in the log file.");
        A(t, "set.restoreInvalid", "Bu dosya geçerli bir QuickFlow yedeği değil veya bozuk. Hiçbir şey değiştirilmedi.", "This file is not a valid QuickFlow backup or it is damaged. Nothing was changed.");
        A(t, "set.restoreConfirm", "{0} tarihli yedek (sürüm {1}) geri yüklenecek. Mevcut verileriniz bu yedekle değişecek; eski dosyalar “.before-restore” olarak saklanır. QuickFlow yeniden başlayacak.", "The backup from {0} (version {1}) will be restored. Your current data will be replaced; the old files are kept as “.before-restore”. QuickFlow will restart.");
        A(t, "set.restoreAndRestart", "Geri yükle ve yeniden başlat", "Restore and restart");
        A(t, "set.clearUsage", "Kullanım geçmişini sil", "Clear usage history");
        A(t, "set.clearUsageDesc", "Sıralama ve “son kullanılanlar” sıfırlanır", "Resets ranking and “recent” items");
        A(t, "set.clearUsageConfirm", "Kullanım geçmişi silinsin mi?", "Clear usage history?");
        A(t, "set.clear", "Sil", "Clear");
        A(t, "set.privacyText", "QuickFlow tüm verilerini yalnızca bu bilgisayardaki veri klasöründe tutar. Telemetri, analiz veya bulut senkronizasyonu yoktur. İnternete yalnızca döviz kurlarını indirmek için (ayardan kapatılabilir) ve sizin açtığınız web adresleri için çıkılır. Günlük dosyalarına kopyaladığınız veya yazdığınız içerik yazılmaz.", "QuickFlow keeps all its data only in the data folder on this computer. There is no telemetry, analytics or cloud sync. It goes online only to download exchange rates (can be turned off) and for web addresses you open. Content you copy or type is never written to log files.");

        A(t, "set.about", "Hakkında", "About");
        A(t, "set.aboutTagline", "Tek kutu, sınırsız akış.", "One box, endless flow.");
        A(t, "set.aboutText", "MIT lisansıyla dağıtılır. Kullanılan açık kaynak bileşenler: .NET, QRCoder, Microsoft.Data.Sqlite (SQLite), CommunityToolkit.Mvvm.", "Released under the MIT license. Open-source components: .NET, QRCoder, Microsoft.Data.Sqlite (SQLite), CommunityToolkit.Mvvm.");
        A(t, "set.openLogs", "Günlükleri aç", "Open logs");
        A(t, "set.license", "Lisans", "License");
        A(t, "set.userGuide", "Kullanım kılavuzu", "User guide");
    }
}
