using Microsoft.AspNetCore.Components;

namespace NuvTools.AspNetCore.Blazor.Components;

/// <summary>
/// Shows two versions of a text side by side, line by line: removed lines on the left, added on the
/// right, changed lines paired with the differing part marked. Built for audit trails (formatted JSON
/// before and after a change), but works for any text.
/// </summary>
/// <remarks>
/// Needs the stylesheet <c>_content/NuvTools.AspNetCore.Blazor/textdiff.css</c>; its colours are CSS
/// variables (<c>--nuv-diff-added</c>, <c>--nuv-diff-removed</c>, ...) the app can override. The
/// comparison runs only when a text changes. For the rows themselves, use <see cref="TextDiff"/>.
/// </remarks>
/// <example>
/// <code>
/// &lt;NuvTextDiff OldText="@before" NewText="@after" Style="max-height:420px;overflow:auto" /&gt;
/// </code>
/// </example>
public partial class NuvTextDiff
{
    private IReadOnlyList<TextDiffRow> _rows = [];
    private (string?, string?)? _compared;

    /// <summary>The previous version. Empty when the item was just created.</summary>
    [Parameter] public string? OldText { get; set; }

    /// <summary>The new version. Empty when the item was deleted.</summary>
    [Parameter] public string? NewText { get; set; }

    /// <summary>CSS class applied to the container.</summary>
    [Parameter] public string? Class { get; set; }

    /// <summary>Inline style applied to the container (a max-height with overflow, for instance).</summary>
    [Parameter] public string? Style { get; set; }

    /// <summary>Any other attribute is applied to the container.</summary>
    [Parameter(CaptureUnmatchedValues = true)]
    public IReadOnlyDictionary<string, object>? AdditionalAttributes { get; set; }

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        var wanted = (OldText, NewText);
        if (_compared == wanted) return;

        _compared = wanted;
        _rows = TextDiff.Compare(OldText, NewText);
    }
}
