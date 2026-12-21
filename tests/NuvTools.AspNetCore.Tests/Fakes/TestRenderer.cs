using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.RenderTree;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace NuvTools.AspNetCore.Tests.Fakes;

/// <summary>
/// The smallest interactive renderer: it runs the component lifecycle, OnAfterRender included, and
/// discards the output. Enough to drive components that talk to JS (through a fake IJSRuntime) or
/// call StateHasChanged, without a browser or bUnit.
/// </summary>
public sealed class TestRenderer(IServiceProvider services) : Renderer(services, NullLoggerFactory.Instance)
{
    public override Dispatcher Dispatcher { get; } = Dispatcher.CreateDefault();

    /// <summary>Exceptions the components threw during rendering.</summary>
    public List<Exception> Exceptions { get; } = [];

    public int Renders { get; private set; }

    protected override void HandleException(Exception exception) => Exceptions.Add(exception);

    protected override Task UpdateDisplayAsync(in RenderBatch renderBatch)
    {
        Renders++;
        return Task.CompletedTask;
    }

    /// <summary>Creates the component (injecting its services), attaches it and renders it once.</summary>
    public Task<T> RenderAsync<T>(IDictionary<string, object?>? parameters = null) where T : IComponent =>
        Dispatcher.InvokeAsync(async () =>
        {
            var component = (T)InstantiateComponent(typeof(T));
            var id = AssignRootComponentId(component);
            await RenderRootComponentAsync(id, parameters is null ? ParameterView.Empty : ParameterView.FromDictionary(parameters));
            return component;
        });
}

/// <summary>Renders a component to static HTML, as prerendering does.</summary>
public static class StaticHtml
{
    public static async Task<string> RenderAsync<T>(IDictionary<string, object?>? parameters = null) where T : IComponent
    {
        await using var services = new ServiceCollection().BuildServiceProvider();
        await using var renderer = new HtmlRenderer(services, NullLoggerFactory.Instance);

        return await renderer.Dispatcher.InvokeAsync(async () =>
        {
            var output = await renderer.RenderComponentAsync<T>(
                parameters is null ? ParameterView.Empty : ParameterView.FromDictionary(parameters));
            return output.ToHtmlString();
        });
    }
}

/// <summary>Reads a property of an anonymous object sent to JS.</summary>
public static class Anonymous
{
    public static object? Get(object? target, string property)
    {
        var info = target?.GetType().GetProperty(property)
            ?? throw new ArgumentException($"No property '{property}' on {target?.GetType().Name ?? "null"}.");
        return info.GetValue(target);
    }
}
