namespace NuvTools.AspNetCore.Blazor.Components;

/// <summary>One row of a side-by-side comparison.</summary>
/// <param name="Kind">What happened to the line.</param>
/// <param name="Old">The old line; <c>null</c> for an added line.</param>
/// <param name="New">The new line; <c>null</c> for a removed line.</param>
public sealed record TextDiffRow(TextDiffKind Kind, TextDiffLine? Old, TextDiffLine? New);
