namespace NuvTools.AspNetCore.Blazor.Components;

/// <summary>
/// How much of a QR code can be damaged or covered and still be read. More correction means a denser code.
/// </summary>
public enum QrCodeErrorCorrection
{
    /// <summary>About 7% recoverable.</summary>
    Low,

    /// <summary>About 15% recoverable. A good default for screens.</summary>
    Medium,

    /// <summary>About 25% recoverable.</summary>
    Quartile,

    /// <summary>About 30% recoverable. For print, or when a logo covers the centre.</summary>
    High
}
