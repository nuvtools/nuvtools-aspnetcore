using NuvTools.AspNetCore.Blazor.Components;

namespace NuvTools.AspNetCore.Tests.Blazor;

public class QrCodeImageTests
{
    [Test]
    public void The_svg_scales_with_its_container()
    {
        var svg = QrCodeImage.ToSvg("https://example.com/pair#code=123456");

        Assert.That(svg, Does.Contain("<svg"));
        Assert.That(svg, Does.Contain("viewBox"));
    }

    [Test]
    public void A_longer_text_or_more_correction_makes_a_denser_code()
    {
        var shortLow = QrCodeImage.ToSvg("abc", QrCodeErrorCorrection.Low);
        var longHigh = QrCodeImage.ToSvg(new string('x', 200), QrCodeErrorCorrection.High);

        Assert.That(longHigh.Length, Is.GreaterThan(shortLow.Length));
    }

    [Test]
    public void The_png_is_a_png()
    {
        var png = QrCodeImage.ToPng("123456", pixelsPerModule: 4, darkColor: "#112233");

        Assert.That(png.Take(8), Is.EqualTo(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }));
    }

    [Test]
    public void Bad_input_is_refused()
    {
        Assert.Throws<ArgumentException>(() => QrCodeImage.ToSvg(""));
        Assert.Throws<ArgumentException>(() => QrCodeImage.ToPng("x", darkColor: "black"));
        Assert.Throws<ArgumentOutOfRangeException>(() => QrCodeImage.ToPng("x", pixelsPerModule: 0));
    }
}
