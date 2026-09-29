using System.Numerics;
using System.Text;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Core.Models.Inspection;
using Slfx77.Multitool.Core.Models.Sources;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Exercises full inspection through retained source streams, pure writer plans and shared retirement.</summary>
public sealed class ModelInfoOperationTests
{
    /// <summary>Every writer sees the exact full document while the returned summary preserves encoded texture metadata.</summary>
    [Fact]
    public async Task FullReadPreservesExactContextAndPlansAllWritersWithoutWriting()
    {
        await using var source = new ModelOutputTestSource();
        var input = Input(source, occurrence: "entry:8");
        var cache = new ModelConversionTestCache("scope", source.Events);
        ModelDocument? document = null;
        ModelCompanionResolver companions = (_, _, token) =>
        {
            token.ThrowIfCancellationRequested();
            return ValueTask.FromResult<IReadOnlyList<ModelSourceItem>>([]);
        };
        var reader = Reader();
        reader.OnRead = (item, context, token) =>
        {
            Assert.Same(input.Source, item);
            Assert.Same(item, context.Item);
            Assert.Same(cache, context.CacheScope);
            Assert.Same(companions, context.CompanionResolver);
            Assert.Equal(ModelReadPurpose.Inspection, context.Purpose);
            Assert.Equal(ModelNativeDetail.Full, context.NativeDetail);
            Assert.Equal("original", context.AppOptions["variant"]);
            Assert.Equal(0, context.Input.Position);
            var read = ReadGeometry(item, context, token);
            document = read.Document;
            return read;
        };
        var first = new ModelWriterContractTestWriter();
        var second = new ModelWriterContractTestWriter("blend");
        foreach (var writer in new[] { first, second })
        {
            writer.OnPlan = (actual, environment, options, token) =>
            {
                Assert.Same(document, actual);
                Assert.Equal(3, actual.Meshes[0].Primitives[0].Vertices.Count);
                Assert.Equal(0, cache.DisposeCalls);
                Assert.True(Assert.Single(reader.Reads).Context.Input.CanRead);
                return new ModelWriterContractTestPlan(actual, environment, options, cancellationToken: token);
            };
        }

        var operation = Operation([reader], first, second);
        var request = new ModelInfoRequest(input, _ => cache, Estimate, nativeDetail: ModelNativeDetail.Full,
            appOptions: new Dictionary<string, string> { ["variant"] = "original" }, companionResolver: companions);

        var result = await operation.ExecuteAsync(request, TestContext.Current.CancellationToken);

        Assert.Equal(ModelInfoStatus.Completed, result.Status);
        Assert.Equal(0, result.ExitCode);
        Assert.Same(input.Source.Reference, result.Reference);
        Assert.Equal("entry:8", result.Provenance);
        Assert.Equal("nested/same.mesh", result.File);
        Assert.Equal("MDL1 content signature", result.FormatEvidence);
        Assert.Equal("fixture.model", result.Document!.Format);
        Assert.Equal(3, result.Document.Vertices);
        Assert.Equal(1, result.Document.Faces);
        var texture = Assert.Single(result.Document.Textures);
        Assert.Equal("encoded.texture", texture.Name);
        Assert.Equal(32, texture.Width);
        Assert.Equal(16, texture.Height);
        Assert.Equal(SceneTextureChannels.Rgb, texture.Channels);
        Assert.Equal(document!.Images[0].Source!.Original!.Sha256, texture.Sha256);
        Assert.Equal(input.Source.Reference, result.Coverage!.Source);
        Assert.Equal(2, result.Writers.Count);
        Assert.All(result.Writers, writer =>
        {
            Assert.NotNull(writer.Fidelity);
            Assert.Null(writer.Failure);
        });
        Assert.All(new[] { first, second }, writer =>
        {
            Assert.Equal(1, writer.PreflightCalls);
            Assert.Equal(1, writer.PlanCalls);
            Assert.Equal(0, writer.WriteCalls);
        });
        Assert.Equal(2, source.Opened.Count);
        Assert.All(source.Opened, reference => Assert.Same(input.Source.Reference, reference));
        Assert.Equal(2, source.StreamDisposals);
        Assert.Equal(1, cache.DisposeCalls);
        Assert.Equal(0, source.SourceDisposals);
        Assert.Null(result.UnretiredInput);
        Assert.Null(result.UnretiredCache);
        Assert.NotNull(result.Memory);
    }

    /// <summary>The default inspection capability rejects full reads before estimates, caches or writer discovery.</summary>
    [Fact]
    public async Task UndeclaredInspectionSupportStopsAfterBoundedRecognition()
    {
        await using var source = new ModelOutputTestSource();
        var input = Input(source);
        var reader = new ModelConversionTestReader();
        var writer = new ModelWriterContractTestWriter();
        var estimates = 0;
        var caches = 0;
        var request = new ModelInfoRequest(input, _ =>
        {
            caches++;
            return new ModelConversionTestCache("unexpected", source.Events);
        }, item =>
        {
            estimates++;
            return Estimate(item);
        });

        var result = await Operation([reader], writer).ExecuteAsync(request, TestContext.Current.CancellationToken);

        Assert.Equal(ModelInfoStatus.Unsupported, result.Status);
        Assert.Equal(1, result.ExitCode);
        Assert.Contains("inspection without pixel decoding", result.Reason, StringComparison.Ordinal);
        Assert.Equal(0, estimates);
        Assert.Equal(0, caches);
        Assert.Empty(reader.Reads);
        Assert.Single(source.Opened);
        Assert.Equal(1, source.StreamDisposals);
        Assert.Equal(0, writer.PreflightCalls);
        Assert.Null(result.Memory);
        Assert.Equal(0, source.SourceDisposals);
    }

    /// <summary>Unrecognized, unsupported and ambiguous signatures remain distinct and never select a full reader.</summary>
    [Theory]
    [InlineData("NOPE", false, ModelInfoStatus.NotAModel, 1)]
    [InlineData("UNS1", false, ModelInfoStatus.Unsupported, 1)]
    [InlineData("MDL1", true, ModelInfoStatus.Ambiguous, 2)]
    public async Task RecognitionFailuresRemainExplicit(string signature, bool ambiguous, ModelInfoStatus expected,
        int exitCode)
    {
        await using var source = new ModelOutputTestSource();
        var input = Input(source, Encoding.ASCII.GetBytes(signature));
        var reader = Reader();
        var other = new ModelOutputTestReader("other.model");
        var writer = new ModelWriterContractTestWriter();
        IModelSourceReader[] readers = ambiguous ? [reader, other] : [reader];
        var request = new ModelInfoRequest(input,
            _ => throw new InvalidOperationException("Recognition must not create a cache."),
            _ => throw new InvalidOperationException("Recognition must not estimate a full read."));

        var result = await Operation(readers, writer).ExecuteAsync(request, TestContext.Current.CancellationToken);

        Assert.Equal(expected, result.Status);
        Assert.Equal(exitCode, result.ExitCode);
        if (ambiguous)
        {
            Assert.Contains("fixture.model", result.Reason, StringComparison.Ordinal);
            Assert.Contains("other.model", result.Reason, StringComparison.Ordinal);
        }

        Assert.Empty(reader.Reads);
        Assert.Equal(0, other.ReadCalls);
        Assert.Equal(0, writer.PreflightCalls);
        Assert.Single(source.Opened);
        Assert.Equal(1, source.StreamDisposals);
        Assert.Null(result.Document);
        Assert.Null(result.Coverage);
        Assert.Null(result.Memory);
        Assert.Equal(0, source.SourceDisposals);
    }

    /// <summary>An estimate smaller than the declared source fails before full-read ownership is acquired.</summary>
    [Fact]
    public async Task InvalidEstimateDoesNotOpenFullInputOrCreateCache()
    {
        await using var source = new ModelOutputTestSource();
        var input = Input(source);
        var reader = Reader();
        var writer = new ModelWriterContractTestWriter();
        var request = new ModelInfoRequest(input,
            _ => throw new InvalidOperationException("An invalid estimate must not create a cache."),
            _ => new ModelMemoryEstimate(0, 0, "Smaller than the fixture's declared source."));

        var result = await Operation([reader], writer).ExecuteAsync(request, TestContext.Current.CancellationToken);

        Assert.Equal(ModelInfoStatus.Failed, result.Status);
        Assert.Equal(1, result.ExitCode);
        Assert.Contains("smaller than the declared source", result.Reason, StringComparison.Ordinal);
        Assert.Empty(reader.Reads);
        Assert.Single(source.Opened);
        Assert.Equal(0, writer.PreflightCalls);
        Assert.Null(result.Memory);
        Assert.Equal(0, source.SourceDisposals);
    }

    /// <summary>Reader faults and occurrence substitution fail explicitly, retiring both full input and fresh cache.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ReaderFailureRetiresOwnershipWithoutClaimingCoverage(bool substituteCoverage)
    {
        await using var source = new ModelOutputTestSource();
        var input = Input(source, occurrence: "entry:1");
        var other = source.Add("nested/same.mesh", occurrence: "entry:2");
        var cache = new ModelConversionTestCache("scope", source.Events);
        var reader = Reader();
        reader.OnRead = (_, context, token) => substituteCoverage
            ? ReadGeometry(other, context, token)
            : throw new IOException("Fixture parser failed.");
        var writer = new ModelWriterContractTestWriter();

        var result = await Operation([reader], writer).ExecuteAsync(new ModelInfoRequest(input, _ => cache, Estimate),
            TestContext.Current.CancellationToken);

        Assert.Equal(ModelInfoStatus.Failed, result.Status);
        Assert.Equal(1, result.ExitCode);
        Assert.Contains(substituteCoverage ? "substituted the source coverage occurrence" : "Fixture parser failed",
            result.Reason, StringComparison.Ordinal);
        Assert.Null(result.Document);
        Assert.Null(result.Coverage);
        Assert.Equal(1, cache.DisposeCalls);
        Assert.Equal(2, source.StreamDisposals);
        Assert.Null(result.UnretiredInput);
        Assert.Null(result.UnretiredCache);
        Assert.Equal(0, writer.PreflightCalls);
        Assert.Equal(0, source.SourceDisposals);
    }

    /// <summary>Successful metadata survives a cache-retirement fault while the failed handle remains explicitly owned.</summary>
    [Fact]
    public async Task CleanupFailurePreservesMetadataAndUnretiredCache()
    {
        await using var source = new ModelOutputTestSource();
        var input = Input(source);
        var cache = new ModelConversionTestCache("scope", source.Events)
            { DisposeFailure = new IOException("cache failed") };
        var writer = new ModelWriterContractTestWriter();

        var result = await Operation([Reader()], writer).ExecuteAsync(new ModelInfoRequest(input, _ => cache, Estimate),
            TestContext.Current.CancellationToken);

        Assert.Equal(ModelInfoStatus.Completed, result.Status);
        Assert.Equal(1, result.ExitCode);
        Assert.NotNull(result.Document);
        Assert.NotNull(result.Coverage);
        Assert.Equal("cache failed", result.CleanupFailure);
        Assert.Same(cache, result.UnretiredCache);
        Assert.Null(result.UnretiredInput);
        Assert.Equal(2, source.StreamDisposals);
        Assert.Equal(1, cache.DisposeCalls);
        Assert.Equal(0, writer.WriteCalls);
        Assert.Equal(0, source.SourceDisposals);
    }

    /// <summary>Already-requested cancellation propagates without recognition, factories or writer work.</summary>
    [Fact]
    public async Task CancellationBeforeExecutionDoesNotOpenInput()
    {
        await using var source = new ModelOutputTestSource();
        var input = Input(source);
        var reader = Reader();
        var writer = new ModelWriterContractTestWriter();
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        var operation = Operation([reader], writer);
        var request = new ModelInfoRequest(input,
            _ => throw new InvalidOperationException("Canceled inspection must not create a cache."), Estimate);

        var error = await Assert.ThrowsAsync<OperationCanceledException>(() =>
            operation.ExecuteAsync(request, cancellation.Token));

        Assert.Equal(cancellation.Token, error.CancellationToken);
        Assert.Empty(source.Opened);
        Assert.Empty(reader.Reads);
        Assert.Equal(0, writer.PreflightCalls);
        Assert.Equal(0, source.SourceDisposals);
    }

    /// <summary>Cancellation while planning retains full metadata, retires resources and prevents later writer discovery.</summary>
    [Fact]
    public async Task CancellationDuringWriterPlanRetainsMetadataAndStopsLaterWriters()
    {
        await using var source = new ModelOutputTestSource();
        var input = Input(source);
        var cache = new ModelConversionTestCache("scope", source.Events);
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var first = new ModelWriterContractTestWriter();
        first.OnPlan = (document, environment, options, token) =>
        {
            var plan = new ModelWriterContractTestPlan(document, environment, options, cancellationToken: token);
            cancellation.Cancel();
            return plan;
        };
        var second = new ModelWriterContractTestWriter("blend");

        var result = await Operation([Reader()], first, second)
            .ExecuteAsync(new ModelInfoRequest(input, _ => cache, Estimate), cancellation.Token);

        Assert.Equal(ModelInfoStatus.Canceled, result.Status);
        Assert.Equal(130, result.ExitCode);
        Assert.NotNull(result.Document);
        Assert.NotNull(result.Coverage);
        Assert.Equal(1, first.PlanCalls);
        Assert.Equal(0, second.PreflightCalls);
        Assert.Equal(0, first.WriteCalls);
        Assert.Equal(0, second.WriteCalls);
        Assert.Equal(1, cache.DisposeCalls);
        Assert.Equal(2, source.StreamDisposals);
        Assert.Null(result.UnretiredInput);
        Assert.Null(result.UnretiredCache);
        Assert.Equal(0, source.SourceDisposals);
    }

    /// <summary>One writer's failed admission leaves complete metadata and permits the next independent writer plan.</summary>
    [Fact]
    public async Task WriterFailureDoesNotDiscardMetadataOrSkipOtherWriterPlans()
    {
        await using var source = new ModelOutputTestSource();
        var input = Input(source);
        var first = new ModelWriterContractTestWriter()
        {
            OnPlan = (_, _, _, _) => throw new NotSupportedException("Unsupported fixture material.")
        };
        var second = new ModelWriterContractTestWriter("blend");

        var result = await Operation([Reader()], first, second)
            .ExecuteAsync(Request(input), TestContext.Current.CancellationToken);

        Assert.Equal(ModelInfoStatus.Completed, result.Status);
        Assert.Equal(1, result.ExitCode);
        Assert.NotNull(result.Document);
        Assert.NotNull(result.Coverage);
        Assert.Equal(2, result.Writers.Count);
        Assert.Equal("glb", result.Writers[0].Format);
        Assert.Equal("Unsupported fixture material.", result.Writers[0].Failure);
        Assert.Null(result.Writers[0].Fidelity);
        Assert.Equal("blend", result.Writers[1].Format);
        Assert.Null(result.Writers[1].Failure);
        Assert.NotNull(result.Writers[1].Fidelity);
        Assert.Equal(1, second.PlanCalls);
        Assert.Equal(0, first.WriteCalls);
        Assert.Equal(0, second.WriteCalls);
        Assert.Equal(2, source.StreamDisposals);
        Assert.Equal(0, source.SourceDisposals);
    }

    /// <summary>Repeated calls require fresh scopes, and a previously retired scope cannot be read or disposed a second time.</summary>
    [Fact]
    public async Task RepeatedCallsUseFreshCachesAndRejectReuse()
    {
        await using var source = new ModelOutputTestSource();
        var input = Input(source);
        var reader = Reader();
        var writer = new ModelWriterContractTestWriter();
        var operation = Operation([reader], writer);
        var caches = new List<ModelConversionTestCache>();
        var request = new ModelInfoRequest(input, _ =>
        {
            Assert.All(caches, previous => Assert.Equal(1, previous.DisposeCalls));
            var cache = new ModelConversionTestCache("scope", source.Events);
            caches.Add(cache);
            return cache;
        }, Estimate);

        var first = await operation.ExecuteAsync(request, TestContext.Current.CancellationToken);
        var second = await operation.ExecuteAsync(request, TestContext.Current.CancellationToken);
        var reused = await operation.ExecuteAsync(new ModelInfoRequest(input, _ => caches[0], Estimate),
            TestContext.Current.CancellationToken);

        Assert.Equal(ModelInfoStatus.Completed, first.Status);
        Assert.Equal(ModelInfoStatus.Completed, second.Status);
        Assert.Equal(ModelInfoStatus.Failed, reused.Status);
        Assert.Contains("reused a model cache scope", reused.Reason, StringComparison.Ordinal);
        Assert.Equal(2, caches.Count);
        Assert.NotSame(caches[0], caches[1]);
        Assert.All(caches, cache => Assert.Equal(1, cache.DisposeCalls));
        Assert.Equal(2, reader.Reads.Count);
        Assert.Equal(2, writer.PlanCalls);
        Assert.Equal(0, writer.WriteCalls);
        Assert.Equal(5, source.Opened.Count);
        Assert.Equal(5, source.StreamDisposals);
        Assert.Null(reused.UnretiredCache);
        Assert.Equal(0, source.SourceDisposals);
    }

    /// <summary>One active operation rejects another call without disturbing its retained input or pending writer discovery.</summary>
    [Fact]
    public async Task ConcurrentExecutionIsRejectedAndOriginalInspectionRetires()
    {
        await using var source = new ModelOutputTestSource();
        var input = Input(source);
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var writer = new ModelWriterContractTestWriter
        {
            OnPreflight = async (options, token) =>
            {
                entered.TrySetResult();
                await release.Task.WaitAsync(token);
                return new ModelWriterContractTestEnvironment(options: options);
            }
        };
        var reader = Reader();
        var operation = Operation([reader], writer);
        var request = Request(input);
        var running = operation.ExecuteAsync(request, TestContext.Current.CancellationToken);
        ModelInfoResult result;
        try
        {
            await entered.Task.WaitAsync(TestContext.Current.CancellationToken);
            Assert.Throws<InvalidOperationException>(() =>
            {
                _ = operation.ExecuteAsync(request, TestContext.Current.CancellationToken);
            });
            Assert.Single(reader.Reads);
            Assert.True(reader.Reads[0].Context.Input.CanRead);
        }
        finally
        {
            release.TrySetResult();
            result = await running;
        }

        Assert.Equal(ModelInfoStatus.Completed, result.Status);
        Assert.Equal(0, result.ExitCode);
        Assert.Equal(1, writer.PreflightCalls);
        Assert.Equal(1, writer.PlanCalls);
        Assert.Equal(0, writer.WriteCalls);
        Assert.Equal(2, source.Opened.Count);
        Assert.Equal(2, source.StreamDisposals);
        Assert.Null(result.UnretiredInput);
        Assert.Null(result.UnretiredCache);
        Assert.Equal(0, source.SourceDisposals);
    }

    /// <summary>A missing executable does not discard metadata or prevent the writer's pixel-free admission report.</summary>
    [Fact]
    public async Task RequiredMissingExecutableRetainsMetadataAndWriterFidelity()
    {
        await using var source = new ModelOutputTestSource();
        var input = Input(source);
        var reader = Reader();
        var environment = new ModelWriterContractTestEnvironment("blend", requiresExecutable: true);
        var fidelity = new ModelFidelityReport(
        [
            new ModelFidelityRow(new SceneElementRef(SceneElementKind.Image, 0), "texture/storage", null,
                "pending-decode", "Texture pixels are not decoded during inspection.")
        ], TestContext.Current.CancellationToken);
        var writer = new ModelWriterContractTestWriter("blend")
        {
            OnPreflight = (_, _) => ValueTask.FromResult<ModelWriterEnvironment>(environment),
            OnPlan = (document, actual, options, token) =>
                new ModelWriterContractTestPlan(document, actual, options, fidelity, token)
        };

        var result = await Operation([reader], writer)
            .ExecuteAsync(Request(input), TestContext.Current.CancellationToken);

        Assert.Equal(ModelInfoStatus.Completed, result.Status);
        Assert.Equal(0, result.ExitCode);
        Assert.NotNull(result.Document);
        Assert.Equal(3, result.Document.Vertices);
        var inspected = Assert.Single(result.Writers);
        Assert.True(inspected.RequiresExecutable);
        Assert.False(inspected.ExecutableLocated);
        Assert.Null(inspected.ExecutablePath);
        Assert.Null(inspected.Failure);
        Assert.NotNull(inspected.Fidelity);
        Assert.Same(fidelity, inspected.Fidelity);
        Assert.Equal(1, inspected.Fidelity.PendingCount);
        Assert.Equal(1, writer.PreflightCalls);
        Assert.Equal(1, writer.PlanCalls);
        Assert.Equal(0, writer.WriteCalls);
        Assert.Equal(2, source.StreamDisposals);
    }

    /// <summary>Creates one exact archive-occurrence mapping without creating filesystem content.</summary>
    private static ModelInputItem Input(ModelOutputTestSource source, byte[]? payload = null, string? occurrence = null)
    {
        return ModelInputItem.ContainerEntry(source.Add("nested/same.mesh", payload, occurrence),
            Path.Combine(Path.GetTempPath(), "multitool-info-fixture", "source.archive"), explicitlyNamed: true);
    }

    /// <summary>Composes real registries with adequate deterministic observations rather than host memory pressure.</summary>
    private static ModelInfoOperation Operation(IEnumerable<IModelSourceReader> readers, params IModelWriter[] writers)
    {
        return new ModelInfoOperation(new ModelSourceRegistry(readers), new ModelWriterRegistry(writers),
            new ModelMemoryGate(() =>
                new ModelMemorySample(8L * 1024 * 1024 * 1024, 64 * 1024 * 1024, 32 * 1024 * 1024)));
    }

    /// <summary>Supplies a fresh, independently retired cache for each invocation.</summary>
    private static ModelInfoRequest Request(ModelInputItem input)
    {
        return new ModelInfoRequest(input,
            _ => new ModelConversionTestCache("scope", []), Estimate);
    }

    /// <summary>Reports exact fixture source bytes and the absence of external companion allocations.</summary>
    private static ModelMemoryEstimate Estimate(ModelInputItem input)
    {
        return new ModelMemoryEstimate(input.Source.Length ?? 0, 0, "The fixture has no external companion payloads.");
    }

    /// <summary>Opts the full fixture reader into inspection without adding a second parsing implementation.</summary>
    private static ModelConversionTestReader Reader()
    {
        return new ModelConversionTestReader
        {
            SupportsInspectionWithoutPixelDecoding = true,
            OnRead = ReadGeometry
        };
    }

    /// <summary>Consumes the real signature and returns geometry with an opaque encoded texture that has no decoder.</summary>
    private static ModelReadResult ReadGeometry(ModelSourceItem item, ModelReadContext context,
        CancellationToken cancellationToken)
    {
        var read = ModelConversionTestReader.ReadModel(item, context, cancellationToken);
        SceneVertex[] vertices =
        [
            new(Vector3.Zero, Vector3.UnitZ, Vector4.One, Vector2.Zero),
            new(Vector3.UnitX, Vector3.UnitZ, Vector4.One, Vector2.UnitX),
            new(Vector3.UnitY, Vector3.UnitZ, Vector4.One, Vector2.UnitY)
        ];
        var image = new SceneImage("encoded.texture", new SceneImageSource("fixture.opaque",
            new SceneTextureDescriptor(32, 16, bitsPerPixel: 24, channels: SceneTextureChannels.Rgb),
            new SceneImagePayload("fixture.opaque", [1, 2, 3])));
        var document = new ModelDocument("fixture.model", item.Reference.Path,
            [new SceneDefinition("root", [0])], [new SceneNode("mesh", Matrix4x4.Identity, meshIndex: 0)],
            [new SceneMesh("triangle", [new ScenePrimitive("surface", vertices, [0, 1, 2])])],
            images: [image], sourceIdentity: item.Reference.OccurrenceId);
        return new ModelReadResult(document, read.Coverage);
    }
}
