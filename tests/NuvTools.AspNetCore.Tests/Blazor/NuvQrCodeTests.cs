using System.Reflection;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using NuvTools.AspNetCore.Blazor.Components;
using NuvTools.AspNetCore.Tests.Fakes;

namespace NuvTools.AspNetCore.Tests.Blazor;

[TestFixture]
public class NuvQrCodeTests
{
    private const string Url = "https://example.com/pair#code=123456";

    private static Task<string> RenderAsync(params (string Name, object? Value)[] parameters) =>
        StaticHtml.RenderAsync<NuvQrCode>(parameters.ToDictionary(p => p.Name, p => p.Value));

    [Test]
    public async Task Renders_TheSameSvgAsQrCodeImage()
    {
        var html = await RenderAsync(("Value", Url));

        Assert.That(html, Does.Contain(QrCodeImage.ToSvg(Url)));
    }

    [Test]
    public async Task Container_HasDefaultSize_AndIsAnImage()
    {
        var html = await RenderAsync(("Value", Url));

        Assert.That(html, Does.StartWith("<div"));
        Assert.That(html, Does.Contain("width:220px;height:220px;"));
        Assert.That(html, Does.Contain("role=\"img\""));
    }

    [Test]
    public async Task Container_TakesSizeClassStyleAndLabel()
    {
        var html = await RenderAsync(("Value", Url), ("Size", 96), ("Class", "qr"), ("Style", "margin:4px"), ("AriaLabel", "Scan to pair"));

        Assert.That(html, Does.Contain("class=\"qr\""));
        Assert.That(html, Does.Contain("width:96px;height:96px;margin:4px"));
        Assert.That(html, Does.Contain("aria-label=\"Scan to pair\""));
    }

    [Test]
    public async Task UnmatchedAttributes_GoToTheContainer()
    {
        var html = await RenderAsync(("Value", Url), ("data-test", "qr-1"), ("title", "Pairing"));

        Assert.That(html, Does.Contain("data-test=\"qr-1\""));
        Assert.That(html, Does.Contain("title=\"Pairing\""));
    }

    [Test]
    public async Task AriaLabel_IsEncoded()
    {
        var html = await RenderAsync(("Value", Url), ("AriaLabel", "\"><script>"));

        Assert.That(html, Does.Not.Contain("<script>"));
    }

    [TestCase(null)]
    [TestCase("")]
    public async Task EmptyValue_DrawsNothing(string? value)
    {
        var html = await RenderAsync(("Value", value));

        Assert.That(html, Does.Not.Contain("<svg"));
        Assert.That(html, Does.StartWith("<div"));
    }

    [Test]
    public async Task Parameters_ReachTheSvg()
    {
        var html = await RenderAsync(("Value", Url), ("ErrorCorrection", QrCodeErrorCorrection.High),
            ("DarkColor", "#123456"), ("LightColor", "#fedcba"), ("QuietZone", false));

        Assert.That(html, Does.Contain(QrCodeImage.ToSvg(Url, QrCodeErrorCorrection.High, "#123456", "#fedcba", quietZone: false)));
    }

    [Test]
    public void BadColour_IsRefused()
    {
        Assert.That(async () => await RenderAsync(("Value", Url), ("DarkColor", "red")), Throws.ArgumentException);
    }

    [Test]
    public async Task Rerender_WithSameParameters_KeepsTheSvg_AndANewValueReplacesIt()
    {
        await using var services = new ServiceCollection().BuildServiceProvider();
        using var renderer = new TestRenderer(services);
        var parameters = new Dictionary<string, object?> { ["Value"] = "one" };
        var qr = await renderer.RenderAsync<NuvQrCode>(parameters);
        var svgField = typeof(NuvQrCode).GetField("_svg", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var first = svgField.GetValue(qr);

        await renderer.Dispatcher.InvokeAsync(() => qr.SetParametersAsync(ParameterView.FromDictionary(new Dictionary<string, object?> { ["Value"] = "one", ["Size"] = 50 })));
        Assert.That(svgField.GetValue(qr), Is.SameAs(first), "a size change does not re-encode");

        await renderer.Dispatcher.InvokeAsync(() => qr.SetParametersAsync(ParameterView.FromDictionary(new Dictionary<string, object?> { ["Value"] = "two" })));
        Assert.That(svgField.GetValue(qr), Is.EqualTo(QrCodeImage.ToSvg("two")));

        await renderer.Dispatcher.InvokeAsync(() => qr.SetParametersAsync(ParameterView.FromDictionary(new Dictionary<string, object?> { ["Value"] = null })));
        Assert.That(svgField.GetValue(qr), Is.Null);
    }
}

[TestFixture]
public class NuvTextDiffTests
{
    private static Task<string> RenderAsync(params (string Name, object? Value)[] parameters) =>
        StaticHtml.RenderAsync<NuvTextDiff>(parameters.ToDictionary(p => p.Name, p => p.Value));

    private static int Count(string html, string fragment)
    {
        var count = 0;
        for (var at = html.IndexOf(fragment, StringComparison.Ordinal); at >= 0; at = html.IndexOf(fragment, at + 1, StringComparison.Ordinal))
            count++;
        return count;
    }

    [Test]
    public async Task OneRowPerDiffRow_ClassedByKind()
    {
        var html = await RenderAsync(("OldText", "a\nb\nc\nd"), ("NewText", "a\nB\nd\ne"));

        Assert.That(Count(html, "<tr"), Is.EqualTo(TextDiff.Compare("a\nb\nc\nd", "a\nB\nd\ne").Count));
        Assert.That(html, Does.Contain("nuv-diff-unchanged"));
        Assert.That(html, Does.Contain("nuv-diff-modified"));
        Assert.That(html, Does.Contain("nuv-diff-removed"));
        Assert.That(html, Does.Contain("nuv-diff-added"));
    }

    [Test]
    public async Task Container_TakesClassStyleAndAttributes()
    {
        var html = await RenderAsync(("OldText", "a"), ("NewText", "a"), ("Class", "audit"), ("Style", "max-height:10px"), ("data-id", "7"));

        Assert.That(html, Does.Contain("class=\"nuv-text-diff audit\""));
        Assert.That(html, Does.Contain("style=\"max-height:10px\""));
        Assert.That(html, Does.Contain("data-id=\"7\""));
    }

    [Test]
    public async Task AddedLine_LeavesTheOldSideEmpty()
    {
        var html = await RenderAsync(("OldText", null), ("NewText", "new line"));

        Assert.That(html, Does.Contain("nuv-diff-old nuv-diff-empty"));
        Assert.That(html, Does.Not.Contain("nuv-diff-new nuv-diff-empty"));
        Assert.That(html, Does.Contain("new line"));
    }

    [Test]
    public async Task RemovedLine_LeavesTheNewSideEmpty()
    {
        var html = await RenderAsync(("OldText", "gone"), ("NewText", null));

        Assert.That(html, Does.Contain("nuv-diff-new nuv-diff-empty"));
        Assert.That(html, Does.Not.Contain("nuv-diff-old nuv-diff-empty"));
    }

    [Test]
    public async Task ModifiedLine_MarksOnlyTheChangedPart()
    {
        var html = await RenderAsync(("OldText", "Name: Ana"), ("NewText", "Name: Ana Maria"));

        Assert.That(html, Does.Contain("Name: Ana<span class=\"nuv-diff-change\"> Maria</span>"));
    }

    [Test]
    public async Task LineNumbers_AreShown()
    {
        var html = await RenderAsync(("OldText", "a\nb"), ("NewText", "a\nb"));

        Assert.That(html, Does.Contain("<td class=\"nuv-diff-number\">1</td>"));
        Assert.That(html, Does.Contain("<td class=\"nuv-diff-number\">2</td>"));
    }

    [Test]
    public async Task Text_IsEncoded_NotRenderedAsMarkup()
    {
        var html = await RenderAsync(("OldText", "<b>old</b>"), ("NewText", "<script>alert(1)</script>"));

        Assert.That(html, Does.Not.Contain("<script>"));
        Assert.That(html, Does.Not.Contain("<b>"));
        // The lines pair as modified, so the shared "<" sits outside the change span.
        Assert.That(html, Does.Contain("&lt;<span class=\"nuv-diff-change\">script&gt;alert(1)&lt;/script</span>&gt;"));
    }

    [Test]
    public async Task NoText_RendersAnEmptyTable()
    {
        var html = await RenderAsync();

        Assert.That(html, Does.Contain("<table>"));
        Assert.That(html, Does.Not.Contain("<tr"));
    }
}
