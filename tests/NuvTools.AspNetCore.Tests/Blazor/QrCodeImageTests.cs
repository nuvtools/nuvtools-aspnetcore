using NuvTools.AspNetCore.Blazor.Components;
using NuvTools.AspNetCore.Blazor.Components.QrCode;
using ZXing;
using ZXing.Common;
using ZXing.QrCode;

namespace NuvTools.AspNetCore.Tests.Blazor;

public class QrCodeImageTests
{
    private static readonly QrCodeErrorCorrection[] Levels = Enum.GetValues<QrCodeErrorCorrection>();

    /// <summary>
    /// Lengths that land on small, medium and large versions (40-L holds 2953 bytes, 40-H 1273), with
    /// ASCII and multi-byte UTF-8.
    /// </summary>
    private static IEnumerable<TestCaseData> Texts()
    {
        foreach (var level in Levels)
        {
            yield return new TestCaseData("1", level);
            yield return new TestCaseData("https://uat-app.clinuv.com.br/kiosk#pair=123456", level);
            yield return new TestCaseData("Anamnese: ação, coração, João — ✓", level);

            foreach (var length in new[] { 17, 100, 271, 500, 858, 1273 })
                yield return new TestCaseData(Text(length), level);
        }

        yield return new TestCaseData(Text(2953), QrCodeErrorCorrection.Low);
    }

    [TestCaseSource(nameof(Texts))]
    public void An_independent_decoder_reads_back_the_text(string text, QrCodeErrorCorrection level)
    {
        Assert.That(Decode(QrEncoder.Encode(text, level)), Is.EqualTo(text));
    }

    [Test]
    public void Every_mask_decodes([Range(0, 7)] int mask)
    {
        const string text = "Every mask must produce a readable symbol: 0123456789";

        foreach (var level in Levels)
            Assert.That(Decode(QrEncoder.Encode(text, level, mask)), Is.EqualTo(text), $"{level}");
    }

    [Test]
    public void The_smallest_version_that_fits_is_used()
    {
        Assert.That(QrEncoder.Encode(Text(17), QrCodeErrorCorrection.Low).GetLength(0), Is.EqualTo(21)); // version 1 holds 17 bytes
        Assert.That(QrEncoder.Encode(Text(18), QrCodeErrorCorrection.Low).GetLength(0), Is.EqualTo(25));
        Assert.That(QrEncoder.Encode(Text(2953), QrCodeErrorCorrection.Low).GetLength(0), Is.EqualTo(177)); // version 40
    }

    [Test]
    public void Text_beyond_version_40_is_refused()
    {
        Assert.Throws<ArgumentException>(() => QrCodeImage.ToSvg(Text(2954), QrCodeErrorCorrection.Low));
    }

    [Test]
    public void The_svg_scales_with_its_container()
    {
        var svg = QrCodeImage.ToSvg("https://example.com/pair#code=123456", darkColor: "#112233");

        Assert.That(svg, Does.StartWith("<svg"));
        Assert.That(svg, Does.Contain("viewBox=\"0 0 37 37\"")); // version 2 (25) + 2 x 4 quiet zone
        Assert.That(svg, Does.Contain("fill=\"#112233\""));
    }

    [Test]
    public void The_png_is_a_png_of_the_expected_size()
    {
        var png = QrCodeImage.ToPng("123456", pixelsPerModule: 4);

        Assert.That(png.Take(8), Is.EqualTo(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }));
        var width = png[16] << 24 | png[17] << 16 | png[18] << 8 | png[19];
        Assert.That(width, Is.EqualTo((21 + 8) * 4));
    }

    [Test]
    public void Bad_input_is_refused()
    {
        Assert.Throws<ArgumentException>(() => QrCodeImage.ToSvg(""));
        Assert.Throws<ArgumentException>(() => QrCodeImage.ToPng("x", darkColor: "black"));
        Assert.Throws<ArgumentException>(() => QrCodeImage.ToSvg("x", lightColor: "#fff\"/><script>"));
        Assert.Throws<ArgumentOutOfRangeException>(() => QrCodeImage.ToPng("x", pixelsPerModule: 0));
    }

    private static string Text(int length) =>
        string.Concat(Enumerable.Range(0, length).Select(i => (char)('a' + i % 26)));

    /// <summary>Draws the modules at 4 px each with a quiet zone and decodes them with ZXing.</summary>
    private static string? Decode(bool[,] modules)
    {
        const int scale = 4, border = 4;
        var size = modules.GetLength(0);
        var pixels = (size + border * 2) * scale;
        var gray = new byte[pixels * pixels];

        for (var y = 0; y < pixels; y++)
            for (var x = 0; x < pixels; x++)
            {
                int row = y / scale - border, column = x / scale - border;
                var dark = row >= 0 && row < size && column >= 0 && column < size && modules[row, column];
                gray[y * pixels + x] = dark ? (byte)0 : (byte)255;
            }

        var bitmap = new BinaryBitmap(new HybridBinarizer(new RGBLuminanceSource(gray, pixels, pixels, RGBLuminanceSource.BitmapFormat.Gray8)));
        var hints = new Dictionary<DecodeHintType, object>
        {
            [DecodeHintType.PURE_BARCODE] = true,
            [DecodeHintType.CHARACTER_SET] = "UTF-8"
        };

        return new QRCodeReader().decode(bitmap, hints)?.Text;
    }
}
