// SPDX-License-Identifier: 0BSD

using System.Text.Json;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Core.Models.Inspection;
using Slfx77.Multitool.Core.Models.Sources;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks explicit decoded-evidence inspection through the existing memory, source and cache lifetime.</summary>
public sealed class ModelInfoResolvedFidelityTests
{
    /// <summary>Opt-in accepts a conversion-only reader and resolves evidence while its exact input and cache remain alive.</summary>
    [Fact]
    public async Task ExplicitResolutionUsesConversionReadAndRetiresAfterResolution()
    {
        await using var source = new ModelOutputTestSource();
        var input = Input(source);
        var cache = new ModelConversionTestCache("resolved", source.Events);
        var reader = new ModelConversionTestReader();
        var writer = new ModelFidelityResolverTestWriter();
        reader.OnRead = (item, context, token) =>
        {
            Assert.Equal(ModelReadPurpose.Conversion, context.Purpose);
            Assert.Equal(ModelNativeDetail.Full, context.NativeDetail);
            Assert.Equal("original", context.AppOptions["variant"]);
            Assert.Same(cache, context.CacheScope);
            return ModelConversionTestReader.ReadModel(item, context, token);
        };
        writer.OnResolve = (plan, token) =>
        {
            token.ThrowIfCancellationRequested();
            Assert.True(Assert.Single(reader.Reads).Context.Input.CanRead);
            Assert.Equal(0, cache.DisposeCalls);
            Assert.Equal(input.Source.Reference.OccurrenceId, plan.Document.SourceIdentity);
            return ModelFidelityResolverTestWriter.Resolved(plan);
        };
        var request = new ModelInfoRequest(input, _ => cache, Estimate, nativeDetail: ModelNativeDetail.Full,
            appOptions: new Dictionary<string, string> { ["variant"] = "original" }, resolveFidelity: true);

        var result = await Operation(reader, writer).ExecuteAsync(request, TestContext.Current.CancellationToken);

        Assert.True(request.ResolveFidelity);
        Assert.Equal(ModelInfoStatus.Completed, result.Status);
        Assert.Equal(0, result.ExitCode);
        var inspected = Assert.Single(result.Writers);
        Assert.Null(inspected.Failure);
        Assert.Equal(0, inspected.Fidelity!.PendingCount);
        Assert.Equal(1, inspected.Fidelity.Count(ModelFidelityOutcome.Exact));
        Assert.Equal(1, writer.ResolveCalls);
        Assert.Equal(0, writer.Inner.WriteCalls);
        Assert.NotNull(result.Memory);
        Assert.NotNull(result.Document);
        Assert.NotNull(result.Coverage);
        AssertRetired(source, cache, result);
    }

    /// <summary>Default inspection continues to reject conversion-only readers before estimates, caches or writer work.</summary>
    [Fact]
    public async Task DefaultInspectionStillRejectsConversionOnlyReader()
    {
        await using var source = new ModelOutputTestSource();
        var reader = new ModelConversionTestReader();
        var writer = new ModelFidelityResolverTestWriter();
        var request = new ModelInfoRequest(Input(source),
            _ => throw new InvalidOperationException("Default unsupported inspection must not create a cache."),
            _ => throw new InvalidOperationException("Default unsupported inspection must not estimate a full read."));

        var result = await Operation(reader, writer).ExecuteAsync(request, TestContext.Current.CancellationToken);

        Assert.False(request.ResolveFidelity);
        Assert.Equal(ModelInfoStatus.Unsupported, result.Status);
        Assert.Equal(1, result.ExitCode);
        Assert.Empty(reader.Reads);
        Assert.Equal(0, writer.Inner.PlanCalls);
        Assert.Equal(0, writer.ResolveCalls);
        Assert.Equal(0, writer.Inner.WriteCalls);
        Assert.Single(source.Opened);
        Assert.Equal(1, source.StreamDisposals);
        Assert.Equal(0, source.SourceDisposals);
        Assert.Null(result.Memory);
    }

    /// <summary>Decoded-evidence opt-in never overrides an explicit unsupported revision reported by content recognition.</summary>
    [Fact]
    public async Task ResolutionStillRejectsUnsupportedSourceRevision()
    {
        await using var source = new ModelOutputTestSource();
        var reader = new ModelConversionTestReader();
        var writer = new ModelFidelityResolverTestWriter();
        var input = ModelInputItem.ContainerEntry(source.Add("unsupported.mesh", "UNS1"u8.ToArray()),
            Path.Combine(Path.GetTempPath(), "multitool-resolved-info-fixture", "source.archive"),
            explicitlyNamed: true);
        var request = new ModelInfoRequest(input,
            _ => throw new InvalidOperationException("Unsupported content must not create a cache."),
            _ => throw new InvalidOperationException("Unsupported content must not estimate a full read."),
            resolveFidelity: true);

        var result = await Operation(reader, writer).ExecuteAsync(request, TestContext.Current.CancellationToken);

        Assert.Equal(ModelInfoStatus.Unsupported, result.Status);
        Assert.Empty(reader.Reads);
        Assert.Equal(0, writer.Inner.PreflightCalls);
        Assert.Equal(0, writer.ResolveCalls);
        Assert.Equal(0, writer.Inner.WriteCalls);
        Assert.Single(source.Opened);
        Assert.Equal(1, source.StreamDisposals);
        Assert.Equal(0, source.SourceDisposals);
    }

    /// <summary>
    ///     Pixel-free inspection never invokes an available resolver and keeps pending fidelity in the existing JSON
    ///     schema.
    /// </summary>
    [Fact]
    public async Task DefaultInspectionPreservesPendingReportAndExistingSchema()
    {
        await using var source = new ModelOutputTestSource();
        var cache = new ModelConversionTestCache("pixel-free", source.Events);
        var reader = new ModelConversionTestReader { SupportsInspectionWithoutPixelDecoding = true };
        var writer = new ModelFidelityResolverTestWriter
        {
            OnResolve = (_, _) => throw new InvalidOperationException("Default inspection must remain pixel-free.")
        };
        var request = new ModelInfoRequest(Input(source), _ => cache, Estimate);

        var result = await Operation(reader, writer).ExecuteAsync(request, TestContext.Current.CancellationToken);

        Assert.Equal(ModelInfoStatus.Completed, result.Status);
        Assert.Equal(0, result.ExitCode);
        Assert.Equal(ModelReadPurpose.Inspection, Assert.Single(reader.Reads).Context.Purpose);
        Assert.Same(writer.PlannedFidelity, Assert.Single(result.Writers).Fidelity);
        Assert.Equal(1, result.Writers[0].Fidelity!.PendingCount);
        Assert.Equal(0, writer.ResolveCalls);
        Assert.Equal(0, writer.Inner.WriteCalls);
        using var stream = new MemoryStream();
        using (var output = new Utf8JsonWriter(stream))
        {
            ModelInfoJsonFormatter.Write(output, result, true, TestContext.Current.CancellationToken);
        }

        using var json = JsonDocument.Parse(stream.ToArray());
        Assert.Equal("multitool.mesh-info/1", json.RootElement.GetProperty("schema").GetString());
        Assert.False(json.RootElement.TryGetProperty("resolveFidelity", out _));
        AssertRetired(source, cache, result);
    }

    /// <summary>Invalid resolution is an individual writer failure; later writers still resolve and no output is published.</summary>
    [Fact]
    public async Task MalformedResolverResultPreservesMetadataAndOtherWriterResults()
    {
        await using var source = new ModelOutputTestSource();
        var cache = new ModelConversionTestCache("failure", source.Events);
        var reader = new ModelConversionTestReader();
        var first = new ModelFidelityResolverTestWriter { OnResolve = (plan, _) => plan.Fidelity };
        var second = new ModelFidelityResolverTestWriter("blend");

        var result = await Operation(reader, first, second).ExecuteAsync(
            new ModelInfoRequest(Input(source), _ => cache, Estimate, resolveFidelity: true),
            TestContext.Current.CancellationToken);

        Assert.Equal(ModelInfoStatus.Completed, result.Status);
        Assert.Equal(1, result.ExitCode);
        Assert.NotNull(result.Document);
        Assert.NotNull(result.Coverage);
        Assert.Equal(2, result.Writers.Count);
        Assert.NotNull(result.Writers[0].Failure);
        Assert.Null(result.Writers[0].Fidelity);
        Assert.Null(result.Writers[1].Failure);
        Assert.Equal(0, result.Writers[1].Fidelity!.PendingCount);
        Assert.Equal(1, first.ResolveCalls);
        Assert.Equal(1, second.ResolveCalls);
        Assert.Equal(0, first.Inner.WriteCalls);
        Assert.Equal(0, second.Inner.WriteCalls);
        AssertRetired(source, cache, result);
    }

    /// <summary>
    ///     Cancellation after a resolver produces evidence still cancels inspection and retires input/cache before
    ///     returning.
    /// </summary>
    [Fact]
    public async Task CancellationDuringResolutionRetiresOwnershipAndStopsLaterWriters()
    {
        await using var source = new ModelOutputTestSource();
        var cache = new ModelConversionTestCache("canceled", source.Events);
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var reader = new ModelConversionTestReader();
        var first = new ModelFidelityResolverTestWriter
        {
            OnResolve = (plan, _) =>
            {
                var report = ModelFidelityResolverTestWriter.Resolved(plan);
                cancellation.Cancel();
                return report;
            }
        };
        var second = new ModelFidelityResolverTestWriter("blend");

        var result = await Operation(reader, first, second).ExecuteAsync(
            new ModelInfoRequest(Input(source), _ => cache, Estimate, resolveFidelity: true), cancellation.Token);

        Assert.Equal(ModelInfoStatus.Canceled, result.Status);
        Assert.Equal(130, result.ExitCode);
        Assert.NotNull(result.Document);
        Assert.NotNull(result.Coverage);
        Assert.Empty(result.Writers);
        Assert.Equal(1, first.ResolveCalls);
        Assert.Equal(0, second.Inner.PreflightCalls);
        Assert.Equal(0, second.ResolveCalls);
        Assert.Equal(0, first.Inner.WriteCalls);
        Assert.Equal(0, second.Inner.WriteCalls);
        AssertRetired(source, cache, result);
    }

    /// <summary>Resolved evidence survives failed cleanup while the unretired cache remains explicit for its owner to handle.</summary>
    [Fact]
    public async Task CleanupFailureRetainsResolvedReportAndUnretiredCache()
    {
        await using var source = new ModelOutputTestSource();
        var cache = new ModelConversionTestCache("failed-retirement", source.Events)
        {
            DisposeFailure = new IOException("Fixture cache retirement failed.")
        };
        var writer = new ModelFidelityResolverTestWriter();
        var result = await Operation(new ModelConversionTestReader(), writer).ExecuteAsync(
            new ModelInfoRequest(Input(source), _ => cache, Estimate, resolveFidelity: true),
            TestContext.Current.CancellationToken);

        Assert.Equal(ModelInfoStatus.Completed, result.Status);
        Assert.Equal(1, result.ExitCode);
        Assert.Equal(0, Assert.Single(result.Writers).Fidelity!.PendingCount);
        Assert.Equal("Fixture cache retirement failed.", result.CleanupFailure);
        Assert.Same(cache, result.UnretiredCache);
        Assert.Null(result.UnretiredInput);
        Assert.Equal(1, cache.DisposeCalls);
        Assert.Equal(2, source.StreamDisposals);
        Assert.Equal(0, source.SourceDisposals);
        Assert.Equal(1, writer.ResolveCalls);
        Assert.Equal(0, writer.Inner.WriteCalls);
    }

    /// <summary>Creates an exact archive occurrence backed by the existing tiny in-memory source fixture.</summary>
    /// <param name="source">Borrowed fixture source.</param>
    /// <returns>A resolved input without creating filesystem content.</returns>
    private static ModelInputItem Input(ModelOutputTestSource source)
    {
        return ModelInputItem.ContainerEntry(
            source.Add("nested/same.mesh", occurrence: "entry:resolved"),
            Path.Combine(Path.GetTempPath(), "multitool-resolved-info-fixture", "source.archive"),
            explicitlyNamed: true);
    }

    /// <summary>Uses real registry/lifetime processing with adequate deterministic memory observations.</summary>
    /// <param name="reader">The content-recognizing fixture reader.</param>
    /// <param name="writers">Implemented writer registrations in dispatch order.</param>
    /// <returns>A portable inspection operation without real host memory admission dependencies.</returns>
    private static ModelInfoOperation Operation(IModelSourceReader reader, params IModelWriter[] writers)
    {
        return new ModelInfoOperation(new ModelSourceRegistry([reader]), new ModelWriterRegistry(writers),
            new ModelMemoryGate(() =>
                new ModelMemorySample(8L * 1024 * 1024 * 1024, 64 * 1024 * 1024, 32 * 1024 * 1024)));
    }

    /// <summary>Reports the fixture's actual retained source bytes without invented external companion allocations.</summary>
    /// <param name="input">Exact source occurrence.</param>
    /// <returns>A bounded source estimate admitted by the deterministic memory fixture.</returns>
    private static ModelMemoryEstimate Estimate(ModelInputItem input)
    {
        return new ModelMemoryEstimate(input.Source.Length ?? 0, 0,
            "The fixture has no external companion allocations.");
    }

    /// <summary>Checks completed ownership retirement while preserving the caller's borrowed source.</summary>
    /// <param name="source">Observed input owner.</param>
    /// <param name="cache">Fresh full-read cache scope.</param>
    /// <param name="result">Retired operation result.</param>
    private static void AssertRetired(ModelOutputTestSource source, ModelConversionTestCache cache,
        ModelInfoResult result)
    {
        Assert.Equal(2, source.Opened.Count);
        Assert.Equal(2, source.StreamDisposals);
        Assert.Equal(1, cache.DisposeCalls);
        Assert.Equal(0, source.SourceDisposals);
        Assert.Null(result.UnretiredInput);
        Assert.Null(result.UnretiredCache);
    }
}
