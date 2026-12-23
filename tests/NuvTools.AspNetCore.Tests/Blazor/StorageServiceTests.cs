using Microsoft.JSInterop;
using NuvTools.AspNetCore.Blazor.JSInterop;
using NuvTools.AspNetCore.Tests.Fakes;

namespace NuvTools.AspNetCore.Tests.Blazor;

/// <summary>
/// LocalStorageService and SessionStorageService are the same code over a different browser
/// object, so every test runs for both.
/// </summary>
[TestFixture("localStorage")]
[TestFixture("sessionStorage")]
public class StorageServiceTests(string storage)
{
    private sealed record Person(string Name, int Age);

    private interface IStorage
    {
        ValueTask<T?> GetItemAsync<T>(string key);
        ValueTask<string?> GetItemAsStringAsync(string key);
        ValueTask SetItemAsync<T>(string key, T value);
        ValueTask SetItemAsStringAsync(string key, string value);
        ValueTask RemoveItemAsync(string key);
        ValueTask ClearAsync();
        ValueTask<int> LengthAsync();
        ValueTask<string?> KeyAsync(int index);
        ValueTask<bool> ContainKeyAsync(string key);
    }

    private sealed class Local(LocalStorageService s) : IStorage
    {
        public ValueTask<T?> GetItemAsync<T>(string key) => s.GetItemAsync<T>(key);
        public ValueTask<string?> GetItemAsStringAsync(string key) => s.GetItemAsStringAsync(key);
        public ValueTask SetItemAsync<T>(string key, T value) => s.SetItemAsync(key, value);
        public ValueTask SetItemAsStringAsync(string key, string value) => s.SetItemAsStringAsync(key, value);
        public ValueTask RemoveItemAsync(string key) => s.RemoveItemAsync(key);
        public ValueTask ClearAsync() => s.ClearAsync();
        public ValueTask<int> LengthAsync() => s.LengthAsync();
        public ValueTask<string?> KeyAsync(int index) => s.KeyAsync(index);
        public ValueTask<bool> ContainKeyAsync(string key) => s.ContainKeyAsync(key);
    }

    private sealed class Session(SessionStorageService s) : IStorage
    {
        public ValueTask<T?> GetItemAsync<T>(string key) => s.GetItemAsync<T>(key);
        public ValueTask<string?> GetItemAsStringAsync(string key) => s.GetItemAsStringAsync(key);
        public ValueTask SetItemAsync<T>(string key, T value) => s.SetItemAsync(key, value);
        public ValueTask SetItemAsStringAsync(string key, string value) => s.SetItemAsStringAsync(key, value);
        public ValueTask RemoveItemAsync(string key) => s.RemoveItemAsync(key);
        public ValueTask ClearAsync() => s.ClearAsync();
        public ValueTask<int> LengthAsync() => s.LengthAsync();
        public ValueTask<string?> KeyAsync(int index) => s.KeyAsync(index);
        public ValueTask<bool> ContainKeyAsync(string key) => s.ContainKeyAsync(key);
    }

    private FakeJSRuntime _js = null!;
    private IStorage _storage = null!;

    [SetUp]
    public void SetUp()
    {
        _js = new FakeJSRuntime();
        _storage = storage == "localStorage"
            ? new Local(new LocalStorageService(_js))
            : new Session(new SessionStorageService(_js));
    }

    private JSCall LastCall => _js.Calls[^1];

    [Test]
    public async Task SetItemAsync_SerializesValueAsJson()
    {
        await _storage.SetItemAsync("person", new Person("Ana", 30));

        Assert.That(LastCall.Identifier, Is.EqualTo($"{storage}.setItem"));
        Assert.That(LastCall.Args, Is.EqualTo(new object?[] { "person", "{\"Name\":\"Ana\",\"Age\":30}" }));
    }

    [Test]
    public async Task GetItemAsync_DeserializesJson()
    {
        _js.Respond = (_, _) => "{\"Name\":\"Ana\",\"Age\":30}";

        var person = await _storage.GetItemAsync<Person>("person");

        Assert.That(person, Is.EqualTo(new Person("Ana", 30)));
        Assert.That(LastCall.Identifier, Is.EqualTo($"{storage}.getItem"));
    }

    [Test]
    public async Task GetItemAsync_MissingKey_ReturnsDefault()
    {
        Assert.That(await _storage.GetItemAsync<Person>("missing"), Is.Null);
        Assert.That(await _storage.GetItemAsync<int>("missing"), Is.Zero);
    }

    [Test]
    public async Task StringMethods_PassValueThrough()
    {
        _js.Respond = (_, _) => "raw";

        await _storage.SetItemAsStringAsync("k", "not json");
        Assert.That(LastCall.Args, Is.EqualTo(new object?[] { "k", "not json" }));

        Assert.That(await _storage.GetItemAsStringAsync("k"), Is.EqualTo("raw"));
    }

    [Test]
    public async Task RemoveClearLengthAndKey_CallTheStorageApi()
    {
        _js.Respond = (id, _) => id switch
        {
            _ when id.EndsWith(".key") => "first",
            _ => null,
        };
        _js.Module.Respond = (id, _) => id == "length" ? 3 : null;

        await _storage.RemoveItemAsync("k");
        Assert.That(LastCall, Is.EqualTo(new JSCall($"{storage}.removeItem", ["k"])).Using<JSCall>(SameCall));

        await _storage.ClearAsync();
        Assert.That(LastCall.Identifier, Is.EqualTo($"{storage}.clear"));

        Assert.That(await _storage.LengthAsync(), Is.EqualTo(3));
        // Read by the storage.js module: no eval, which a Content Security Policy would block.
        Assert.That(LastCall, Is.EqualTo(new JSCall("import", ["./_content/NuvTools.AspNetCore.Blazor/storage.js"])).Using<JSCall>(SameCall));
        Assert.That(_js.Module.Calls.Single(), Is.EqualTo(new JSCall("length", [storage])).Using<JSCall>(SameCall));
        Assert.That(_js.Calls.Select(c => c.Identifier), Has.None.EqualTo("eval"));

        Assert.That(await _storage.KeyAsync(0), Is.EqualTo("first"));
        Assert.That(LastCall.Identifier, Is.EqualTo($"{storage}.key"));
    }

    [Test]
    public async Task ContainKeyAsync_ReflectsWhetherValueExists()
    {
        _js.Respond = (_, args) => (string)args[0]! == "present" ? "x" : null;

        Assert.That(await _storage.ContainKeyAsync("present"), Is.True);
        Assert.That(await _storage.ContainKeyAsync("absent"), Is.False);
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("  ")]
    public void KeyedMethods_RejectBlankKey(string? key)
    {
        Assert.Multiple(() =>
        {
            Assert.That(async () => await _storage.GetItemAsync<string>(key!), Throws.InstanceOf<ArgumentException>());
            Assert.That(async () => await _storage.GetItemAsStringAsync(key!), Throws.InstanceOf<ArgumentException>());
            Assert.That(async () => await _storage.SetItemAsync(key!, 1), Throws.InstanceOf<ArgumentException>());
            Assert.That(async () => await _storage.SetItemAsStringAsync(key!, "v"), Throws.InstanceOf<ArgumentException>());
            Assert.That(async () => await _storage.RemoveItemAsync(key!), Throws.InstanceOf<ArgumentException>());
            Assert.That(async () => await _storage.ContainKeyAsync(key!), Throws.InstanceOf<ArgumentException>());
        });
        Assert.That(_js.Calls, Is.Empty);
    }

    private static bool SameCall(JSCall a, JSCall b) =>
        a.Identifier == b.Identifier && a.Args.SequenceEqual(b.Args);
}

[TestFixture]
public class ClipboardServiceTests
{
    [Test]
    public async Task ReadTextAsync_CallsClipboardReadText()
    {
        var js = new FakeJSRuntime { Respond = (_, _) => "copied" };

        var text = await new ClipboardService(js).ReadTextAsync();

        Assert.That(text, Is.EqualTo("copied"));
        Assert.That(js.Calls.Single().Identifier, Is.EqualTo("navigator.clipboard.readText"));
    }

    [Test]
    public async Task WriteTextAsync_CallsClipboardWriteText()
    {
        var js = new FakeJSRuntime();

        await new ClipboardService(js).WriteTextAsync("hello");

        Assert.That(js.Calls.Single().Identifier, Is.EqualTo("navigator.clipboard.writeText"));
        Assert.That(js.Calls.Single().Args, Is.EqualTo(new object?[] { "hello" }));
    }
}
