using NuvTools.AspNetCore.Blazor.Services;

namespace NuvTools.AspNetCore.Tests.Blazor;

[TestFixture]
public class LoadingServiceTests
{
    [Test]
    public void IsLoading_Initially_False()
    {
        Assert.That(new LoadingService().IsLoading, Is.False);
    }

    [Test]
    public void ShowAndHide_ToggleIsLoading()
    {
        var service = new LoadingService();

        service.Show();
        Assert.That(service.IsLoading, Is.True);

        service.Hide();
        Assert.That(service.IsLoading, Is.False);
    }

    [Test]
    public void NestedShow_StaysLoadingUntilLastHide()
    {
        var service = new LoadingService();

        service.Show();
        service.Show();
        service.Hide();
        Assert.That(service.IsLoading, Is.True);

        service.Hide();
        Assert.That(service.IsLoading, Is.False);
    }

    [Test]
    public void ExtraHide_DoesNotGoNegative()
    {
        var service = new LoadingService();

        service.Hide();
        service.Hide();
        service.Show();

        Assert.That(service.IsLoading, Is.True);
    }

    [Test]
    public void ShowAndHide_RaiseOnChange()
    {
        var service = new LoadingService();
        var changes = 0;
        service.OnChange += () => changes++;

        service.Show();
        service.Hide();

        Assert.That(changes, Is.EqualTo(2));
    }

    [Test]
    public async Task RunAsync_IsLoadingDuringWork_AndHidesAfter()
    {
        var service = new LoadingService();
        var loadingDuringWork = false;

        await service.RunAsync(() =>
        {
            loadingDuringWork = service.IsLoading;
            return Task.CompletedTask;
        });

        Assert.That(loadingDuringWork, Is.True);
        Assert.That(service.IsLoading, Is.False);
    }

    [Test]
    public void RunAsync_WorkThrows_HidesAndRethrows()
    {
        var service = new LoadingService();

        Assert.That(async () => await service.RunAsync(() => throw new InvalidOperationException()),
            Throws.InvalidOperationException);
        Assert.That(service.IsLoading, Is.False);
    }
}
