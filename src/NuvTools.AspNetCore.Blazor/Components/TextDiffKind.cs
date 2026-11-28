namespace NuvTools.AspNetCore.Blazor.Components;

/// <summary>What happened to a row of a <see cref="TextDiff"/> comparison.</summary>
public enum TextDiffKind
{
    /// <summary>The line is the same on both sides.</summary>
    Unchanged,

    /// <summary>The line exists only in the new text.</summary>
    Added,

    /// <summary>The line exists only in the old text.</summary>
    Removed,

    /// <summary>The line was changed: the old and the new version sit side by side.</summary>
    Modified
}
