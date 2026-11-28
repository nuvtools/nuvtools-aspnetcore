namespace NuvTools.AspNetCore.Blazor.Components;

/// <summary>
/// Compares two texts line by line (Myers' algorithm, the one behind <c>git diff</c>) and returns the
/// rows of a side-by-side view. Within a changed line it marks the part that differs. Pure .NET, so it
/// runs in WebAssembly and on the server alike.
/// </summary>
/// <remarks><see cref="NuvTextDiff"/> renders the rows as a component.</remarks>
public static class TextDiff
{
    /// <summary>
    /// Beyond this many line edits, the texts are shown as all removed and all added instead: the
    /// comparison would cost more than it tells for texts that have little in common.
    /// </summary>
    public const int MaxEdits = 2000;

    private enum Op { Equal, Delete, Insert }

    /// <summary>The side-by-side rows that turn <paramref name="oldText"/> into <paramref name="newText"/>.</summary>
    /// <param name="oldText">The previous version. <c>null</c> or empty means no lines.</param>
    /// <param name="newText">The new version. <c>null</c> or empty means no lines.</param>
    public static IReadOnlyList<TextDiffRow> Compare(string? oldText, string? newText)
    {
        var a = Lines(oldText);
        var b = Lines(newText);

        return ToRows(a, b, Edits(a, b));
    }

    private static string[] Lines(string? text) =>
        string.IsNullOrEmpty(text) ? [] : text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');

    /// <summary>The edit script, in order, as (operation, index in a, index in b).</summary>
    private static List<(Op Op, int A, int B)> Edits(string[] a, string[] b)
    {
        // Common head and tail cost nothing to match and shrink the search.
        var head = 0;
        while (head < a.Length && head < b.Length && a[head] == b[head]) head++;

        var tail = 0;
        while (tail < a.Length - head && tail < b.Length - head && a[^(tail + 1)] == b[^(tail + 1)]) tail++;

        var result = new List<(Op, int, int)>(a.Length + b.Length);
        for (var i = 0; i < head; i++) result.Add((Op.Equal, i, i));

        var middle = Myers(a, b, head, a.Length - tail, head, b.Length - tail);

        if (middle is null)
        {
            for (var i = head; i < a.Length - tail; i++) result.Add((Op.Delete, i, -1));
            for (var j = head; j < b.Length - tail; j++) result.Add((Op.Insert, -1, j));
        }
        else
        {
            result.AddRange(middle);
        }

        for (var i = tail; i > 0; i--) result.Add((Op.Equal, a.Length - i, b.Length - i));

        return result;
    }

    /// <summary>
    /// Shortest edit script between a[aStart..aEnd) and b[bStart..bEnd), or <c>null</c> past
    /// <see cref="MaxEdits"/>. Keeps the frontier of each round (only the diagonals it can reach), so
    /// memory grows with the square of the edits, not the product of the lengths.
    /// </summary>
    private static List<(Op, int, int)>? Myers(string[] a, string[] b, int aStart, int aEnd, int bStart, int bEnd)
    {
        var n = aEnd - aStart;
        var m = bEnd - bStart;
        var max = n + m;
        var offset = max + 1;
        var v = new int[2 * max + 3];
        var trace = new List<int[]>();

        for (var d = 0; d <= max; d++)
        {
            if (d > MaxEdits) return null;

            trace.Add(v[(offset - d - 1)..(offset + d + 2)]); // diagonals -d-1..d+1, as round d starts

            for (var k = -d; k <= d; k += 2)
            {
                var x = k == -d || (k != d && v[offset + k - 1] < v[offset + k + 1])
                    ? v[offset + k + 1]       // down: insertion
                    : v[offset + k - 1] + 1;  // right: deletion
                var y = x - k;

                while (x < n && y < m && a[aStart + x] == b[bStart + y])
                {
                    x++;
                    y++;
                }

                v[offset + k] = x;

                if (x >= n && y >= m) return Backtrack(trace, d, n, m, aStart, bStart);
            }
        }

        return null; // unreachable: d = n + m always reaches the end
    }

    private static List<(Op, int, int)> Backtrack(List<int[]> trace, int edits, int n, int m, int aStart, int bStart)
    {
        var script = new List<(Op, int, int)>(n + m);
        var x = n;
        var y = m;

        for (var d = edits; d > 0; d--)
        {
            var frontier = trace[d];
            int At(int k) => frontier[k + d + 1];

            var k = x - y;
            var previousK = k == -d || (k != d && At(k - 1) < At(k + 1)) ? k + 1 : k - 1;
            var previousX = At(previousK);
            var previousY = previousX - previousK;

            while (x > previousX && y > previousY)
            {
                x--;
                y--;
                script.Add((Op.Equal, aStart + x, bStart + y));
            }

            if (x == previousX)
            {
                y--;
                script.Add((Op.Insert, -1, bStart + y));
            }
            else
            {
                x--;
                script.Add((Op.Delete, aStart + x, -1));
            }
        }

        while (x > 0 && y > 0)
        {
            x--;
            y--;
            script.Add((Op.Equal, aStart + x, bStart + y));
        }

        script.Reverse();
        return script;
    }

    /// <summary>
    /// Equal lines become one row; in each run of edits, removed and added lines are paired as modified
    /// rows, and what is left over stays removed or added.
    /// </summary>
    private static List<TextDiffRow> ToRows(string[] a, string[] b, List<(Op Op, int A, int B)> edits)
    {
        var rows = new List<TextDiffRow>(edits.Count);
        var removed = new List<int>();
        var added = new List<int>();

        void Flush()
        {
            var paired = Math.Min(removed.Count, added.Count);

            for (var i = 0; i < paired; i++)
                rows.Add(Modified(a[removed[i]], removed[i] + 1, b[added[i]], added[i] + 1));

            for (var i = paired; i < removed.Count; i++)
                rows.Add(new TextDiffRow(TextDiffKind.Removed, new TextDiffLine(removed[i] + 1, a[removed[i]]), null));

            for (var i = paired; i < added.Count; i++)
                rows.Add(new TextDiffRow(TextDiffKind.Added, null, new TextDiffLine(added[i] + 1, b[added[i]])));

            removed.Clear();
            added.Clear();
        }

        foreach (var (op, i, j) in edits)
        {
            switch (op)
            {
                case Op.Delete: removed.Add(i); break;
                case Op.Insert: added.Add(j); break;
                default:
                    Flush();
                    rows.Add(new TextDiffRow(TextDiffKind.Unchanged, new TextDiffLine(i + 1, a[i]), new TextDiffLine(j + 1, b[j])));
                    break;
            }
        }

        Flush();
        return rows;
    }

    /// <summary>A changed line: what both versions share at the start and the end is left unmarked.</summary>
    private static TextDiffRow Modified(string oldLine, int oldNumber, string newLine, int newNumber)
    {
        var prefix = 0;
        while (prefix < oldLine.Length && prefix < newLine.Length && oldLine[prefix] == newLine[prefix]) prefix++;

        var suffix = 0;
        while (suffix < oldLine.Length - prefix && suffix < newLine.Length - prefix && oldLine[^(suffix + 1)] == newLine[^(suffix + 1)]) suffix++;

        return new TextDiffRow(TextDiffKind.Modified,
            new TextDiffLine(oldNumber, oldLine, prefix, oldLine.Length - prefix - suffix),
            new TextDiffLine(newNumber, newLine, prefix, newLine.Length - prefix - suffix));
    }
}
