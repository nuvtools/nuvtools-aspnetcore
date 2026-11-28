using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;
using NuvTools.AspNetCore.Localization;
using NuvTools.AspNetCore.Tests.Fakes;

namespace NuvTools.AspNetCore.Tests.Localization;

[TestFixture]
public class LocalizationServiceCollectionExtensionsTests
{
    private sealed class ErrorResources;
    private sealed class MessageResources;
    private sealed class SharedResources;

    private static (ServiceProvider Provider, FakeStringLocalizerFactory Factory) Build(
        IDictionary<string, Type>? named, IEnumerable<Type>? unnamed)
    {
        var factory = new FakeStringLocalizerFactory(new Dictionary<Type, IDictionary<string, string>>
        {
            [typeof(ErrorResources)] = new Dictionary<string, string> { ["Required"] = "Required (errors)", ["Shared"] = "errors" },
            [typeof(MessageResources)] = new Dictionary<string, string> { ["Required"] = "Required (messages)", ["Saved"] = "Saved" },
            [typeof(SharedResources)] = new Dictionary<string, string> { ["Ok"] = "OK", ["Shared"] = "shared" },
        });

        var services = new ServiceCollection();
        services.AddSingleton<IStringLocalizerFactory>(factory);
        services.AddCompositeLocalizer(named, unnamed);
        return (services.BuildServiceProvider(), factory);
    }

    [Test]
    public void AddCompositeLocalizer_ResolvesNamedAndFallbackLocalizers()
    {
        var (provider, _) = Build(
            new Dictionary<string, Type> { ["Errors"] = typeof(ErrorResources), ["Messages"] = typeof(MessageResources) },
            [typeof(SharedResources)]);

        using var scope = provider.CreateScope();
        var localizer = scope.ServiceProvider.GetRequiredService<CompositeLocalizer>();

        Assert.That(localizer["Messages:Required"].Value, Is.EqualTo("Required (messages)"));
        Assert.That(localizer["Errors:Required"].Value, Is.EqualTo("Required (errors)"));
        Assert.That(localizer["Ok"].Value, Is.EqualTo("OK"));
        Assert.That(localizer["Saved"].Value, Is.EqualTo("Saved"));
    }

    [Test]
    public void AddCompositeLocalizer_SearchesNamedBeforeFallback()
    {
        var (provider, _) = Build(
            new Dictionary<string, Type> { ["Errors"] = typeof(ErrorResources) },
            [typeof(SharedResources)]);

        using var scope = provider.CreateScope();

        Assert.That(scope.ServiceProvider.GetRequiredService<CompositeLocalizer>()["Shared"].Value, Is.EqualTo("errors"));
    }

    [Test]
    public void AddCompositeLocalizer_RegistersTypedLocalizers()
    {
        var (provider, _) = Build(
            new Dictionary<string, Type> { ["Errors"] = typeof(ErrorResources) },
            [typeof(SharedResources)]);

        // Injectable as IStringLocalizer<T>, and backed by the factory.
        Assert.That(provider.GetRequiredService<IStringLocalizer<ErrorResources>>()["Required"].Value, Is.EqualTo("Required (errors)"));
        Assert.That(provider.GetRequiredService<IStringLocalizer<SharedResources>>()["Ok"].Value, Is.EqualTo("OK"));
    }

    [Test]
    public void AddCompositeLocalizer_TypeBothNamedAndUnnamed_IsCreatedOnce()
    {
        var (provider, factory) = Build(
            new Dictionary<string, Type> { ["Errors"] = typeof(ErrorResources) },
            [typeof(ErrorResources), typeof(SharedResources), typeof(SharedResources)]);

        using var scope = provider.CreateScope();
        _ = scope.ServiceProvider.GetRequiredService<CompositeLocalizer>();

        Assert.That(factory.Created.Count(t => t == typeof(ErrorResources)), Is.EqualTo(1));
        Assert.That(factory.Created.Count(t => t == typeof(SharedResources)), Is.EqualTo(1));
    }

    [Test]
    public void AddCompositeLocalizer_KeepsExistingTypedLocalizerRegistration()
    {
        var custom = new FakeStringLocalizer(new Dictionary<string, string> { ["Required"] = "custom" });
        var services = new ServiceCollection();
        services.AddSingleton<IStringLocalizerFactory>(new FakeStringLocalizerFactory(new Dictionary<Type, IDictionary<string, string>>()));
        services.AddSingleton<IStringLocalizer<ErrorResources>>(new TypedLocalizer<ErrorResources>(custom));

        services.AddCompositeLocalizer(new Dictionary<string, Type> { ["Errors"] = typeof(ErrorResources) });

        using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();

        Assert.That(services.Count(d => d.ServiceType == typeof(IStringLocalizer<ErrorResources>)), Is.EqualTo(1));
        Assert.That(scope.ServiceProvider.GetRequiredService<CompositeLocalizer>()["Errors:Required"].Value, Is.EqualTo("custom"));
    }

    [Test]
    public void AddCompositeLocalizer_NoTypes_ResolvesEmptyLocalizer()
    {
        var (provider, _) = Build(null, null);

        using var scope = provider.CreateScope();

        Assert.That(scope.ServiceProvider.GetRequiredService<CompositeLocalizer>()["Any"].ResourceNotFound, Is.True);
    }

    [Test]
    public void AddCompositeLocalizer_IsScoped()
    {
        var (provider, _) = Build(null, [typeof(SharedResources)]);

        using var scope1 = provider.CreateScope();
        using var scope2 = provider.CreateScope();

        var a = scope1.ServiceProvider.GetRequiredService<CompositeLocalizer>();
        Assert.That(scope1.ServiceProvider.GetRequiredService<CompositeLocalizer>(), Is.SameAs(a));
        Assert.That(scope2.ServiceProvider.GetRequiredService<CompositeLocalizer>(), Is.Not.SameAs(a));
    }

    private sealed class TypedLocalizer<T>(IStringLocalizer inner) : IStringLocalizer<T>
    {
        public LocalizedString this[string name] => inner[name];
        public LocalizedString this[string name, params object[] arguments] => inner[name, arguments];
        public IEnumerable<LocalizedString> GetAllStrings(bool includeParentCultures) => inner.GetAllStrings(includeParentCultures);
    }
}
