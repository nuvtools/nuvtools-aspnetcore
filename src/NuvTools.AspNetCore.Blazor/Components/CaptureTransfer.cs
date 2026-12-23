using Microsoft.JSInterop;

namespace NuvTools.AspNetCore.Blazor.Components;

/// <summary>
/// What a module answers to <c>capture</c>: the image as a stream reference plus its details. The image
/// travels as a stream because the framework sends it in chunks; as a plain return value it would be
/// one message, and Blazor Server refuses incoming messages above 32 KB by default.
/// </summary>
internal sealed class CaptureTransfer
{
    /// <summary>Upper bound for one image. Far above any canvas a browser encodes; only a guard.</summary>
    public const long MaxBytes = 64 * 1024 * 1024;

    public IJSStreamReference? Stream { get; init; }

    public string? ContentType { get; init; }

    public int Width { get; init; }

    public int Height { get; init; }

    public int Strokes { get; init; }

    /// <summary>Reads the image and releases the stream reference.</summary>
    /// <returns>The bytes and the equivalent data URL, or <c>null</c> when there is no image.</returns>
    public async ValueTask<(byte[] Bytes, string DataUrl)?> ReadAsync(CancellationToken cancellationToken)
    {
        if (Stream is null) return null;

        await using (Stream.ConfigureAwait(false))
        {
            var source = await Stream.OpenReadStreamAsync(MaxBytes, cancellationToken).ConfigureAwait(false);

            await using (source.ConfigureAwait(false))
            {
                using var buffer = new MemoryStream();
                await source.CopyToAsync(buffer, cancellationToken).ConfigureAwait(false);

                var bytes = buffer.ToArray();
                return (bytes, $"data:{ContentType};base64,{Convert.ToBase64String(bytes)}");
            }
        }
    }
}
