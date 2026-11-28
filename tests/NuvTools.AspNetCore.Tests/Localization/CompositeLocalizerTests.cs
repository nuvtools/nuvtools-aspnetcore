using Microsoft.Extensions.Localization;
using NuvTools.AspNetCore.Localization;
using NuvTools.AspNetCore.Tests.Fakes;

namespace NuvTools.AspNetCore.Tests.Localization;

[TestFixture]
public class CompositeLocalizerTests
{
    private static CompositeLocalizer Create() => new(new Dictionary<string, IStringLocalizer>
    {
        ["Errors"] = new FakeStringLocalizer(new Dictionary<string, string>
        {
            ["Required"] = "Field is required",
            ["Shared"] = "From errors",
            ["MaxLength"] = "At most {0} characters",
        }),
        ["Messages"] = new FakeStringLocalizer(new Dictionary<string, string>
        {
            ["Saved"] = "Saved",
            ["Shared"] = "From messages",
            ["Errors:Literal"] = "Key with a colon",
        }),
    });

    [Test]
    public void Indexer_PrefixedKey_UsesNamedLocalizer()
    {
        var localizer = Create();

        Assert.That(localizer["Messages:Shared"].Value, Is.EqualTo("From messages"));
        Assert.That(localizer["Errors:Shared"].Value, Is.EqualTo("From errors"));
    }

    [Test]
    public void Indexer_UnprefixedKey_SearchesAllLocalizers()
    {
        var localizer = Create();

        var result = localizer["Saved"];

        Assert.That(result.Value, Is.EqualTo("Saved"));
        Assert.That(result.ResourceNotFound, Is.False);
    }

    [Test]
    public void Indexer_UnknownPrefix_FallsBackToFullKey()
    {
        var localizer = Create();

        Assert.That(localizer["Unknown:Saved"].ResourceNotFound, Is.True);
    }

    [Test]
    public void Indexer_PrefixedKeyMissingInNamedLocalizer_FallsBackToFullKeySearch()
    {
        var localizer = Create();

        // "Literal" is not in Errors, but the full key "Errors:Literal" is in Messages.
        Assert.That(localizer["Errors:Literal"].Value, Is.EqualTo("Key with a colon"));
    }

    [Test]
    public void Indexer_MissingKey_ReturnsKeyAsNotFound()
    {
        var localizer = Create();

        var result = localizer["Nope"];

        Assert.That(result.Name, Is.EqualTo("Nope"));
        Assert.That(result.Value, Is.EqualTo("Nope"));
        Assert.That(result.ResourceNotFound, Is.True);
    }

    [Test]
    public void Indexer_WithArguments_FormatsValue()
    {
        var localizer = Create();

        Assert.That(localizer["Errors:MaxLength", 10].Value, Is.EqualTo("At most 10 characters"));
        Assert.That(localizer["MaxLength", 5].Value, Is.EqualTo("At most 5 characters"));
    }

    [Test]
    public void TryGetValue_Found_ReturnsTrueAndValue()
    {
        var localizer = Create();

        var found = localizer.TryGetValue("Errors:Required", out var value);

        Assert.That(found, Is.True);
        Assert.That(value, Is.EqualTo("Field is required"));
    }

    [Test]
    public void TryGetValue_Missing_ReturnsFalseAndKey()
    {
        var localizer = Create();

        var found = localizer.TryGetValue("Errors:Nope", out var value);

        Assert.That(found, Is.False);
        Assert.That(value, Is.EqualTo("Errors:Nope"));
    }

    [Test]
    public void TryGetValue_WithArguments_FormatsValue()
    {
        var localizer = Create();

        localizer.TryGetValue("Errors:MaxLength", out var value, 3);

        Assert.That(value, Is.EqualTo("At most 3 characters"));
    }

    [Test]
    public void Indexer_NoLocalizers_ReturnsKey()
    {
        var localizer = new CompositeLocalizer([]);

        Assert.That(localizer["Anything"].ResourceNotFound, Is.True);
    }
}
