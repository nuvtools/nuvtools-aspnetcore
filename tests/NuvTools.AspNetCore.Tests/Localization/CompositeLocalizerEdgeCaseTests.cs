using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Logging;
using NuvTools.AspNetCore.Localization;
using NuvTools.AspNetCore.Tests.Fakes;

namespace NuvTools.AspNetCore.Tests.Localization;

[TestFixture]
public class CompositeLocalizerEdgeCaseTests
{
    private CapturingLogger<CompositeLocalizer> _logger = null!;

    [SetUp]
    public void SetUp() => _logger = new CapturingLogger<CompositeLocalizer>();

    private CompositeLocalizer Create(params (string Name, Dictionary<string, string> Values)[] localizers) =>
        new(localizers.ToDictionary(l => l.Name, l => (IStringLocalizer)new FakeStringLocalizer(l.Values)), _logger);

    [Test]
    public void MissingKey_LogsAWarningWithTheKey()
    {
        var localizer = Create(("A", new() { ["x"] = "X" }));

        _ = localizer["Nope"];

        var entry = _logger.Entries.Single();
        Assert.That(entry.Level, Is.EqualTo(LogLevel.Warning));
        Assert.That(entry.Message, Does.Contain("Nope"));
    }

    [Test]
    public void FoundKey_LogsNothing()
    {
        var localizer = Create(("A", new() { ["x"] = "X" }));

        _ = localizer["x"];
        _ = localizer["A:x"];
        _ = localizer["x", 1];
        localizer.TryGetValue("x", out _);

        Assert.That(_logger.Entries, Is.Empty);
    }

    [Test]
    public void MissingKey_WithArguments_Logs()
    {
        var localizer = Create(("A", new() { ["x"] = "X" }));

        var result = localizer["Missing {0}", 5];

        Assert.That(result.ResourceNotFound, Is.True);
        Assert.That(result.Value, Is.EqualTo("Missing {0}"), "the key comes back unformatted");
        Assert.That(_logger.Entries, Has.Count.EqualTo(1));
    }

    [Test]
    public void TryGetValue_Missing_Logs()
    {
        var localizer = Create(("A", new() { ["x"] = "X" }));

        localizer.TryGetValue("A:Nope", out _);

        Assert.That(_logger.Entries.Single().Message, Does.Contain("A:Nope"));
    }

    [Test]
    public void NoLogger_MissingKey_DoesNotThrow()
    {
        var localizer = new CompositeLocalizer(new Dictionary<string, IStringLocalizer>());

        Assert.That(() => localizer["Nope"], Throws.Nothing);
        Assert.That(localizer.TryGetValue("Nope", out var value), Is.False);
        Assert.That(value, Is.EqualTo("Nope"));
    }

    [Test]
    public void OnlyTheFirstColon_SeparatesThePrefix()
    {
        var localizer = Create(("Errors", new() { ["Field:Required"] = "Required!" }));

        Assert.That(localizer["Errors:Field:Required"].Value, Is.EqualTo("Required!"));
    }

    [Test]
    public void EmptyPrefix_IsNotALocalizerName()
    {
        var localizer = Create(("A", new() { [":x"] = "colon key" }));

        Assert.That(localizer[":x"].Value, Is.EqualTo("colon key"));
    }

    [Test]
    public void PrefixedResult_KeepsTheUnprefixedName()
    {
        var localizer = Create(("Errors", new() { ["Required"] = "Required!" }));

        Assert.That(localizer["Errors:Required"].Name, Is.EqualTo("Required"));
    }

    [Test]
    public void PrefixIsCaseSensitive()
    {
        var localizer = Create(("Errors", new() { ["Required"] = "Required!" }));

        Assert.That(localizer["errors:Required"].ResourceNotFound, Is.True);
    }

    [Test]
    public void UnprefixedSearch_FollowsRegistrationOrder()
    {
        var first = Create(("A", new() { ["k"] = "from A" }), ("B", new() { ["k"] = "from B" }));
        var second = Create(("B", new() { ["k"] = "from B" }), ("A", new() { ["k"] = "from A" }));

        Assert.That(first["k"].Value, Is.EqualTo("from A"));
        Assert.That(second["k"].Value, Is.EqualTo("from B"));
    }

    [Test]
    public void PrefixedKeyMissing_DoesNotFallBackToTheBareKey()
    {
        // "k" is missing in A; the fallback looks for the full key "A:k" (not "k") in every localizer.
        var localizer = Create(("A", new()), ("B", new() { ["k"] = "bare key in B" }));

        Assert.That(localizer["A:k"].ResourceNotFound, Is.True);
    }

    [Test]
    public void WithArguments_PrefixedFormats_WithTheNamedLocalizer()
    {
        var localizer = Create(("A", new() { ["Hello"] = "Hello, {0} and {1}" }));

        Assert.That(localizer["A:Hello", "Ana", "Bia"].Value, Is.EqualTo("Hello, Ana and Bia"));
    }

    [Test]
    public void TryGetValue_NoArguments_ReturnsTheRawValue()
    {
        var localizer = Create(("A", new() { ["Template"] = "{0} items" }));

        Assert.That(localizer.TryGetValue("Template", out var value), Is.True);
        Assert.That(value, Is.EqualTo("{0} items"));
    }

    [Test]
    public void EmptyKey_IsNotFound()
    {
        var localizer = Create(("A", new() { ["x"] = "X" }));

        Assert.That(localizer[""].ResourceNotFound, Is.True);
    }
}

[TestFixture]
public class LocalizationRegistrationEdgeCaseTests
{
    private sealed class ErrorResources;
    private sealed class SharedResources;

    private static IServiceCollection Services(FakeStringLocalizerFactory? factory = null)
    {
        var services = new ServiceCollection();
        services.AddSingleton<IStringLocalizerFactory>(factory ?? new FakeStringLocalizerFactory(new Dictionary<Type, IDictionary<string, string>>
        {
            [typeof(ErrorResources)] = new Dictionary<string, string> { ["Required"] = "Required!" },
            [typeof(SharedResources)] = new Dictionary<string, string> { ["Ok"] = "OK" },
        }));
        return services;
    }

    [Test]
    public void ReturnsTheSameCollection()
    {
        var services = Services();

        Assert.That(services.AddCompositeLocalizer(), Is.SameAs(services));
    }

    [Test]
    public void TwoNames_ForOneType_BothWork()
    {
        var services = Services();
        services.AddCompositeLocalizer(new Dictionary<string, Type> { ["Errors"] = typeof(ErrorResources), ["Validation"] = typeof(ErrorResources) });

        using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();
        var localizer = scope.ServiceProvider.GetRequiredService<CompositeLocalizer>();

        Assert.That(localizer["Errors:Required"].Value, Is.EqualTo("Required!"));
        Assert.That(localizer["Validation:Required"].Value, Is.EqualTo("Required!"));
        Assert.That(services.Count(d => d.ServiceType == typeof(IStringLocalizer<ErrorResources>)), Is.EqualTo(1));
    }

    [Test]
    public void TypedLocalizers_AreTransient()
    {
        var services = Services();
        services.AddCompositeLocalizer(unnamedResourceTypes: [typeof(SharedResources)]);

        Assert.That(services.Single(d => d.ServiceType == typeof(IStringLocalizer<SharedResources>)).Lifetime, Is.EqualTo(ServiceLifetime.Transient));
    }

    [Test]
    public void FallbackLocalizers_CannotBeTargetedByPrefix()
    {
        var services = Services();
        services.AddCompositeLocalizer(unnamedResourceTypes: [typeof(SharedResources)]);

        using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();
        var localizer = scope.ServiceProvider.GetRequiredService<CompositeLocalizer>();

        Assert.That(localizer["Ok"].Value, Is.EqualTo("OK"));
        Assert.That(localizer["SharedResources:Ok"].ResourceNotFound, Is.True);
    }

    [Test]
    public void LoggerInTheContainer_IsUsed()
    {
        var logger = new CapturingLogger<CompositeLocalizer>();
        var services = Services();
        services.AddSingleton<ILogger<CompositeLocalizer>>(logger);
        services.AddCompositeLocalizer(unnamedResourceTypes: [typeof(SharedResources)]);

        using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();
        _ = scope.ServiceProvider.GetRequiredService<CompositeLocalizer>()["Missing"];

        Assert.That(logger.Entries.Single().Message, Does.Contain("Missing"));
    }

    [Test]
    public void CalledTwice_DoesNotDuplicateTypedLocalizers()
    {
        var services = Services();
        services.AddCompositeLocalizer(unnamedResourceTypes: [typeof(SharedResources)]);
        services.AddCompositeLocalizer(unnamedResourceTypes: [typeof(SharedResources)]);

        Assert.That(services.Count(d => d.ServiceType == typeof(IStringLocalizer<SharedResources>)), Is.EqualTo(1));
    }

    [Test]
    public void FactoryMissing_FailsWhenResolved()
    {
        var services = new ServiceCollection();
        services.AddCompositeLocalizer(unnamedResourceTypes: [typeof(SharedResources)]);

        using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();

        Assert.That(() => scope.ServiceProvider.GetRequiredService<CompositeLocalizer>(), Throws.InvalidOperationException);
    }
}
