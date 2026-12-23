using System.Text.Json;
using Microsoft.JSInterop;
using NuvTools.AspNetCore.Blazor.Components;

namespace NuvTools.AspNetCore.Tests.Blazor;

/// <summary>
/// The fakes hand a <see cref="CaptureTransfer"/> over ready-made; this checks the part they skip:
/// that the framework's own serializer builds one from what camera.js and signaturepad.js return.
/// </summary>
[TestFixture]
public class CaptureTransferTests
{
    /// <summary>A real <see cref="JSRuntime"/>, only to reach the serializer options it gives interop results.</summary>
    private sealed class Runtime : JSRuntime
    {
        public JsonSerializerOptions Options => JsonSerializerOptions;

        protected override void BeginInvokeJS(long taskId, string identifier, string? argsJson, JSCallResultType resultType, long targetInstanceId) { }

        protected override void EndInvokeDotNet(Microsoft.JSInterop.Infrastructure.DotNetInvocationInfo invocationInfo, in Microsoft.JSInterop.Infrastructure.DotNetInvocationResult invocationResult) { }
    }

    [Test]
    public void ModuleResult_DeserializesWithItsStreamReference()
    {
        // What DotNet.createJSStreamReference(blob) serializes to, inside the object the module returns.
        const string json = """
            {"stream":{"__jsObjectId":7,"__jsStreamReferenceLength":3},"contentType":"image/png","width":300,"height":100,"strokes":2}
            """;

        var transfer = JsonSerializer.Deserialize<CaptureTransfer>(json, new Runtime().Options)!;

        Assert.Multiple(() =>
        {
            Assert.That(transfer.Stream, Is.Not.Null);
            Assert.That(transfer.Stream!.Length, Is.EqualTo(3));
            Assert.That(transfer.ContentType, Is.EqualTo("image/png"));
            Assert.That((transfer.Width, transfer.Height, transfer.Strokes), Is.EqualTo((300, 100, 2)));
        });
    }

    [Test]
    public async Task ReadAsync_WithoutStream_IsNull()
    {
        Assert.That(await new CaptureTransfer().ReadAsync(CancellationToken.None), Is.Null);
    }
}
