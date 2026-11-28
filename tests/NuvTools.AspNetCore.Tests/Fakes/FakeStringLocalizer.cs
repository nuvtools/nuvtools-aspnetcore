using Microsoft.Extensions.Localization;

namespace NuvTools.AspNetCore.Tests.Fakes;

/// <summary>An in-memory <see cref="IStringLocalizer"/>; formatting uses the current culture.</summary>
public class FakeStringLocalizer(IDictionary<string, string> values) : IStringLocalizer
{
    public LocalizedString this[string name] =>
        values.TryGetValue(name, out var value)
            ? new LocalizedString(name, value, false)
            : new LocalizedString(name, name, true);

    public LocalizedString this[string name, params object[] arguments] =>
        values.TryGetValue(name, out var value)
            ? new LocalizedString(name, string.Format(value, arguments), false)
            : new LocalizedString(name, name, true);

    public IEnumerable<LocalizedString> GetAllStrings(bool includeParentCultures) =>
        values.Select(v => new LocalizedString(v.Key, v.Value, false));
}

/// <summary>Builds a <see cref="FakeStringLocalizer"/> per resource type from a fixed table.</summary>
public sealed class FakeStringLocalizerFactory(IDictionary<Type, IDictionary<string, string>> resources) : IStringLocalizerFactory
{
    public List<Type> Created { get; } = [];

    public IStringLocalizer Create(Type resourceSource)
    {
        Created.Add(resourceSource);
        return new FakeStringLocalizer(resources.TryGetValue(resourceSource, out var values)
            ? values
            : new Dictionary<string, string>());
    }

    public IStringLocalizer Create(string baseName, string location) =>
        throw new NotSupportedException();
}
