using QRCoder;

namespace QuickFlow.Core.Qr;

/// <summary>Encodes text as a QR code and renders it to PNG (pure managed code, no GDI).</summary>
public static class QrRenderer
{
    /// <summary>Byte mode capacity at level L; anything longer cannot be encoded.</summary>
    public const int MaxBytes = 2953;

    public static int Capacity(QrErrorLevel level) => level switch
    {
        QrErrorLevel.L => 2953,
        QrErrorLevel.M => 2331,
        QrErrorLevel.Q => 1663,
        _ => 1273,
    };

    public static bool Fits(string text, QrErrorLevel level) => System.Text.Encoding.UTF8.GetByteCount(text) <= Capacity(level);

    /// <summary>Renders a PNG. <paramref name="pixelsPerModule"/> controls the size; the quiet zone is included.</summary>
    public static byte[] RenderPng(string text, QrErrorLevel level = QrErrorLevel.M, int pixelsPerModule = 10,
        byte[]? darkRgba = null, byte[]? lightRgba = null)
    {
        ArgumentException.ThrowIfNullOrEmpty(text);
        if (!Fits(text, level)) throw new ArgumentException("Text is too long for a QR code at this error correction level.");
        pixelsPerModule = Math.Clamp(pixelsPerModule, 1, 64);
        using var gen = new QRCodeGenerator();
        using var data = gen.CreateQrCode(text, ToEcc(level), forceUtf8: true);
        var png = new PngByteQRCode(data);
        return png.GetGraphic(pixelsPerModule, darkRgba ?? [0, 0, 0, 255], lightRgba ?? [255, 255, 255, 255], drawQuietZones: true);
    }

    /// <summary>Number of modules per side including quiet zone (for size display).</summary>
    public static int ModuleCount(string text, QrErrorLevel level)
    {
        using var gen = new QRCodeGenerator();
        using var data = gen.CreateQrCode(text, ToEcc(level), forceUtf8: true);
        return data.ModuleMatrix.Count;
    }

    private static QRCodeGenerator.ECCLevel ToEcc(QrErrorLevel l) => l switch
    {
        QrErrorLevel.L => QRCodeGenerator.ECCLevel.L,
        QrErrorLevel.M => QRCodeGenerator.ECCLevel.M,
        QrErrorLevel.Q => QRCodeGenerator.ECCLevel.Q,
        _ => QRCodeGenerator.ECCLevel.H,
    };
}
