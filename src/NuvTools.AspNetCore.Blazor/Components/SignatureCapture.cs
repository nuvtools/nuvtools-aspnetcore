namespace NuvTools.AspNetCore.Blazor.Components;

/// <summary>
/// A signature drawn on a <see cref="NuvSignaturePad"/>, as a PNG.
/// </summary>
public sealed class SignatureCapture
{
    private byte[]? _bytes;

    /// <summary>The content when it is already decoded, so <see cref="Bytes"/> does not decode it again.</summary>
    internal byte[]? Decoded { init => _bytes = value; }

    /// <summary>The full data URL, as produced by the canvas (<c>data:image/png;base64,...</c>).</summary>
    public required string DataUrl { get; init; }

    /// <summary>The image width, in pixels (the drawing buffer, already scaled to the device pixel ratio).</summary>
    public int Width { get; init; }

    /// <summary>The image height, in pixels.</summary>
    public int Height { get; init; }

    /// <summary>How many strokes the signature has; a tap or a dot counts as one.</summary>
    public int Strokes { get; init; }

    /// <summary>The MIME type of the image, read from <see cref="DataUrl"/>.</summary>
    public string ContentType
    {
        get
        {
            var start = DataUrl.IndexOf(':') + 1;
            var end = DataUrl.IndexOf(';');
            return start > 0 && end > start ? DataUrl[start..end] : string.Empty;
        }
    }

    /// <summary>The image content in Base64, already without the <c>data:...;base64,</c> prefix.</summary>
    public string Base64
    {
        get
        {
            var separator = DataUrl.IndexOf(',');
            return separator >= 0 ? DataUrl[(separator + 1)..] : string.Empty;
        }
    }

    /// <summary>The decoded image content.</summary>
    public byte[] Bytes => _bytes ??= Convert.FromBase64String(Base64);
}
