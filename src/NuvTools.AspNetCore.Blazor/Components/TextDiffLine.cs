namespace NuvTools.AspNetCore.Blazor.Components;

/// <summary>One side of a <see cref="TextDiffRow"/>: a line of the old or the new text.</summary>
/// <param name="Number">Line number in its own text, starting at 1.</param>
/// <param name="Text">The line, without its line break.</param>
/// <param name="ChangeStart">Where the changed part starts, for a modified line; 0 otherwise.</param>
/// <param name="ChangeLength">Length of the changed part, for a modified line; 0 otherwise.</param>
public sealed record TextDiffLine(int Number, string Text, int ChangeStart = 0, int ChangeLength = 0)
{
    /// <summary>The text before the changed part (the whole line when nothing inside it changed).</summary>
    public string Before => ChangeLength == 0 ? Text : Text[..ChangeStart];

    /// <summary>The changed part of a modified line.</summary>
    public string Changed => ChangeLength == 0 ? string.Empty : Text.Substring(ChangeStart, ChangeLength);

    /// <summary>The text after the changed part.</summary>
    public string After => ChangeLength == 0 ? string.Empty : Text[(ChangeStart + ChangeLength)..];
}
