using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.JSInterop;
using MudBlazor;
using NuvTools.AspNetCore.Blazor.JSInterop;
using NuvTools.AspNetCore.Blazor.MudBlazor.Components;
using NuvTools.AspNetCore.Blazor.Services;
using NuvTools.AspNetCore.Tests.Fakes;
using NuvTools.Common.ResultWrapper;
using NuvTools.Data.Paging;
using NuvTools.Data.Paging.Enumerations;
using DataSortDirection = NuvTools.Data.Sorting.Enumerations.SortDirection;

namespace NuvTools.AspNetCore.Tests.MudBlazor;

public enum ItemOrdering { Id, Name, CreatedAt }

public sealed record Item(int Id, string Name);

public sealed class ItemFilter : PagingFilter<ItemOrdering>
{
    public string? Name { get; set; }
}

/// <summary>A page that records what the base class asks of it.</summary>
public sealed class ItemListPage : MudTablePageBase<Item, ItemFilter, ItemOrdering>
{
    public const string Key = "item-list-filter";

    public List<string> Events { get; } = [];
    public Func<ItemFilter, IResult<PagingWithEnumerableList<Item>>> Fetch { get; set; } =
        _ => Result<PagingWithEnumerableList<Item>>.Success(new PagingWithEnumerableList<Item> { List = [], PageIndex = 0, Total = 0 });
    public List<ItemFilter> Fetched { get; } = [];
    public List<IResult> Failures { get; } = [];
    public bool LoadingDuringFetch { get; private set; }

    protected override string SessionStorageKey => Key;

    protected override ItemFilter CreateDefaultFilter()
    {
        Events.Add("default");
        return new ItemFilter { SortColumn = ItemOrdering.CreatedAt, SortDirection = DataSortDirection.DESC, PageSize = 10 };
    }

    protected override Task OnInitializingAsync()
    {
        Events.Add("initializing");
        return Task.CompletedTask;
    }

    protected override Task OnInitializedFilterAsync()
    {
        Events.Add($"filter:{ModelFilter.SortColumn}");
        return Task.CompletedTask;
    }

    protected override Task<IResult<PagingWithEnumerableList<Item>>> FetchDataAsync(ItemFilter filter, CancellationToken cancellationToken)
    {
        LoadingDuringFetch = LoadingService?.IsLoading ?? false;
        Fetched.Add(JsonSerializer.Deserialize<ItemFilter>(JsonSerializer.Serialize(filter))!);
        return Task.FromResult(Fetch(filter));
    }

    protected override Task OnDataLoadedAsync(PagingWithEnumerableList<Item> data)
    {
        Events.Add($"loaded:{data.List.Count()}");
        return Task.CompletedTask;
    }

    protected override void OnFetchDataFailed(IResult result) => Failures.Add(result);

    protected override ItemOrdering MapSortLabelToOrdering(string sortLabel) => Enum.Parse<ItemOrdering>(sortLabel);

    public Task Next() => NextPageAsync();
    public Task Previous() => PreviousPageAsync();
}

[TestFixture]
public class MudTablePageBaseTests
{
    private Dictionary<string, string> _storage = null!;
    private FakeJSRuntime _js = null!;
    private LoadingService _loading = null!;
    private ServiceProvider _services = null!;
    private TestRenderer _renderer = null!;

    [SetUp]
    public void SetUp()
    {
        _storage = [];
        _js = new FakeJSRuntime
        {
            Respond = (id, args) =>
            {
                switch (id)
                {
                    case "sessionStorage.getItem":
                        return _storage.GetValueOrDefault((string)args[0]!);
                    case "sessionStorage.setItem":
                        _storage[(string)args[0]!] = (string)args[1]!;
                        return null;
                    default:
                        return null;
                }
            }
        };
        _loading = new LoadingService();
        _services = new ServiceCollection()
            .AddSingleton<IJSRuntime>(_js)
            .AddSingleton<ISessionStorageService, SessionStorageService>()
            .AddSingleton<ILoadingService>(_loading)
            .BuildServiceProvider();
        _renderer = new TestRenderer(_services);
    }

    [TearDown]
    public async Task TearDown()
    {
        _renderer.Dispose();
        await _services.DisposeAsync();
    }

    private Task<ItemListPage> RenderAsync() => _renderer.RenderAsync<ItemListPage>();

    private Task<TableData<Item>> ReloadAsync(ItemListPage page, TableState? state = null) =>
        _renderer.Dispatcher.InvokeAsync(() => page.ServerReload(state ?? new TableState(), CancellationToken.None));

    private static IResult<PagingWithEnumerableList<Item>> Page(int pageIndex, int total, bool hasNext, params Item[] items) =>
        Result<PagingWithEnumerableList<Item>>.Success(new PagingWithEnumerableList<Item>
        {
            List = items,
            PageIndex = pageIndex,
            Total = total,
            HasNextPage = hasNext
        });

    private static Item[] Items(int count) => Enumerable.Range(1, count).Select(i => new Item(i, $"Item {i}")).ToArray();

    [Test]
    public async Task Initialize_NothingStored_UsesTheDefaultFilter()
    {
        var page = await RenderAsync();

        Assert.That(page.Events, Is.EqualTo(new[] { "initializing", "default", "filter:CreatedAt" }));
        Assert.That(page.ModelFilter.PageSize, Is.EqualTo(10));
        Assert.That(_js.Calls[0], Is.EqualTo(new JSCall("sessionStorage.getItem", [ItemListPage.Key])).Using<JSCall>((a, b) => a.Identifier == b.Identifier && a.Args.SequenceEqual(b.Args)));
        Assert.That(_renderer.Exceptions, Is.Empty);
    }

    [Test]
    public async Task Initialize_StoredFilter_IsRestored()
    {
        _storage[ItemListPage.Key] = JsonSerializer.Serialize(new ItemFilter { Name = "ana", PageIndex = 3, PageSize = 50, SortColumn = ItemOrdering.Name });

        var page = await RenderAsync();

        Assert.That(page.Events, Is.EqualTo(new[] { "initializing", "filter:Name" }));
        Assert.That(page.ModelFilter.Name, Is.EqualTo("ana"));
        Assert.That(page.ModelFilter.PageIndex, Is.EqualTo(3));
        Assert.That(page.ModelFilter.PageSize, Is.EqualTo(50));
    }

    [Test]
    public async Task ServerReload_NoSortLabel_UsesTheFilterSort()
    {
        var page = await RenderAsync();
        var state = new TableState();

        await ReloadAsync(page, state);

        Assert.That(state.SortLabel, Is.EqualTo("CreatedAt"));
        Assert.That(state.SortDirection, Is.EqualTo(SortDirection.Descending));
        Assert.That(page.Fetched.Single().SortColumn, Is.EqualTo(ItemOrdering.CreatedAt));
        Assert.That(page.Fetched.Single().SortDirection, Is.EqualTo(DataSortDirection.DESC));
    }

    [TestCase(SortDirection.Ascending, DataSortDirection.ASC)]
    [TestCase(SortDirection.Descending, DataSortDirection.DESC)]
    [TestCase(SortDirection.None, DataSortDirection.ASC)]
    public async Task ServerReload_SortFromTheTable_GoesIntoTheFilter(SortDirection direction, DataSortDirection expected)
    {
        var page = await RenderAsync();

        await ReloadAsync(page, new TableState { SortLabel = "Name", SortDirection = direction });

        Assert.That(page.ModelFilter.SortColumn, Is.EqualTo(ItemOrdering.Name));
        Assert.That(page.ModelFilter.SortDirection, Is.EqualTo(expected));
        Assert.That(page.GetSortLabel(), Is.EqualTo("Name"));
    }

    [Test]
    public async Task ServerReload_SavesTheFilter_BeforeFetching()
    {
        var page = await RenderAsync();
        page.ModelFilter.Name = "saved";
        page.Fetch = _ =>
        {
            Assert.That(_storage, Does.ContainKey(ItemListPage.Key), "saved before the fetch");
            return Page(0, 0, false);
        };

        await ReloadAsync(page, new TableState { SortLabel = "Id", SortDirection = SortDirection.Ascending });

        var stored = JsonSerializer.Deserialize<ItemFilter>(_storage[ItemListPage.Key])!;
        Assert.That(stored.Name, Is.EqualTo("saved"));
        Assert.That(stored.SortColumn, Is.EqualTo(ItemOrdering.Id));
    }

    [Test]
    public async Task ServerReload_NormalCount_ReportsTheTotal()
    {
        var page = await RenderAsync();
        var items = Items(10);
        page.Fetch = _ => Page(0, 123, true, items);

        var data = await ReloadAsync(page);

        Assert.That(data.TotalItems, Is.EqualTo(123));
        Assert.That(data.Items, Is.EqualTo(items));
        Assert.That(page.PagedData!.Total, Is.EqualTo(123));
        Assert.That(page.Events.Last(), Is.EqualTo("loaded:10"));
    }

    [Test]
    public async Task ServerReload_SkipCount_WithNextPage_ReportsOneMoreThanSeen()
    {
        var page = await RenderAsync();
        page.ModelFilter.CountMode = PagingCountMode.SkipCount;
        page.Fetch = _ => Page(2, 0, true, Items(10));

        var data = await ReloadAsync(page);

        Assert.That(data.TotalItems, Is.EqualTo(2 * 10 + 10 + 1));
        Assert.That(page.HasNextPage, Is.True);
    }

    [Test]
    public async Task ServerReload_SkipCount_LastPage_ReportsExactlyWhatWasSeen()
    {
        var page = await RenderAsync();
        page.ModelFilter.CountMode = PagingCountMode.SkipCount;
        page.Fetch = _ => Page(3, 0, false, Items(4));

        var data = await ReloadAsync(page);

        Assert.That(data.TotalItems, Is.EqualTo(3 * 10 + 4));
        Assert.That(page.HasNextPage, Is.False);
    }

    [Test]
    public async Task ServerReload_Failure_CallsOnFetchDataFailed_AndReturnsNothing()
    {
        var page = await RenderAsync();
        var failure = Result<PagingWithEnumerableList<Item>>.Fail("database down");
        page.Fetch = _ => failure;

        var data = await ReloadAsync(page);

        Assert.That(data.TotalItems, Is.Zero);
        Assert.That(data.Items, Is.Empty);
        Assert.That(page.Failures, Is.EqualTo(new IResult[] { failure }));
        Assert.That(page.PagedData, Is.Null);
        Assert.That(page.Events, Has.None.StartsWith("loaded"));
    }

    [Test]
    public async Task ServerReload_Failure_KeepsThePreviousPage()
    {
        var page = await RenderAsync();
        page.Fetch = _ => Page(0, 1, false, Items(1));
        await ReloadAsync(page);
        var previous = page.PagedData;

        page.Fetch = _ => Result<PagingWithEnumerableList<Item>>.Fail("down");
        await ReloadAsync(page);

        Assert.That(page.PagedData, Is.SameAs(previous));
    }

    [Test]
    public async Task ServerReload_NotFoundCarryingAPage_IsNotAFailure()
    {
        var page = await RenderAsync();
        var empty = new PagingWithEnumerableList<Item> { List = [], PageIndex = 0, Total = 0 };
        var notFound = Result<PagingWithEnumerableList<Item>>.Fail(new MessageDetail("Nothing matches", Code: "404"), empty);
        Assert.That(notFound.ContainsNotFound, Is.True, "test setup: a 404 message marks the result as not found");
        page.Fetch = _ => notFound;

        var data = await ReloadAsync(page);

        Assert.That(page.Failures, Is.Empty);
        Assert.That(data.TotalItems, Is.Zero);
        Assert.That(data.Items, Is.Empty);
        Assert.That(page.PagedData, Is.SameAs(empty));
    }

    [Test]
    [Ignore("Bug: ServerReload treats a not-found result as success and reads result.Data, which " +
            "Result<T>.FailNotFound() leaves null, so PagedData.Total throws NullReferenceException.")]
    public async Task ServerReload_NotFoundWithoutData_ReturnsAnEmptyTable()
    {
        var page = await RenderAsync();
        page.Fetch = _ => Result<PagingWithEnumerableList<Item>>.FailNotFound("none");

        var data = await ReloadAsync(page);

        Assert.That(data.TotalItems, Is.Zero);
        Assert.That(data.Items, Is.Empty);
        Assert.That(_loading.IsLoading, Is.False);
    }

    [Test]
    public async Task ServerReload_ShowsLoading_WhileFetching_AndHidesAfter()
    {
        var page = await RenderAsync();
        var changes = 0;
        _loading.OnChange += () => changes++;

        await ReloadAsync(page);

        Assert.That(page.LoadingDuringFetch, Is.True);
        Assert.That(_loading.IsLoading, Is.False);
        Assert.That(changes, Is.EqualTo(2));
    }

    [Test]
    public async Task ServerReload_FetchThrows_StillHidesLoading()
    {
        var page = await RenderAsync();
        page.Fetch = _ => throw new HttpRequestException("offline");

        Assert.That(async () => await ReloadAsync(page), Throws.InstanceOf<HttpRequestException>());
        Assert.That(_loading.IsLoading, Is.False);
    }

    [Test]
    public async Task ServerReload_RendersBeforeAndAfter()
    {
        var page = await RenderAsync();
        var before = _renderer.Renders;

        await ReloadAsync(page);

        Assert.That(_renderer.Renders, Is.EqualTo(before + 2));
    }

    [Test]
    public async Task CurrentPage_IsIgnoredUntilTheFirstReload()
    {
        _storage[ItemListPage.Key] = JsonSerializer.Serialize(new ItemFilter { PageIndex = 4, SortColumn = ItemOrdering.Id });
        var page = await RenderAsync();

        // MudTable sets CurrentPage to 0 when it first binds; the stored page must survive that.
        page.CurrentPage = 0;
        Assert.That(page.CurrentPage, Is.EqualTo(4));

        await ReloadAsync(page);
        page.CurrentPage = 1;

        Assert.That(page.CurrentPage, Is.EqualTo(1));
        Assert.That(page.ModelFilter.PageIndex, Is.EqualTo(1));
    }

    [Test]
    public async Task IsFirstPage_FollowsThePageIndex()
    {
        var page = await RenderAsync();

        Assert.That(page.IsFirstPage, Is.True);

        page.ModelFilter.PageIndex = 2;
        Assert.That(page.IsFirstPage, Is.False);
    }

    [Test]
    public async Task HasNextPage_IsFalse_BeforeAnyData()
    {
        var page = await RenderAsync();

        Assert.That(page.PagedData, Is.Null);
        Assert.That(page.HasNextPage, Is.False);
    }

    [Test]
    public void Defaults_WithoutAFilter_AreSafe()
    {
        var page = new ItemListPage();

        Assert.That(page.CurrentPage, Is.Zero);
        Assert.That(page.IsFirstPage, Is.True);
        Assert.That(page.GetSortLabel(), Is.Empty);
        Assert.That(page.GetSortDirection(), Is.EqualTo(SortDirection.Ascending));
    }

    [TestCase(DataSortDirection.ASC, SortDirection.Ascending)]
    [TestCase(DataSortDirection.DESC, SortDirection.Descending)]
    public async Task GetSortDirection_MapsToMudBlazor(DataSortDirection direction, SortDirection expected)
    {
        var page = await RenderAsync();
        page.ModelFilter.SortDirection = direction;

        Assert.That(page.GetSortDirection(), Is.EqualTo(expected));
    }

    [Test]
    public async Task NextPage_WithoutNextPage_DoesNothing()
    {
        var page = await RenderAsync();
        page.Fetch = _ => Page(0, 5, false, Items(5));
        await ReloadAsync(page);

        await page.Next();

        Assert.That(page.ModelFilter.PageIndex, Is.Zero);
    }

    [Test]
    public async Task PreviousPage_OnTheFirstPage_DoesNothing()
    {
        var page = await RenderAsync();

        await page.Previous();

        Assert.That(page.ModelFilter.PageIndex, Is.Zero);
    }
}
