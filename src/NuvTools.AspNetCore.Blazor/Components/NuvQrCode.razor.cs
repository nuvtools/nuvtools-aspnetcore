using Microsoft.AspNetCore.Components;

namespace NuvTools.AspNetCore.Blazor.Components;

/// <summary>
/// Shows a QR code for a text: a link to open on a phone, a pairing code, a payment payload.
/// </summary>
/// <remarks>
/// Rendered as inline SVG by the encoder in this package (no JavaScript, no third-party library), so it is sharp at any size and works in
/// WebAssembly and server rendering alike. The code is regenerated only when a parameter that changes it
/// changes. For an image file (PDF, e-mail), use <see cref="QrCodeImage"/>.
/// </remarks>
/// <example>
/// <code>
/// &lt;NuvQrCode Value="https://example.com/pair#code=123456" Size="240" AriaLabel="Scan to pair" /&gt;
/// </code>
/// </example>
public partial class NuvQrCode
{
    private string? _svg;
    private (string?, QrCodeErrorCorrection, string, string, bool) _rendered;

    /// <summary>The text to encode. Nothing is drawn while it is empty.</summary>
    [Parameter, EditorRequired] public string? Value { get; set; }

    /// <summary>Width and height, in CSS pixels.</summary>
    [Parameter] public int Size { get; set; } = 220;

    /// <summary>How much damage the code tolerates.</summary>
    [Parameter] public QrCodeErrorCorrection ErrorCorrection { get; set; } = QrCodeErrorCorrection.Medium;

    /// <summary>Colour of the modules, as <c>#rrggbb</c>. Keep it dark on a light background: scanners expect contrast.</summary>
    [Parameter] public string DarkColor { get; set; } = "#000000";

    /// <summary>Background colour, as <c>#rrggbb</c>.</summary>
    [Parameter] public string LightColor { get; set; } = "#ffffff";

    /// <summary>Whether to draw the blank margin scanners rely on.</summary>
    [Parameter] public bool QuietZone { get; set; } = true;

    /// <summary>What a screen reader announces for the code.</summary>
    [Parameter] public string? AriaLabel { get; set; }

    /// <summary>CSS class applied to the container.</summary>
    [Parameter] public string? Class { get; set; }

    /// <summary>Inline style appended to the container's size.</summary>
    [Parameter] public string? Style { get; set; }

    /// <summary>Any other attribute is applied to the container.</summary>
    [Parameter(CaptureUnmatchedValues = true)]
    public IReadOnlyDictionary<string, object>? AdditionalAttributes { get; set; }

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        var wanted = (Value, ErrorCorrection, DarkColor, LightColor, QuietZone);

        if (wanted == _rendered && (_svg is not null || string.IsNullOrEmpty(Value))) return;

        _rendered = wanted;
        _svg = string.IsNullOrEmpty(Value) ? null : QrCodeImage.ToSvg(Value, ErrorCorrection, DarkColor, LightColor, QuietZone);
    }
}
