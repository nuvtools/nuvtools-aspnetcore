using NuvTools.AspNetCore.Blazor.Components;

namespace NuvTools.AspNetCore.Tests.Blazor;

[TestFixture]
public class TextDiffEdgeCaseTests
{
    private static string Shape(IEnumerable<TextDiffRow> rows) => string.Join(' ', rows.Select(r => r.Kind switch
    {
        TextDiffKind.Unchanged => "=",
        TextDiffKind.Added => "+",
        TextDiffKind.Removed => "-",
        _ => "~"
    }));

    [TestCase("", "")]
    [TestCase(null, "")]
    [TestCase("", null)]
    public void EmptyOrNull_GivesNoRows(string? oldText, string? newText)
    {
        Assert.That(TextDiff.Compare(oldText, newText), Is.Empty);
    }

    [Test]
    public void OldCarriageReturns_AreLineBreaks()
    {
        Assert.That(Shape(TextDiff.Compare("a\rb\rc", "a\nb\nc")), Is.EqualTo("= = ="));
    }

    [Test]
    public void TrailingLineBreak_IsAnEmptyLastLine()
    {
        var rows = TextDiff.Compare("a", "a\n");

        Assert.That(Shape(rows), Is.EqualTo("= +"));
        Assert.That(rows[1].New!.Text, Is.Empty);
        Assert.That(rows[1].New!.Number, Is.EqualTo(2));
    }

    [Test]
    public void SingleLine_Changed_IsModified()
    {
        var rows = TextDiff.Compare("hello", "world");

        Assert.That(Shape(rows), Is.EqualTo("~"));
        Assert.That(rows[0].Old!.Number, Is.EqualTo(1));
        Assert.That(rows[0].New!.Number, Is.EqualTo(1));
    }

    [Test]
    public void WhitespaceDifference_IsAChange()
    {
        Assert.That(Shape(TextDiff.Compare("a ", "a")), Is.EqualTo("~"));
        Assert.That(Shape(TextDiff.Compare("A", "a")), Is.EqualTo("~"));
    }

    [Test]
    public void MoreAddedThanRemoved_PairsWhatItCan_ThenAdds()
    {
        Assert.That(Shape(TextDiff.Compare("a\nx\nc", "a\ny1\ny2\ny3\nc")), Is.EqualTo("= ~ + + ="));
    }

    [Test]
    public void SeparateEditRuns_ArePairedSeparately()
    {
        var rows = TextDiff.Compare("a\nb\nc\nd\ne", "a\nB\nc\nD\ne");

        Assert.That(Shape(rows), Is.EqualTo("= ~ = ~ ="));
        Assert.That(rows[1].Old!.Text, Is.EqualTo("b"));
        Assert.That(rows[1].New!.Text, Is.EqualTo("B"));
        Assert.That(rows[3].Old!.Text, Is.EqualTo("d"));
    }

    [Test]
    public void LineNumbers_FollowEachSide()
    {
        var rows = TextDiff.Compare("1\n2\n3\n4", "0\n1\n4\n5");

        foreach (var row in rows)
        {
            if (row.Old is not null) Assert.That(row.Old.Text, Is.EqualTo(new[] { "1", "2", "3", "4" }[row.Old.Number - 1]));
            if (row.New is not null) Assert.That(row.New.Text, Is.EqualTo(new[] { "0", "1", "4", "5" }[row.New.Number - 1]));
        }

        Assert.That(rows.Where(r => r.Old is not null).Select(r => r.Old!.Number), Is.Ordered.Ascending);
        Assert.That(rows.Where(r => r.New is not null).Select(r => r.New!.Number), Is.Ordered.Ascending);
    }

    [Test]
    public void UnchangedAndAddedAndRemoved_HaveNoMarkedPart()
    {
        var rows = TextDiff.Compare("keep\ngone", "keep\nnew\nnewer");

        foreach (var line in rows.Where(r => r.Kind != TextDiffKind.Modified).SelectMany(r => new[] { r.Old, r.New }).OfType<TextDiffLine>())
        {
            Assert.That(line.ChangeLength, Is.Zero);
            Assert.That(line.Changed, Is.Empty);
            Assert.That(line.Before, Is.EqualTo(line.Text));
        }
    }

    [Test]
    public void Modified_ChangeAtTheStart()
    {
        var row = TextDiff.Compare("cat sat", "bat sat")[0];

        Assert.That(row.Old!.Changed, Is.EqualTo("c"));
        Assert.That(row.New!.Changed, Is.EqualTo("b"));
        Assert.That(row.New.Before, Is.Empty);
        Assert.That(row.New.After, Is.EqualTo("at sat"));
    }

    [Test]
    public void Modified_ChangeAtTheEnd()
    {
        var row = TextDiff.Compare("total: 10", "total: 12")[0];

        Assert.That(row.Old!.Before, Is.EqualTo("total: 1"));
        Assert.That(row.Old.Changed, Is.EqualTo("0"));
        Assert.That(row.New!.Changed, Is.EqualTo("2"));
        Assert.That(row.New.After, Is.Empty);
    }

    [Test]
    public void Modified_PrefixAndSuffixDoNotOverlap()
    {
        // "aa" -> "aaa": the common prefix eats "aa"; the suffix must not count those twice.
        var row = TextDiff.Compare("aa", "aaa")[0];

        Assert.That(row.Old!.Before + row.Old.Changed + row.Old.After, Is.EqualTo("aa"));
        Assert.That(row.New!.Before + row.New.Changed + row.New.After, Is.EqualTo("aaa"));
        Assert.That(row.New.Changed, Is.EqualTo("a"));
        Assert.That(row.Old.Changed, Is.Empty);
    }

    [Test]
    public void Modified_PartsAlwaysRebuildTheLine()
    {
        var random = new Random(11);
        for (var round = 0; round < 300; round++)
        {
            string Word() => new(Enumerable.Range(0, random.Next(1, 8)).Select(_ => "abc "[random.Next(4)]).ToArray());
            var oldLine = Word();
            var newLine = Word();
            if (oldLine == newLine) continue;

            var row = TextDiff.Compare(oldLine, newLine).Single();

            Assert.That(row.Old!.Before + row.Old.Changed + row.Old.After, Is.EqualTo(oldLine), $"'{oldLine}' -> '{newLine}'");
            Assert.That(row.New!.Before + row.New.Changed + row.New.After, Is.EqualTo(newLine), $"'{oldLine}' -> '{newLine}'");
            Assert.That(row.Old.ChangeStart, Is.EqualTo(row.New.ChangeStart));
        }
    }

    [Test]
    public void LargeTexts_WithSmallChanges_StayMinimal()
    {
        var a = Enumerable.Range(0, 5000).Select(i => $"line {i}").ToArray();
        var b = a.ToList();
        b[100] = "changed";
        b.RemoveAt(2500);
        b.Insert(4000, "inserted");

        var rows = TextDiff.Compare(string.Join('\n', a), string.Join('\n', b));

        Assert.That(rows.Count(r => r.Kind == TextDiffKind.Unchanged), Is.EqualTo(4998));
        Assert.That(rows.Count(r => r.Kind != TextDiffKind.Unchanged), Is.EqualTo(3));
    }

    [Test]
    public void BeyondMaxEdits_StillRebuildsBothTexts()
    {
        var a = Enumerable.Range(0, TextDiff.MaxEdits + 10).Select(i => $"old {i}").ToArray();
        var b = Enumerable.Range(0, TextDiff.MaxEdits / 2).Select(i => $"new {i}").ToArray();

        var rows = TextDiff.Compare("head\n" + string.Join('\n', a) + "\ntail", "head\n" + string.Join('\n', b) + "\ntail");

        Assert.That(rows[0].Kind, Is.EqualTo(TextDiffKind.Unchanged));
        Assert.That(rows[^1].Kind, Is.EqualTo(TextDiffKind.Unchanged));
        Assert.That(rows.Where(r => r.Old is not null).Select(r => r.Old!.Text), Is.EqualTo(new[] { "head" }.Concat(a).Append("tail")));
        Assert.That(rows.Where(r => r.New is not null).Select(r => r.New!.Text), Is.EqualTo(new[] { "head" }.Concat(b).Append("tail")));
    }
}

[TestFixture]
public class TextDiffLineTests
{
    [Test]
    public void NoChange_IsAllBefore()
    {
        var line = new TextDiffLine(3, "text");

        Assert.That(line.Before, Is.EqualTo("text"));
        Assert.That(line.Changed, Is.Empty);
        Assert.That(line.After, Is.Empty);
    }

    [Test]
    public void ChangeInTheMiddle_SplitsInThree()
    {
        var line = new TextDiffLine(1, "abcdef", 2, 3);

        Assert.That((line.Before, line.Changed, line.After), Is.EqualTo(("ab", "cde", "f")));
    }

    [Test]
    public void ZeroLengthChange_IgnoresTheStart()
    {
        var line = new TextDiffLine(1, "abc", 2, 0);

        Assert.That(line.Before, Is.EqualTo("abc"));
    }

    [Test]
    public void Records_CompareByValue()
    {
        var line = new TextDiffLine(1, "a", 0, 1);
        var sameLine = new TextDiffLine(1, "a", 0, 1);
        var row = new TextDiffRow(TextDiffKind.Added, null, new TextDiffLine(1, "a"));
        var sameRow = new TextDiffRow(TextDiffKind.Added, null, new TextDiffLine(1, "a"));

        Assert.That(sameLine, Is.EqualTo(line));
        Assert.That(sameRow, Is.EqualTo(row));
        Assert.That(new TextDiffLine(2, "a", 0, 1), Is.Not.EqualTo(line));
    }
}

[TestFixture]
public class CameraCaptureTests
{
    [Test]
    public void ReadsContentTypeAndBase64()
    {
        var capture = new CameraCapture { DataUrl = "data:image/jpeg;base64,AQID", Width = 640, Height = 480 };

        Assert.That(capture.ContentType, Is.EqualTo("image/jpeg"));
        Assert.That(capture.Base64, Is.EqualTo("AQID"));
        Assert.That(capture.Bytes, Is.EqualTo(new byte[] { 1, 2, 3 }));
        Assert.That((capture.Width, capture.Height), Is.EqualTo((640, 480)));
    }

    [TestCase("data:image/webp;base64,", "image/webp", "")]
    [TestCase("not-a-data-url", "", "")]
    [TestCase("data:;base64,AQID", "", "AQID")]
    [TestCase("", "", "")]
    public void ParsesWhatItCan(string dataUrl, string contentType, string base64)
    {
        var capture = new CameraCapture { DataUrl = dataUrl };

        Assert.That(capture.ContentType, Is.EqualTo(contentType));
        Assert.That(capture.Base64, Is.EqualTo(base64));
    }

    [Test]
    public void Bytes_AreDecodedOnce()
    {
        var capture = new CameraCapture { DataUrl = "data:image/png;base64,AQID" };
        var first = capture.Bytes;

        Assert.That(capture.Bytes, Is.SameAs(first));
    }

    [Test]
    public void Bytes_InvalidBase64_Throws()
    {
        var capture = new CameraCapture { DataUrl = "data:image/png;base64,***" };

        Assert.That(() => capture.Bytes, Throws.InstanceOf<FormatException>());
    }

    [Test]
    public void EmptyImage_HasNoBytes()
    {
        Assert.That(new CameraCapture { DataUrl = "data:image/png;base64," }.Bytes, Is.Empty);
    }

    [Test]
    public void Signature_ParsesLikeCamera()
    {
        var signature = new SignatureCapture { DataUrl = "data:image/png;base64,AQID", Strokes = 4 };

        var first = signature.Bytes;

        Assert.That(signature.Bytes, Is.SameAs(first));
        Assert.That(signature.Strokes, Is.EqualTo(4));
        Assert.That(new SignatureCapture { DataUrl = "data:;base64,AQID" }.ContentType, Is.Empty);
    }

    [Test]
    public void DeviceAndError_AreValueRecords()
    {
        var device = new CameraDevice("id", "Front");
        var error = new CameraError("NotAllowedError", "x");

        Assert.That(new CameraDevice("id", "Front"), Is.EqualTo(device));
        Assert.That(new CameraDevice("id", null), Is.Not.EqualTo(new CameraDevice("id", "")));
        Assert.That(new CameraError("NotAllowedError", "x"), Is.EqualTo(error));
    }
}
