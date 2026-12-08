using System.Globalization;

namespace QuickFlow.Core.Files;

public sealed record FileDetails(
    string FullPath,
    string Name,
    string Extension,
    bool IsDirectory,
    long? SizeBytes,
    DateTime Created,
    DateTime Modified,
    DateTime Accessed,
    FileAttributes Attributes,
    int? ItemCount);

public static class FileDetailsReader
{
    public static FileDetails Read(string path)
    {
        var full = Path.GetFullPath(path);
        if (Directory.Exists(full))
        {
            var di = new DirectoryInfo(full);
            int? count = null;
            try { count = di.EnumerateFileSystemInfos().Take(100_001).Count(); } catch (UnauthorizedAccessException) { }
            return new FileDetails(full, di.Name, "", true, null, di.CreationTime, di.LastWriteTime, di.LastAccessTime, di.Attributes, count);
        }
        var fi = new FileInfo(full);
        if (!fi.Exists) throw new FileNotFoundException("File not found.", full);
        return new FileDetails(full, fi.Name, fi.Extension, false, fi.Length, fi.CreationTime, fi.LastWriteTime, fi.LastAccessTime, fi.Attributes, null);
    }

    /// <summary>"1,5 MB (1.572.864 bayt)" style. Uses 1024 steps like Windows Explorer.</summary>
    public static string FormatSize(long bytes, CultureInfo culture, string bytesWord)
    {
        string[] units = ["B", "KB", "MB", "GB", "TB", "PB"];
        double v = bytes;
        var u = 0;
        while (v >= 1024 && u < units.Length - 1) { v /= 1024; u++; }
        var head = u == 0 ? $"{bytes.ToString("N0", culture)} {bytesWord}" : $"{v.ToString(v >= 100 ? "0" : v >= 10 ? "0.#" : "0.##", culture)} {units[u]}";
        return u == 0 ? head : $"{head} ({bytes.ToString("N0", culture)} {bytesWord})";
    }

    public static string ShortSize(long bytes, CultureInfo culture)
    {
        string[] units = ["B", "KB", "MB", "GB", "TB", "PB"];
        double v = bytes;
        var u = 0;
        while (v >= 1024 && u < units.Length - 1) { v /= 1024; u++; }
        return $"{v.ToString(u == 0 || v >= 100 ? "0" : "0.#", culture)} {units[u]}";
    }
}

/// <summary>Human readable descriptions for common extensions (the app also asks Windows for registered types).</summary>
public static class ExtensionInfo
{
    private static readonly Dictionary<string, (string Tr, string En)> Map = new(StringComparer.OrdinalIgnoreCase)
    {
        [".pdf"] = ("PDF belgesi", "PDF document"),
        [".doc"] = ("Word belgesi (eski)", "Word document (legacy)"),
        [".docx"] = ("Word belgesi", "Word document"),
        [".xls"] = ("Excel çalışma kitabı (eski)", "Excel workbook (legacy)"),
        [".xlsx"] = ("Excel çalışma kitabı", "Excel workbook"),
        [".csv"] = ("Virgülle ayrılmış değerler", "Comma-separated values"),
        [".ppt"] = ("PowerPoint sunusu (eski)", "PowerPoint presentation (legacy)"),
        [".pptx"] = ("PowerPoint sunusu", "PowerPoint presentation"),
        [".odt"] = ("OpenDocument metni", "OpenDocument text"),
        [".txt"] = ("Düz metin", "Plain text"),
        [".md"] = ("Markdown metni", "Markdown text"),
        [".rtf"] = ("Zengin metin", "Rich text"),
        [".json"] = ("JSON verisi", "JSON data"),
        [".xml"] = ("XML verisi", "XML data"),
        [".yaml"] = ("YAML verisi", "YAML data"),
        [".yml"] = ("YAML verisi", "YAML data"),
        [".html"] = ("Web sayfası", "Web page"),
        [".htm"] = ("Web sayfası", "Web page"),
        [".css"] = ("CSS stil sayfası", "CSS stylesheet"),
        [".js"] = ("JavaScript kodu", "JavaScript source"),
        [".ts"] = ("TypeScript kodu", "TypeScript source"),
        [".cs"] = ("C# kodu", "C# source"),
        [".py"] = ("Python kodu", "Python source"),
        [".java"] = ("Java kodu", "Java source"),
        [".cpp"] = ("C++ kodu", "C++ source"),
        [".c"] = ("C kodu", "C source"),
        [".h"] = ("C/C++ başlık dosyası", "C/C++ header"),
        [".go"] = ("Go kodu", "Go source"),
        [".rs"] = ("Rust kodu", "Rust source"),
        [".sql"] = ("SQL betiği", "SQL script"),
        [".ps1"] = ("PowerShell betiği", "PowerShell script"),
        [".bat"] = ("Toplu iş dosyası", "Batch file"),
        [".cmd"] = ("Komut betiği", "Command script"),
        [".sh"] = ("Kabuk betiği", "Shell script"),
        [".exe"] = ("Uygulama", "Application"),
        [".msi"] = ("Windows Installer paketi", "Windows Installer package"),
        [".dll"] = ("Uygulama kitaplığı", "Application library"),
        [".lnk"] = ("Kısayol", "Shortcut"),
        [".url"] = ("İnternet kısayolu", "Internet shortcut"),
        [".zip"] = ("ZIP arşivi", "ZIP archive"),
        [".rar"] = ("RAR arşivi", "RAR archive"),
        [".7z"] = ("7-Zip arşivi", "7-Zip archive"),
        [".tar"] = ("TAR arşivi", "TAR archive"),
        [".gz"] = ("GZip arşivi", "GZip archive"),
        [".iso"] = ("Disk görüntüsü", "Disc image"),
        [".jpg"] = ("JPEG görüntüsü", "JPEG image"),
        [".jpeg"] = ("JPEG görüntüsü", "JPEG image"),
        [".png"] = ("PNG görüntüsü", "PNG image"),
        [".gif"] = ("GIF görüntüsü", "GIF image"),
        [".bmp"] = ("Bit eşlem görüntüsü", "Bitmap image"),
        [".webp"] = ("WebP görüntüsü", "WebP image"),
        [".heic"] = ("HEIC görüntüsü", "HEIC image"),
        [".svg"] = ("SVG vektör görüntüsü", "SVG vector image"),
        [".ico"] = ("Simge", "Icon"),
        [".tif"] = ("TIFF görüntüsü", "TIFF image"),
        [".tiff"] = ("TIFF görüntüsü", "TIFF image"),
        [".psd"] = ("Photoshop belgesi", "Photoshop document"),
        [".mp3"] = ("MP3 ses dosyası", "MP3 audio"),
        [".wav"] = ("WAV ses dosyası", "WAV audio"),
        [".flac"] = ("FLAC ses dosyası", "FLAC audio"),
        [".m4a"] = ("M4A ses dosyası", "M4A audio"),
        [".ogg"] = ("Ogg ses dosyası", "Ogg audio"),
        [".mp4"] = ("MP4 video", "MP4 video"),
        [".mkv"] = ("Matroska video", "Matroska video"),
        [".avi"] = ("AVI video", "AVI video"),
        [".mov"] = ("QuickTime video", "QuickTime video"),
        [".webm"] = ("WebM video", "WebM video"),
        [".ttf"] = ("TrueType yazı tipi", "TrueType font"),
        [".otf"] = ("OpenType yazı tipi", "OpenType font"),
        [".db"] = ("Veritabanı dosyası", "Database file"),
        [".log"] = ("Günlük dosyası", "Log file"),
        [".ini"] = ("Yapılandırma dosyası", "Configuration file"),
        [".epub"] = ("E-kitap", "E-book"),
        [".apk"] = ("Android paketi", "Android package"),
    };

    public static string? Describe(string extension, bool turkish) =>
        Map.TryGetValue(extension, out var d) ? (turkish ? d.Tr : d.En) : null;

    public static bool IsImage(string ext) => ext.ToLowerInvariant() is ".png" or ".jpg" or ".jpeg" or ".gif" or ".bmp" or ".webp" or ".ico" or ".tif" or ".tiff";
}
