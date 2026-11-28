using NuvTools.AspNetCore.Blazor.Components;

namespace NuvTools.AspNetCore.Tests.Blazor;

public class TextDiffTests
{
    [Test]
    public void Identical_texts_are_all_unchanged()
    {
        var rows = TextDiff.Compare("a\nb\nc", "a\nb\nc");

        Assert.That(rows.Select(a => a.Kind), Is.All.EqualTo(TextDiffKind.Unchanged));
        Assert.That(rows.Select(a => a.New!.Number), Is.EqualTo(new[] { 1, 2, 3 }));
    }

    [Test]
    public void An_inserted_line_is_added_and_the_rest_keeps_aligned()
    {
        var rows = TextDiff.Compare("a\nb\nc", "a\nb\nx\nc");

        Assert.That(Shape(rows), Is.EqualTo("= = + ="));
        Assert.That(rows[2].New!.Text, Is.EqualTo("x"));
        Assert.That(rows[3].Old!.Number, Is.EqualTo(3));
        Assert.That(rows[3].New!.Number, Is.EqualTo(4));
    }

    [Test]
    public void A_deleted_line_is_removed()
    {
        var rows = TextDiff.Compare("a\nb\nc", "a\nc");

        Assert.That(Shape(rows), Is.EqualTo("= - ="));
        Assert.That(rows[1].Old!.Text, Is.EqualTo("b"));
        Assert.That(rows[1].New, Is.Null);
    }

    [Test]
    public void A_changed_line_is_paired_and_only_the_difference_is_marked()
    {
        var rows = TextDiff.Compare("{\n  \"Name\": \"Ana\",\n  \"Age\": 30\n}", "{\n  \"Name\": \"Ana Maria\",\n  \"Age\": 30\n}");

        Assert.That(Shape(rows), Is.EqualTo("= ~ = ="));
        var row = rows[1];
        Assert.That(row.Old!.Changed, Is.EqualTo(string.Empty));
        Assert.That(row.New!.Changed, Is.EqualTo(" Maria"));
        Assert.That(row.New.Before, Is.EqualTo("  \"Name\": \"Ana"));
        Assert.That(row.New.After, Is.EqualTo("\","));
    }

    [Test]
    public void More_removed_than_added_pairs_what_it_can()
    {
        var rows = TextDiff.Compare("a\nb1\nb2\nb3\nc", "a\nB1\nc");

        Assert.That(Shape(rows), Is.EqualTo("= ~ - - ="));
    }

    [Test]
    public void Nothing_before_means_everything_added()
    {
        Assert.That(Shape(TextDiff.Compare(null, "a\nb")), Is.EqualTo("+ +"));
        Assert.That(Shape(TextDiff.Compare("a\nb", "")), Is.EqualTo("- -"));
        Assert.That(TextDiff.Compare(null, null), Is.Empty);
    }

    [Test]
    public void Line_breaks_of_any_platform_compare_equal()
    {
        Assert.That(Shape(TextDiff.Compare("a\r\nb", "a\nb")), Is.EqualTo("= ="));
    }

    [Test]
    public void The_script_is_minimal_and_rebuilds_both_texts()
    {
        var random = new Random(7);

        for (var round = 0; round < 200; round++)
        {
            var a = Enumerable.Range(0, random.Next(0, 40)).Select(_ => ((char)('a' + random.Next(4))).ToString()).ToArray();
            var b = Enumerable.Range(0, random.Next(0, 40)).Select(_ => ((char)('a' + random.Next(4))).ToString()).ToArray();

            var rows = TextDiff.Compare(string.Join('\n', a), string.Join('\n', b));

            Assert.That(rows.Where(r => r.Old is not null).Select(r => r.Old!.Text), Is.EqualTo(a));
            Assert.That(rows.Where(r => r.New is not null).Select(r => r.New!.Text), Is.EqualTo(b));
            Assert.That(rows.Count(r => r.Kind == TextDiffKind.Unchanged), Is.EqualTo(Lcs(a, b)), $"round {round}");
        }
    }

    [Test]
    public void Texts_with_nothing_in_common_beyond_the_limit_fall_back_to_removed_and_added()
    {
        var a = string.Join('\n', Enumerable.Range(0, TextDiff.MaxEdits).Select(i => $"old {i}"));
        var b = string.Join('\n', Enumerable.Range(0, TextDiff.MaxEdits).Select(i => $"new {i}"));

        var rows = TextDiff.Compare(a, b);

        Assert.That(rows, Has.Count.EqualTo(TextDiff.MaxEdits));
        Assert.That(rows.Select(r => r.Kind), Is.All.EqualTo(TextDiffKind.Modified));
    }

    private static string Shape(IEnumerable<TextDiffRow> rows) => string.Join(' ', rows.Select(r => r.Kind switch
    {
        TextDiffKind.Unchanged => "=",
        TextDiffKind.Added => "+",
        TextDiffKind.Removed => "-",
        _ => "~"
    }));

    /// <summary>Length of the longest common subsequence: what a minimal script keeps unchanged.</summary>
    private static int Lcs(string[] a, string[] b)
    {
        var table = new int[a.Length + 1, b.Length + 1];

        for (var i = 1; i <= a.Length; i++)
            for (var j = 1; j <= b.Length; j++)
                table[i, j] = a[i - 1] == b[j - 1] ? table[i - 1, j - 1] + 1 : Math.Max(table[i - 1, j], table[i, j - 1]);

        return table[a.Length, b.Length];
    }
}
