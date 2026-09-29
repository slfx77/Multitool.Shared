// SPDX-License-Identifier: 0BSD

using System.Text;
using System.Text.Json;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Core.Models.Inspection;
using Slfx77.Multitool.Core.Models.Inspection.Dump;
using Slfx77.Multitool.Core.Models.Sources;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks exact-output ownership, bounded recognition and terminal accounting through the shared dump operation.</summary>
public sealed class ModelDumpOperationTests
{
    /// <summary>Native detail and owned options reach one inspection read, which retires after complete JSON output.</summary>
    [Fact]
    public async Task FullDumpRetainsInputAndOutputOwnershipUntilSerializationCompletes()
    {
        await using var source = new ModelOutputTestSource();
        var input = Input(source);
        using var output = new MemoryStream();
        var options = new Dictionary<string, string> { ["variant"] = "original" };
        var cache = new ModelDumpTestCache(() =>
        {
            Assert.Equal(2, source.StreamDisposals);
            using var json = JsonDocument.Parse(output.ToArray());
            Assert.Equal(1, json.RootElement.GetProperty("schemaVersion").GetInt32());
        });
        var reader = Reader();
        reader.OnRead = (item, context, token) =>
        {
            Assert.Same(input.Source, item);
            Assert.Same(cache, context.CacheScope);
            Assert.Equal(ModelNativeDetail.Full, context.NativeDetail);
            Assert.Equal(ModelReadPurpose.Inspection, context.Purpose);
            Assert.Equal("original", context.AppOptions["variant"]);
            Assert.Equal(0, output.Length);
            return ModelConversionTestReader.ReadModel(item, context, token);
        };
        var request = new ModelDumpRequest(input, output, _ => cache, Estimate, true, options);
        options.Clear();

        var result = await Operation([reader]).ExecuteAsync(request, TestContext.Current.CancellationToken);

        Assert.Equal(ModelInfoStatus.Completed, result.Status);
        Assert.True(result.OutputComplete);
        Assert.Equal(0, result.ExitCode);
        Assert.Same(input, result.Input);
        Assert.Equal(input.Source.Reference, result.Coverage!.Source);
        Assert.NotNull(result.MemoryUsage);
        Assert.Null(result.CleanupFailure);
        Assert.Null(result.UnretiredInput);
        Assert.Null(result.UnretiredCache);
        Assert.Single(reader.Reads);
        Assert.Equal(2, source.Opened.Count);
        Assert.Equal(1, cache.DisposeCalls);
        Assert.Equal(0, source.SourceDisposals);
        Assert.True(output.CanWrite);
        using var json = JsonDocument.Parse(output.ToArray());
        var document = json.RootElement.GetProperty("document");
        Assert.Equal("entry:17", document.GetProperty("sourceIdentity").GetString());
        Assert.Equal("nested/original.mesh", document.GetProperty("name").GetString());
    }

    /// <summary>Unrecognized, unsupported and ambiguous inputs leave the output untouched and never allocate full-read state.</summary>
    /// <param name="signature">The fixture content independent of its filename.</param>
    /// <param name="ambiguous">Whether two source adapters recognize the same bytes.</param>
    /// <param name="status">The expected explicit recognition status.</param>
    /// <param name="exitCode">The stable command-compatible result code.</param>
    [Theory]
    [InlineData("NOPE", false, ModelInfoStatus.NotAModel, 1)]
    [InlineData("UNS1", false, ModelInfoStatus.Unsupported, 1)]
    [InlineData("MDL1", true, ModelInfoStatus.Ambiguous, 2)]
    public async Task RecognitionFailuresWriteNothing(string signature, bool ambiguous, ModelInfoStatus status,
        int exitCode)
    {
        await using var source = new ModelOutputTestSource();
        var input = Input(source, Encoding.ASCII.GetBytes(signature));
        using var output = new MemoryStream();
        var reader = Reader();
        IModelSourceReader[] readers = ambiguous ? [reader, new ModelOutputTestReader("other.model")] : [reader];
        var request = new ModelDumpRequest(input, output,
            _ => throw new InvalidOperationException("Recognition must not allocate a cache."),
            _ => throw new InvalidOperationException("Recognition must not estimate a full read."));

        var result = await Operation(readers).ExecuteAsync(request, TestContext.Current.CancellationToken);

        Assert.Equal(status, result.Status);
        Assert.Equal(exitCode, result.ExitCode);
        Assert.False(result.OutputComplete);
        Assert.Equal(0, output.Length);
        Assert.True(output.CanWrite);
        Assert.Empty(reader.Reads);
        Assert.Single(source.Opened);
        Assert.Equal(1, source.StreamDisposals);
        Assert.Null(result.MemoryUsage);
    }

    /// <summary>A recognized reader lacking pixel-free inspection support cannot perform a dump or allocate its cache.</summary>
    [Fact]
    public async Task UndeclaredPixelFreeInspectionIsRejected()
    {
        await using var source = new ModelOutputTestSource();
        using var output = new MemoryStream();
        var reader = new ModelConversionTestReader();
        var request = new ModelDumpRequest(Input(source), output,
            _ => throw new InvalidOperationException("Unsupported reader must not allocate."), Estimate);

        var result = await Operation([reader]).ExecuteAsync(request, TestContext.Current.CancellationToken);

        Assert.Equal(ModelInfoStatus.Unsupported, result.Status);
        Assert.Contains("inspection without pixel decoding", result.Reason, StringComparison.Ordinal);
        Assert.False(result.OutputComplete);
        Assert.Equal(0, output.Length);
        Assert.Empty(reader.Reads);
        Assert.Null(result.MemoryUsage);
    }

    /// <summary>Storage failures preserve coverage and retire source state while leaving the failed borrowed destination open.</summary>
    [Fact]
    public async Task OutputFailureRetiresInputAndCacheWithoutClaimingCompleteJson()
    {
        await using var source = new ModelOutputTestSource();
        using var output = new ModelReportTestStream { FailWrites = true };
        var input = Input(source);
        var cache = new ModelConversionTestCache("dump", source.Events);
        var request = new ModelDumpRequest(input, output, _ => cache, Estimate);

        var result = await Operation([Reader()]).ExecuteAsync(request, TestContext.Current.CancellationToken);

        Assert.Equal(ModelInfoStatus.Failed, result.Status);
        Assert.Equal(1, result.ExitCode);
        Assert.False(result.OutputComplete);
        Assert.Contains("destination failed", result.Reason, StringComparison.Ordinal);
        Assert.Equal(input.Source.Reference, result.Coverage!.Source);
        Assert.Equal(2, source.StreamDisposals);
        Assert.Equal("dispose:dump", source.Events[^1]);
        Assert.Equal(1, cache.DisposeCalls);
        Assert.Null(result.UnretiredInput);
        Assert.Null(result.UnretiredCache);
        Assert.True(output.CanWrite);
        Assert.Equal(0, source.SourceDisposals);
    }

    /// <summary>Cancellation while reading never starts JSON output but still retires admitted source resources.</summary>
    [Fact]
    public async Task CancellationDuringReadRetiresWithoutOutput()
    {
        await using var source = new ModelOutputTestSource();
        using var output = new MemoryStream();
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var reader = Reader();
        reader.OnRead = (item, context, token) =>
        {
            cancellation.Cancel();
            return ModelConversionTestReader.ReadModel(item, context, token);
        };
        var cache = new ModelConversionTestCache("dump", source.Events);

        var result = await Operation([reader])
            .ExecuteAsync(new ModelDumpRequest(Input(source), output, _ => cache, Estimate), cancellation.Token);

        Assert.Equal(ModelInfoStatus.Canceled, result.Status);
        Assert.Equal(130, result.ExitCode);
        Assert.False(result.OutputComplete);
        Assert.Equal(0, output.Length);
        Assert.Equal(2, source.StreamDisposals);
        Assert.Equal(1, cache.DisposeCalls);
        Assert.True(output.CanWrite);
    }

    /// <summary>A fully emitted document remains completed when cancellation arrives during cache retirement.</summary>
    [Fact]
    public async Task CancellationDuringCleanupPreservesCompletedJson()
    {
        await using var source = new ModelOutputTestSource();
        using var output = new MemoryStream();
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var cache = new ModelDumpTestCache(cancellation.Cancel);

        var result = await Operation([Reader()])
            .ExecuteAsync(new ModelDumpRequest(Input(source), output, _ => cache, Estimate), cancellation.Token);

        Assert.True(cancellation.IsCancellationRequested);
        Assert.True(result.OutputComplete);
        Assert.Equal(ModelInfoStatus.Completed, result.Status);
        Assert.Equal(0, result.ExitCode);
        Assert.Null(result.CleanupFailure);
        Assert.Null(result.UnretiredCache);
        using var json = JsonDocument.Parse(output.ToArray());
        Assert.Equal("fixture.model", json.RootElement.GetProperty("document").GetProperty("sourceFormat").GetString());
    }

    /// <summary>A retirement failure returns its handle without losing valid output or concealing the cleanup error.</summary>
    [Fact]
    public async Task FailedCleanupReturnsHandleAndKeepsCompletedOutput()
    {
        await using var source = new ModelOutputTestSource();
        using var output = new MemoryStream();
        var fail = true;
        var cache = new ModelDumpTestCache(() =>
        {
            Assert.Equal(2, source.StreamDisposals);
            if (fail) throw new IOException("Cache retirement failed.");
        });

        var result = await Operation([Reader()]).ExecuteAsync(
            new ModelDumpRequest(Input(source), output, _ => cache, Estimate),
            TestContext.Current.CancellationToken);

        Assert.True(result.OutputComplete);
        Assert.Equal(ModelInfoStatus.Completed, result.Status);
        Assert.Equal(1, result.ExitCode);
        Assert.Equal("Cache retirement failed.", result.CleanupFailure);
        Assert.Same(cache, result.UnretiredCache);
        Assert.Null(result.UnretiredInput);
        Assert.Equal(0, source.SourceDisposals);
        fail = false;
        await result.UnretiredCache!.DisposeAsync();
        Assert.Equal(2, cache.DisposeCalls);
        using var json = JsonDocument.Parse(output.ToArray());
        Assert.Equal(1, json.RootElement.GetProperty("schemaVersion").GetInt32());
    }

    /// <summary>A fresh output cannot turn a previously retired cache into a valid second read.</summary>
    [Fact]
    public async Task ReusedCacheIsRejectedBeforeSecondFullRead()
    {
        await using var source = new ModelOutputTestSource();
        using var firstOutput = new MemoryStream();
        using var secondOutput = new MemoryStream();
        var input = Input(source);
        var cache = new ModelConversionTestCache("dump", source.Events);
        var reader = Reader();
        var operation = Operation([reader]);
        var first = await operation.ExecuteAsync(new ModelDumpRequest(input, firstOutput, _ => cache, Estimate),
            TestContext.Current.CancellationToken);
        var second = await operation.ExecuteAsync(new ModelDumpRequest(input, secondOutput, _ => cache, Estimate),
            TestContext.Current.CancellationToken);

        Assert.True(first.OutputComplete);
        Assert.Equal(ModelInfoStatus.Failed, second.Status);
        Assert.Contains("reused", second.Reason, StringComparison.Ordinal);
        Assert.False(second.OutputComplete);
        Assert.Equal(0, secondOutput.Length);
        Assert.Single(reader.Reads);
        Assert.Equal(1, cache.DisposeCalls);
        Assert.Null(second.UnretiredCache);
    }

    /// <summary>Early cancellation and read-only output are rejected without creating a cache or opening input bytes.</summary>
    [Fact]
    public async Task RequestRejectsReadonlyOutputAndPreCancellationPreservesChannels()
    {
        await using var source = new ModelOutputTestSource();
        var input = Input(source);
        using var readOnly = new MemoryStream([], false);
        Assert.Throws<ArgumentException>(() => new ModelDumpRequest(input, readOnly,
            _ => new ModelConversionTestCache("unexpected", source.Events), Estimate));
        using var output = new MemoryStream();
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        cancellation.Cancel();
        var request = new ModelDumpRequest(input, output,
            _ => throw new InvalidOperationException("Pre-cancellation must not allocate."), Estimate);
        Assert.Equal(ModelNativeDetail.Metadata, request.NativeDetail);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            Operation([Reader()]).ExecuteAsync(request, cancellation.Token));

        Assert.Empty(source.Opened);
        Assert.Equal(0, output.Length);
        Assert.True(output.CanWrite);
    }

    /// <summary>Creates one stable exact occurrence without a real filesystem dependency.</summary>
    private static ModelInputItem Input(ModelOutputTestSource source, byte[]? bytes = null)
    {
        return ModelInputItem.File(source.Add("nested/original.mesh", bytes, "entry:17"),
            Path.Combine(Path.GetTempPath(), "model-dump-fixture.mesh"));
    }

    /// <summary>Opts the existing signature reader into inspection without another parsing implementation.</summary>
    private static ModelConversionTestReader Reader()
    {
        return new ModelConversionTestReader { SupportsInspectionWithoutPixelDecoding = true };
    }

    /// <summary>Explains the complete tiny fixture allocation without external companions.</summary>
    private static ModelMemoryEstimate Estimate(ModelInputItem input)
    {
        return new ModelMemoryEstimate(input.Source.Length ?? 0, 0, "Four-byte fixture, no companions.");
    }

    /// <summary>Runs only tiny fixture models under a deterministic memory observation.</summary>
    private static ModelDumpOperation Operation(IEnumerable<IModelSourceReader> readers)
    {
        return new ModelDumpOperation(new ModelSourceRegistry(readers),
            new ModelMemoryGate(() => new ModelMemorySample(8L * 1024 * 1024 * 1024)));
    }
}
