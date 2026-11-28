using System.Globalization;
using System.Text;
using NuvTools.AspNetCore.Blazor.Components.QrCode;

namespace NuvTools.AspNetCore.Blazor.Components;

/// <summary>
/// Encodes text (a URL, a code, a payment payload) as a QR code image. Implemented here, with no
/// dependency, so it runs in Blazor WebAssembly as well as on the server (for a PDF or an e-mail).
/// </summary>
/// <remarks>
/// UTF-8 text in byte mode, versions 1 to 40, the mask chosen by the standard penalty rules.
/// <see cref="NuvQrCode"/> renders the same SVG as a component.
/// </remarks>
public static class QrCodeImage
{
    /// <summary>Blank margin, in modules, scanners rely on (the standard asks for four).</summary>
    private const int QuietZoneModules = 4;

    /// <summary>
    /// The QR code as an SVG document that fills its container (it carries a viewBox, not a fixed size).
    /// </summary>
    /// <param name="value">The text to encode.</param>
    /// <param name="errorCorrection">How much damage the code tolerates.</param>
    /// <param name="darkColor">Colour of the modules, as <c>#rrggbb</c>.</param>
    /// <param name="lightColor">Background colour, as <c>#rrggbb</c>.</param>
    /// <param name="quietZone">Whether to draw the blank margin scanners rely on. Leave it on unless the page already gives one.</param>
    /// <exception cref="ArgumentException">The text is empty or too long, or a colour is not <c>#rrggbb</c>.</exception>
    public static string ToSvg(string value, QrCodeErrorCorrection errorCorrection = QrCodeErrorCorrection.Medium,
        string darkColor = "#000000", string lightColor = "#ffffff", bool quietZone = true)
    {
        ArgumentException.ThrowIfNullOrEmpty(value);
        Rgba(darkColor, nameof(darkColor));
        Rgba(lightColor, nameof(lightColor));

        var modules = QrEncoder.Encode(value, errorCorrection);
        var size = modules.GetLength(0);
        var border = quietZone ? QuietZoneModules : 0;
        var full = size + border * 2;

        // One sub-path per horizontal run of dark modules keeps the markup small.
        var path = new StringBuilder();

        for (var y = 0; y < size; y++)
        {
            for (var x = 0; x < size; x++)
            {
                if (!modules[y, x]) continue;

                var start = x;
                while (x + 1 < size && modules[y, x + 1]) x++;
                var run = x - start + 1;

                path.Append(CultureInfo.InvariantCulture, $"M{start + border},{y + border}h{run}v1h-{run}z");
            }
        }

        return $"""<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 {full} {full}" width="100%" height="100%" shape-rendering="crispEdges"><rect width="{full}" height="{full}" fill="{lightColor}"/><path d="{path}" fill="{darkColor}"/></svg>""";
    }

    /// <summary>The QR code as PNG bytes.</summary>
    /// <param name="value">The text to encode.</param>
    /// <param name="pixelsPerModule">Size of each module, in pixels.</param>
    /// <param name="errorCorrection">How much damage the code tolerates.</param>
    /// <param name="darkColor">Colour of the modules, as <c>#rrggbb</c> or <c>#rrggbbaa</c>.</param>
    /// <param name="lightColor">Background colour, as <c>#rrggbb</c> or <c>#rrggbbaa</c>.</param>
    /// <param name="quietZone">Whether to draw the blank margin scanners rely on.</param>
    /// <exception cref="ArgumentException">The text is empty or too long, or a colour is not <c>#rrggbb</c>.</exception>
    public static byte[] ToPng(string value, int pixelsPerModule = 10, QrCodeErrorCorrection errorCorrection = QrCodeErrorCorrection.Medium,
        string darkColor = "#000000", string lightColor = "#ffffff", bool quietZone = true)
    {
        ArgumentException.ThrowIfNullOrEmpty(value);
        ArgumentOutOfRangeException.ThrowIfLessThan(pixelsPerModule, 1);
        var dark = Rgba(darkColor, nameof(darkColor));
        var light = Rgba(lightColor, nameof(lightColor));

        var modules = QrEncoder.Encode(value, errorCorrection);
        var size = modules.GetLength(0);
        var border = quietZone ? QuietZoneModules : 0;
        var pixels = (size + border * 2) * pixelsPerModule;

        return PngWriter.Write(pixels, pixels, (x, y) =>
        {
            var column = x / pixelsPerModule - border;
            var row = y / pixelsPerModule - border;
            var inside = column >= 0 && column < size && row >= 0 && row < size;
            return inside && modules[row, column] ? dark : light;
        });
    }

    /// <summary>
    /// <c>#rrggbb</c> (or <c>#rrggbbaa</c>) as RGBA bytes. Checking the format also keeps anything but a
    /// colour out of the SVG markup.
    /// </summary>
    private static byte[] Rgba(string hex, string parameter)
    {
        var digits = hex is ['#', .. var rest] ? rest : string.Empty;

        if (digits.Length is not (6 or 8) || !digits.All(char.IsAsciiHexDigit))
            throw new ArgumentException($"'{hex}' is not a #rrggbb colour.", parameter);

        var bytes = Convert.FromHexString(digits);
        return bytes.Length == 4 ? bytes : [bytes[0], bytes[1], bytes[2], 255];
    }
}
