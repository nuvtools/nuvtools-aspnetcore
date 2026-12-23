using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;

namespace NuvTools.AspNetCore.Blazor.Components;

/// <summary>
/// A canvas to sign on with a finger, a stylus or the mouse, captured as an image.
/// </summary>
/// <remarks>
/// Draws with pointer events, so touch, pen and mouse behave the same, and scales the drawing buffer to
/// the device pixel ratio so strokes stay sharp on high-density screens. It renders no layout of its own:
/// size it through <see cref="Class"/>/<see cref="Style"/>. Capture the component with <c>@ref</c> to
/// clear it, check whether anything was drawn, and capture the signature.
/// </remarks>
/// <example>
/// <code>
/// &lt;NuvSignaturePad @ref="_pad" Style="width:100%;height:200px;border:1px dashed #999" /&gt;
///
/// @code {
///     private NuvSignaturePad _pad = default!;
///
///     private async Task SignAsync()
///     {
///         var signature = await _pad.CaptureAsync();
///         if (signature is null) return; // nothing drawn
///         await SaveAsync(signature.Base64);
///     }
/// }
/// </code>
/// </example>
public partial class NuvSignaturePad : IAsyncDisposable
{
    private const string ModulePath = "./_content/NuvTools.AspNetCore.Blazor/signaturepad.js";

    [Inject] private IJSRuntime JSRuntime { get; set; } = default!;

    private ElementReference _canvas;
    private IJSObjectReference? _module;
    private IJSObjectReference? _instance;
    private DotNetObjectReference<NuvSignaturePad>? _self;

    /// <summary>Stroke colour, as any CSS colour.</summary>
    [Parameter] public string PenColor { get; set; } = "#111111";

    /// <summary>Stroke width, in CSS pixels.</summary>
    [Parameter] public double PenWidth { get; set; } = 2.5;

    /// <summary>
    /// Background painted under the strokes, as any CSS colour; <c>null</c> keeps it transparent.
    /// A filled background keeps the signature readable when the image is shown on a dark page.
    /// </summary>
    [Parameter] public string? BackgroundColor { get; set; } = "#ffffff";

    /// <summary>CSS class applied to the canvas.</summary>
    [Parameter] public string? Class { get; set; }

    /// <summary>Inline style applied to the canvas. Give it a size: the canvas has none of its own.</summary>
    [Parameter] public string? Style { get; set; }

    /// <summary>Raised when the first stroke of an empty pad begins.</summary>
    [Parameter] public EventCallback OnStarted { get; set; }

    /// <summary>Any other attribute is applied to the canvas element.</summary>
    [Parameter(CaptureUnmatchedValues = true)]
    public IReadOnlyDictionary<string, object>? AdditionalAttributes { get; set; }

    /// <inheritdoc />
    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (firstRender)
            await GetInstanceAsync(CancellationToken.None).ConfigureAwait(false);
    }

    /// <summary>Erases every stroke.</summary>
    /// <param name="cancellationToken">A cancellation token to observe.</param>
    public async Task ClearAsync(CancellationToken cancellationToken = default)
    {
        var instance = await GetInstanceAsync(cancellationToken).ConfigureAwait(false);
        await instance.InvokeVoidAsync("clear", cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Whether nothing has been drawn since the pad was created or last cleared.</summary>
    /// <param name="cancellationToken">A cancellation token to observe.</param>
    public async Task<bool> IsEmptyAsync(CancellationToken cancellationToken = default)
    {
        var instance = await GetInstanceAsync(cancellationToken).ConfigureAwait(false);
        return await instance.InvokeAsync<bool>("isEmpty", cancellationToken).ConfigureAwait(false);
    }

    /// <summary>The signature as a PNG, or <c>null</c> when nothing was drawn.</summary>
    /// <param name="cancellationToken">A cancellation token to observe.</param>
    public async Task<SignatureCapture?> CaptureAsync(CancellationToken cancellationToken = default)
    {
        var instance = await GetInstanceAsync(cancellationToken).ConfigureAwait(false);
        var transfer = await instance.InvokeAsync<CaptureTransfer?>("capture", cancellationToken).ConfigureAwait(false);

        if (transfer is null || await transfer.ReadAsync(cancellationToken).ConfigureAwait(false) is not var (bytes, dataUrl))
            return null;

        return new SignatureCapture
        {
            DataUrl = dataUrl,
            Decoded = bytes,
            Width = transfer.Width,
            Height = transfer.Height,
            Strokes = transfer.Strokes
        };
    }

    private async ValueTask<IJSObjectReference> GetInstanceAsync(CancellationToken cancellationToken)
    {
        if (_instance is not null) return _instance;

        _module ??= await JSRuntime.InvokeAsync<IJSObjectReference>("import", cancellationToken, ModulePath).ConfigureAwait(false);

        return _instance = await _module.InvokeAsync<IJSObjectReference>("create", cancellationToken, _canvas, new
        {
            penColor = PenColor,
            penWidth = PenWidth,
            backgroundColor = BackgroundColor
        }, _self ??= DotNetObjectReference.Create(this)).ConfigureAwait(false);
    }

    /// <summary>Called by the module when the first stroke of an empty pad begins.</summary>
    [JSInvokable]
    public Task NotifyStartedAsync() => OnStarted.InvokeAsync();

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        try
        {
            if (_instance is not null)
            {
                await _instance.InvokeVoidAsync("dispose").ConfigureAwait(false);
                await _instance.DisposeAsync().ConfigureAwait(false);
            }

            if (_module is not null)
                await _module.DisposeAsync().ConfigureAwait(false);
        }
        catch (JSDisconnectedException) { }
        catch (ObjectDisposedException) { }
        catch (OperationCanceledException) { }
        finally
        {
            _instance = null;
            _module = null;
            _self?.Dispose();
            _self = null;
        }

        GC.SuppressFinalize(this);
    }
}
