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

    /// <summary>Runs every continuation inline and counts them, like a renderer's context would own them.</summary>
    private sealed class CountingContext : SynchronizationContext
    {
        public int Posts { get; private set; }

        public override void Post(SendOrPostCallback d, object? state)
        {
            Posts++;
            var previous = Current;
            SetSynchronizationContext(this);
            try { d(state); }
            finally { SetSynchronizationContext(previous); }
        }
    }

    [Test]
    public async Task RunAsync_RaisesOnChange_OnTheCallersSynchronizationContext()
    {
        // Subscribers re-render on OnChange, and Blazor Server only allows that on the renderer's
        // context: Hide must not run on a thread-pool thread after the work completes.
        var service = new LoadingService();
        var context = new CountingContext();
        var work = new TaskCompletionSource();
        var contexts = new List<SynchronizationContext?>();
        service.OnChange += () => contexts.Add(SynchronizationContext.Current);

        var previous = SynchronizationContext.Current;
        SynchronizationContext.SetSynchronizationContext(context);
        Task run;
        try { run = service.RunAsync(() => work.Task); }
        finally { SynchronizationContext.SetSynchronizationContext(previous); }

        await Task.Run(work.SetResult);
        await run.ConfigureAwait(false);

        Assert.That(contexts, Is.EqualTo(new[] { context, context }));
        Assert.That(context.Posts, Is.EqualTo(1));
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
