using NuvTools.AspNetCore.Blazor.Components;

namespace NuvTools.AspNetCore.Tests.Blazor;

public class SignatureCaptureTests
{
    private static readonly byte[] Png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 1, 2, 3];

    [Test]
    public void Reads_the_content_type_and_base64_from_the_data_url()
    {
        var capture = new SignatureCapture { DataUrl = "data:image/png;base64," + Convert.ToBase64String(Png), Width = 600, Height = 200, Strokes = 3 };

        Assert.That(capture.ContentType, Is.EqualTo("image/png"));
        Assert.That(capture.Base64, Is.EqualTo(Convert.ToBase64String(Png)));
        Assert.That(capture.Bytes, Is.EqualTo(Png));
    }

    [Test]
    public void A_malformed_data_url_gives_empty_parts()
    {
        var capture = new SignatureCapture { DataUrl = "not-a-data-url" };

        Assert.That(capture.ContentType, Is.Empty);
        Assert.That(capture.Base64, Is.Empty);
    }
}
