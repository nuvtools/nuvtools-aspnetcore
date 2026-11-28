using System.Globalization;
using QRCoder;

namespace NuvTools.AspNetCore.Blazor.Components;

/// <summary>
/// Encodes text (a URL, a code, a payment payload) as a QR code image. Pure .NET, so it runs in
/// Blazor WebAssembly as well as on the server (for a PDF or an e-mail, for instance).
/// </summary>
/// <remarks><see cref="NuvQrCode"/> renders the same SVG as a component.</remarks>
public static class QrCodeImage
{
    /// <summary>
    /// The QR code as an SVG document that scales to its container (it carries a viewBox, not a size).
    /// </summary>
    /// <param name="value">The text to encode.</param>
    /// <param name="errorCorrection">How much damage the code tolerates.</param>
    /// <param name="darkColor">Colour of the modules, as <c>#rrggbb</c>.</param>
    /// <param name="lightColor">Background colour, as <c>#rrggbb</c>.</param>
    /// <param name="quietZone">Whether to draw the blank margin scanners rely on. Leave it on unless the page already gives one.</param>
    public static string ToSvg(string value, QrCodeErrorCorrection errorCorrection = QrCodeErrorCorrection.Medium,
        string darkColor = "#000000", string lightColor = "#ffffff", bool quietZone = true)
    {
        ArgumentException.ThrowIfNullOrEmpty(value);

        using var data = Encode(value, errorCorrection);
        return new SvgQRCode(data).GetGraphic(10, darkColor, lightColor, quietZone, SvgQRCode.SizingMode.ViewBoxAttribute);
    }

    /// <summary>The QR code as PNG bytes.</summary>
    /// <param name="value">The text to encode.</param>
    /// <param name="pixelsPerModule">Size of each module, in pixels.</param>
    /// <param name="errorCorrection">How much damage the code tolerates.</param>
    /// <param name="darkColor">Colour of the modules, as <c>#rrggbb</c>.</param>
    /// <param name="lightColor">Background colour, as <c>#rrggbb</c>.</param>
    /// <param name="quietZone">Whether to draw the blank margin scanners rely on.</param>
    public static byte[] ToPng(string value, int pixelsPerModule = 10, QrCodeErrorCorrection errorCorrection = QrCodeErrorCorrection.Medium,
        string darkColor = "#000000", string lightColor = "#ffffff", bool quietZone = true)
    {
        ArgumentException.ThrowIfNullOrEmpty(value);
        ArgumentOutOfRangeException.ThrowIfLessThan(pixelsPerModule, 1);

        using var data = Encode(value, errorCorrection);
        return new PngByteQRCode(data).GetGraphic(pixelsPerModule, Rgba(darkColor), Rgba(lightColor), quietZone);
    }

    private static QRCodeData Encode(string value, QrCodeErrorCorrection errorCorrection)
    {
        using var generator = new QRCodeGenerator();
        return generator.CreateQrCode(value, errorCorrection switch
        {
            QrCodeErrorCorrection.Low => QRCodeGenerator.ECCLevel.L,
            QrCodeErrorCorrection.Quartile => QRCodeGenerator.ECCLevel.Q,
            QrCodeErrorCorrection.High => QRCodeGenerator.ECCLevel.H,
            _ => QRCodeGenerator.ECCLevel.M
        });
    }

    /// <summary><c>#rrggbb</c> (or <c>#rrggbbaa</c>) as the RGBA bytes the PNG writer takes.</summary>
    private static byte[] Rgba(string hex)
    {
        var digits = hex.TrimStart('#');

        if (digits.Length is not (6 or 8) || !uint.TryParse(digits, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out _))
            throw new ArgumentException($"'{hex}' is not a #rrggbb colour.", nameof(hex));

        var bytes = Convert.FromHexString(digits);
        return bytes.Length == 4 ? bytes : [bytes[0], bytes[1], bytes[2], 255];
    }
}
