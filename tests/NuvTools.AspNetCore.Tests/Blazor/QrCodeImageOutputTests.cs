using System.Text.RegularExpressions;
using NuvTools.AspNetCore.Blazor.Components;
using NuvTools.AspNetCore.Blazor.Components.QrCode;
using ZXing;
using ZXing.Common;
using ZXing.QrCode;

namespace NuvTools.AspNetCore.Tests.Blazor;

/// <summary>What <see cref="QrCodeImage"/> writes, read back from the SVG and the PNG themselves.</summary>
[TestFixture]
public partial class QrCodeImageOutputTests
{
    private const string Url = "https://example.com/pair#code=123456";

    [GeneratedRegex(@"M(\d+),(\d+)h(\d+)v1h-(\d+)z")]
    private static partial Regex Run();

    /// <summary>The dark modules the SVG path draws, as [row, column] in viewBox units.</summary>
    private static bool[,] SvgModules(string svg, int full)
    {
        var modules = new bool[full, full];
        var path = Regex.Match(svg, "d=\"([^\"]*)\"").Groups[1].Value;

        foreach (Match run in Run().Matches(path))
        {
            int x = int.Parse(run.Groups[1].Value), y = int.Parse(run.Groups[2].Value), length = int.Parse(run.Groups[3].Value);
            Assert.That(run.Groups[4].Value, Is.EqualTo(run.Groups[3].Value), "a run closes on itself");
            for (var i = 0; i < length; i++) modules[y, x + i] = true;
        }

        return modules;
    }

    [TestCase(true)]
    [TestCase(false)]
    public void Svg_DrawsExactlyTheEncodedModules(bool quietZone)
    {
        var modules = QrEncoder.Encode(Url, QrCodeErrorCorrection.Medium);
        var size = modules.GetLength(0);
        var border = quietZone ? 4 : 0;

        var drawn = SvgModules(QrCodeImage.ToSvg(Url, quietZone: quietZone), size + border * 2);

        for (var y = 0; y < size + border * 2; y++)
            for (var x = 0; x < size + border * 2; x++)
            {
                var inside = y >= border && y < size + border && x >= border && x < size + border;
                Assert.That(drawn[y, x], Is.EqualTo(inside && modules[y - border, x - border]), $"({y},{x})");
            }
    }

    [Test]
    public void Svg_RunsAreMaximal()
    {
        var path = Regex.Match(QrCodeImage.ToSvg(Url), "d=\"([^\"]*)\"").Groups[1].Value;
        var runs = Run().Matches(path).Select(m => (X: int.Parse(m.Groups[1].Value), Y: int.Parse(m.Groups[2].Value), L: int.Parse(m.Groups[3].Value))).ToList();

        // No run ends where the next one on the same row starts.
        foreach (var pair in runs.Zip(runs.Skip(1)))
            if (pair.First.Y == pair.Second.Y)
                Assert.That(pair.First.X + pair.First.L, Is.LessThan(pair.Second.X));
    }

    [Test]
    public void Svg_WithoutQuietZone_IsTheSymbolSize()
    {
        var svg = QrCodeImage.ToSvg("1", QrCodeErrorCorrection.Low, quietZone: false);

        Assert.That(svg, Does.Contain("viewBox=\"0 0 21 21\""));
        Assert.That(svg, Does.Contain("<rect width=\"21\" height=\"21\""));
    }

    [Test]
    public void Svg_IsResponsive_AndCrisp()
    {
        var svg = QrCodeImage.ToSvg(Url);

        Assert.That(svg, Does.Contain("width=\"100%\" height=\"100%\""));
        Assert.That(svg, Does.Contain("shape-rendering=\"crispEdges\""));
        Assert.That(svg, Does.Contain("xmlns=\"http://www.w3.org/2000/svg\""));
        Assert.That(svg, Does.EndWith("</svg>"));
    }

    [Test]
    public void Svg_UsesBothColours()
    {
        var svg = QrCodeImage.ToSvg(Url, darkColor: "#0a0B0c", lightColor: "#FAFBFC");

        Assert.That(svg, Does.Contain("<rect width=\"37\" height=\"37\" fill=\"#FAFBFC\"/>"));
        Assert.That(svg, Does.Contain("fill=\"#0a0B0c\"/></svg>"));
    }

    [Test]
    public void Svg_AcceptsColoursWithAlpha()
    {
        Assert.That(QrCodeImage.ToSvg(Url, lightColor: "#ffffff00"), Does.Contain("fill=\"#ffffff00\""));
    }

    [Test]
    public void Svg_HigherCorrection_IsDenser()
    {
        var low = QrCodeImage.ToSvg(Url, QrCodeErrorCorrection.Low, quietZone: false);
        var high = QrCodeImage.ToSvg(Url, QrCodeErrorCorrection.High, quietZone: false);

        Assert.That(low, Does.Contain("viewBox=\"0 0 29 29\""));
        Assert.That(high, Does.Contain("viewBox=\"0 0 37 37\""));
    }

    [TestCase("#00000")]
    [TestCase("#0000000")]
    [TestCase("000000")]
    [TestCase("#00000g")]
    [TestCase("#000000000")]
    [TestCase("")]
    [TestCase("rgb(0,0,0)")]
    public void BadColour_IsRefused_NamingTheParameter(string colour)
    {
        var dark = Assert.Throws<ArgumentException>(() => QrCodeImage.ToSvg(Url, darkColor: colour));
        var light = Assert.Throws<ArgumentException>(() => QrCodeImage.ToPng(Url, lightColor: colour));

        Assert.That(dark!.ParamName, Is.EqualTo("darkColor"));
        Assert.That(light!.ParamName, Is.EqualTo("lightColor"));
    }

    [Test]
    public void NullValue_IsRefused()
    {
        Assert.Throws<ArgumentNullException>(() => QrCodeImage.ToSvg(null!));
        Assert.Throws<ArgumentNullException>(() => QrCodeImage.ToPng(null!));
    }

    [TestCase(-1)]
    [TestCase(0)]
    public void Png_PixelsPerModuleBelowOne_IsRefused(int pixels)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => QrCodeImage.ToPng(Url, pixelsPerModule: pixels));
    }

    [Test]
    public void Png_IsValid_AndScans()
    {
        var png = QrCodeImage.ToPng(Url, pixelsPerModule: 3);

        Assert.That(Scan(png), Is.EqualTo(Url));
    }

    [TestCase(1)]
    [TestCase(2)]
    [TestCase(10)]
    public void Png_SizeIsModulesTimesPixels(int pixels)
    {
        var (width, height, _) = PngWriterTests.Decode(QrCodeImage.ToPng(Url, pixelsPerModule: pixels));

        Assert.That(width, Is.EqualTo(37 * pixels));
        Assert.That(height, Is.EqualTo(37 * pixels));
    }

    [Test]
    public void Png_WithoutQuietZone_StartsWithTheFinder()
    {
        var (width, _, rows) = PngWriterTests.Decode(QrCodeImage.ToPng("1", pixelsPerModule: 1, errorCorrection: QrCodeErrorCorrection.Low, quietZone: false));

        Assert.That(width, Is.EqualTo(21));
        Assert.That(rows[0][0..4], Is.EqualTo(new byte[] { 0, 0, 0, 255 }), "top-left is the finder's dark ring");
    }

    [Test]
    public void Png_MatchesTheModules_PixelForPixel()
    {
        const int scale = 2, border = 4;
        var modules = QrEncoder.Encode(Url, QrCodeErrorCorrection.Quartile);
        var size = modules.GetLength(0);

        var (width, _, rows) = PngWriterTests.Decode(QrCodeImage.ToPng(Url, scale, QrCodeErrorCorrection.Quartile, "#102030", "#f0e0d0"));

        for (var y = 0; y < width; y++)
            for (var x = 0; x < width; x++)
            {
                int row = y / scale - border, column = x / scale - border;
                var dark = row >= 0 && row < size && column >= 0 && column < size && modules[row, column];
                var expected = dark ? new byte[] { 0x10, 0x20, 0x30, 255 } : new byte[] { 0xf0, 0xe0, 0xd0, 255 };
                Assert.That(rows[y][(x * 4)..(x * 4 + 4)], Is.EqualTo(expected), $"({x},{y})");
            }
    }

    [Test]
    public void Png_KeepsTheAlphaChannel()
    {
        var (_, _, rows) = PngWriterTests.Decode(QrCodeImage.ToPng(Url, 1, lightColor: "#ffffff00", darkColor: "#00000080"));

        Assert.That(rows[0][0..4], Is.EqualTo(new byte[] { 255, 255, 255, 0 }), "quiet zone");
        Assert.That(rows[4][16..20], Is.EqualTo(new byte[] { 0, 0, 0, 0x80 }), "finder corner");
    }

    [Test]
    public void Png_AndSvg_EncodeTheSameSymbol()
    {
        var svgModules = SvgModules(QrCodeImage.ToSvg(Url, quietZone: false), 29);
        var (_, _, rows) = PngWriterTests.Decode(QrCodeImage.ToPng(Url, 1, quietZone: false));

        for (var y = 0; y < 29; y++)
            for (var x = 0; x < 29; x++)
                Assert.That(rows[y][x * 4] == 0, Is.EqualTo(svgModules[y, x]), $"({x},{y})");
    }

    private static string? Scan(byte[] png)
    {
        var (width, height, rows) = PngWriterTests.Decode(png);
        var gray = new byte[width * height];
        for (var y = 0; y < height; y++)
            for (var x = 0; x < width; x++)
                gray[y * width + x] = rows[y][x * 4];

        var bitmap = new BinaryBitmap(new HybridBinarizer(new RGBLuminanceSource(gray, width, height, RGBLuminanceSource.BitmapFormat.Gray8)));
        var hints = new Dictionary<DecodeHintType, object> { [DecodeHintType.PURE_BARCODE] = true, [DecodeHintType.CHARACTER_SET] = "UTF-8" };
        return new QRCodeReader().decode(bitmap, hints)?.Text;
    }
}
