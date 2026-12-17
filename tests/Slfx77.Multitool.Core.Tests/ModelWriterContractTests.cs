using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Exercises immutable admission, explicit writer dispatch and exact plan identity without producing files.</summary>
public sealed class ModelWriterContractTests
{
    /// <summary>Later GUI and option mutations cannot change admitted layer IDs or writer settings.</summary>
    [Fact]
    public void OptionsAndEnvironmentOwnIndependentSnapshots()
    {
        var ids = new List<string> { "visible", "alternative" };
        var bag = new Dictionary<string, string>(StringComparer.Ordinal) { ["Quality"] = "high", ["quality"] = "low" };
        var layers = new ModelLayerSelection(ModelLayerSelectionMode.Explicit, ids);
        var options = new ModelConvertOptions(layers: layers, writerOptions: bag);
        var environment = new ModelWriterContractTestEnvironment(options: bag);
        ids.Clear();
        bag["Quality"] = "changed";
        bag.Remove("quality");

        Assert.Equal(["visible", "alternative"], options.Layers.Ids);
        Assert.Equal("high", options.WriterOptions["Quality"]);
        Assert.Equal("low", options.WriterOptions["quality"]);
        Assert.Equal("high", environment.Options["Quality"]);
        Assert.Equal("low", environment.Options["quality"]);
        Assert.Throws<NotSupportedException>(() => ((IList<string>)layers.Ids)[0] = "mutated");
        Assert.Throws<NotSupportedException>(() =>
            ((IDictionary<string, string>)options.WriterOptions)["Quality"] = "mutated");
        Assert.Throws<NotSupportedException>(() => ((IDictionary<string, string>)environment.Options).Clear());
    }

    /// <summary>A scale must remain a finite positive physical multiplier.</summary>
    /// <param name="scale">An unusable multiplier.</param>
    [Theory]
    [InlineData(0d)]
    [InlineData(-1d)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    [InlineData(double.NegativeInfinity)]
    public void InvalidScaleFailsBeforeAdmission(double scale)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new ModelConvertOptions(scale: scale));
    }

    /// <summary>Format IDs cannot become aliases, paths or invalid destination extensions.</summary>
    /// <param name="format">A malformed writer ID.</param>
    [Theory]
    [InlineData("")]
    [InlineData("GLB")]
    [InlineData(".glb")]
    [InlineData("g/lb")]
    [InlineData("1glb")]
    [InlineData("gl-b")]
    [InlineData("abcdefghijklmnopqrstuvwxyzabcdefg")]
    public void InvalidFormatsFailBeforeAdmission(string format)
    {
        Assert.ThrowsAny<ArgumentException>(() => new ModelConvertOptions(format));
    }

    /// <summary>An explicit selection is meaningful and unambiguous; other modes cannot carry hidden IDs.</summary>
    [Fact]
    public void LayerSelectionRejectsInconsistentOrDuplicateIds()
    {
        Assert.Throws<ArgumentException>(() => new ModelLayerSelection(ModelLayerSelectionMode.Explicit));
        Assert.Throws<ArgumentException>(() => new ModelLayerSelection(ModelLayerSelectionMode.Default, ["layer"]));
        Assert.Throws<ArgumentException>(() => new ModelLayerSelection(ModelLayerSelectionMode.All, ["layer"]));
        Assert.Throws<ArgumentException>(() =>
            new ModelLayerSelection(ModelLayerSelectionMode.Explicit, ["layer", "layer"]));
    }

    /// <summary>Only explicitly registered implementations remain selectable after the caller mutates its list.</summary>
    [Fact]
    public void RegistrySnapshotsExplicitWritersWithoutAliasesOrFallback()
    {
        var glb = new ModelWriterContractTestWriter();
        var blend = new ModelWriterContractTestWriter("blend");
        var writers = new List<IModelWriter> { glb, blend };
        var registry = new ModelWriterRegistry(writers);
        writers.Clear();

        Assert.Equal([glb, blend], registry.Writers);
        Assert.Same(glb, registry.GetRequired("glb"));
        Assert.Same(blend, registry.GetRequired("blend"));
        Assert.Throws<NotSupportedException>(() => registry.GetRequired("obj"));
        Assert.Throws<NotSupportedException>(() => registry.GetRequired("GLB"));
        Assert.Throws<NotSupportedException>(() => registry.GetRequired(".glb"));
        Assert.Throws<ArgumentException>(() => new ModelWriterRegistry([glb, new ModelWriterContractTestWriter()]));
    }

    /// <summary>An implementation cannot change its format after registration and receive dispatch under its old key.</summary>
    [Fact]
    public async Task ChangedWriterIdentityIsRejectedBeforeDiscovery()
    {
        var writer = new ModelWriterContractTestWriter();
        var registry = new ModelWriterRegistry([writer]);
        writer.Format = "blend";

        Assert.Throws<InvalidDataException>(() => registry.GetRequired("glb"));
        Assert.Throws<NotSupportedException>(() => registry.GetRequired("blend"));
        await Assert.ThrowsAsync<InvalidDataException>(() =>
            registry.PreflightAsync(new ModelConvertOptions(), TestContext.Current.CancellationToken).AsTask());
        Assert.Equal(0, writer.PreflightCalls);
    }

    /// <summary>Discovery reaches only the selected writer with the retained bag and never starts plan or write work.</summary>
    [Fact]
    public async Task PreflightOnlyCallsSelectedDependencyDiscovery()
    {
        var options = new ModelConvertOptions("blend",
            writerOptions: new Dictionary<string, string> { ["quality"] = "high" });
        var expected = new ModelWriterContractTestEnvironment("blend", options.WriterOptions);
        var unselected = new ModelWriterContractTestWriter();
        var selected = new ModelWriterContractTestWriter("blend")
        {
            OnPreflight = (bag, token) =>
            {
                Assert.Same(options.WriterOptions, bag);
                Assert.Equal(TestContext.Current.CancellationToken, token);
                return new ValueTask<ModelWriterEnvironment>(expected);
            }
        };
        var registry = new ModelWriterRegistry([unselected, selected]);

        Assert.Same(expected, await registry.PreflightAsync(options, TestContext.Current.CancellationToken));
        Assert.Equal(1, selected.PreflightCalls);
        Assert.Equal(0, selected.PlanCalls);
        Assert.Equal(0, selected.WriteCalls);
        Assert.Equal(0, unselected.PreflightCalls);
        Assert.Equal(0, unselected.WriteCalls);
    }

    /// <summary>Missing or substituted format evidence cannot be admitted as selected-writer preflight.</summary>
    /// <param name="missing">Whether the writer returns no environment.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task PreflightRejectsMissingOrDifferentWriterEnvironment(bool missing)
    {
        var writer = new ModelWriterContractTestWriter
        {
            OnPreflight = (_, _) =>
                new ValueTask<ModelWriterEnvironment>(missing ? null! : new ModelWriterContractTestEnvironment("blend"))
        };
        var registry = new ModelWriterRegistry([writer]);
        await Assert.ThrowsAsync<InvalidDataException>(() =>
            registry.PreflightAsync(new ModelConvertOptions(), TestContext.Current.CancellationToken).AsTask());
        Assert.Equal(0, writer.WriteCalls);
    }

    /// <summary>Value-equivalent replacement inputs are stale plans, even when names and source identities match.</summary>
    /// <param name="replacement">The object the untrusted adapter substitutes.</param>
    [Theory]
    [InlineData("document")]
    [InlineData("environment")]
    [InlineData("options")]
    [InlineData("plan")]
    public void PlanRejectsSubstitutedAnalyzedObjects(string replacement)
    {
        var document = Document();
        var environment = new ModelWriterContractTestEnvironment();
        var options = new ModelConvertOptions();
        var writer = new ModelWriterContractTestWriter
        {
            OnPlan = (source, evidence, admitted, _) => replacement == "plan"
                ? null!
                : new ModelWriterContractTestPlan(
                    replacement == "document" ? Document() : source,
                    replacement == "environment" ? new ModelWriterContractTestEnvironment() : evidence,
                    replacement == "options" ? new ModelConvertOptions() : admitted)
        };
        var registry = new ModelWriterRegistry([writer]);

        Assert.Throws<InvalidDataException>(() =>
            registry.Plan(document, environment, options, TestContext.Current.CancellationToken));
        Assert.Equal(1, writer.PlanCalls);
        Assert.Equal(0, writer.WriteCalls);
    }

    /// <summary>The request retains the exact admitted plan and source instead of offering a replacement input slot.</summary>
    [Fact]
    public async Task RequestRetainsExactSourceBoundPlan()
    {
        var document = Document();
        var options = new ModelConvertOptions();
        var writer = new ModelWriterContractTestWriter();
        var registry = new ModelWriterRegistry([writer]);
        var environment = await registry.PreflightAsync(options, TestContext.Current.CancellationToken);
        var plan = registry.Plan(document, environment, options, TestContext.Current.CancellationToken);
        var request = new ModelWriteRequest(plan, Path.Combine(Path.GetTempPath(), "model-contract.glb"));

        Assert.Same(plan, request.Plan);
        Assert.Same(document, request.Plan.Document);
        Assert.Same(environment, request.Plan.Environment);
        Assert.Same(options, request.Plan.Options);
        Assert.Equal(0, writer.WriteCalls);
        Assert.Throws<ArgumentException>(() => new ModelWriteRequest(plan, "relative.glb"));
        Assert.Throws<ArgumentException>(() =>
            new ModelWriteRequest(plan, Path.Combine(Path.GetTempPath(), "wrong.blend")));
    }

    /// <summary>Cancellation prevents discovery entry or rejects its otherwise valid completed result.</summary>
    /// <param name="cancelInWriter">Whether cancellation happens while the writer returns its environment.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task PreflightCancellationPreservesTokenAtBothBoundaries(bool cancelInWriter)
    {
        using var cancellation = new CancellationTokenSource();
        var writer = new ModelWriterContractTestWriter
        {
            OnPreflight = (_, supplied) =>
            {
                Assert.Equal(cancellation.Token, supplied);
                cancellation.Cancel();
                return new ValueTask<ModelWriterEnvironment>(new ModelWriterContractTestEnvironment());
            }
        };
        var registry = new ModelWriterRegistry([writer]);
        if (!cancelInWriter)
        {
            cancellation.Cancel();
        }

        var error = await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            registry.PreflightAsync(new ModelConvertOptions(), cancellation.Token).AsTask());
        Assert.Equal(cancellation.Token, error.CancellationToken);
        Assert.Equal(cancelInWriter ? 1 : 0, writer.PreflightCalls);
        Assert.Equal(0, writer.WriteCalls);
    }

    /// <summary>Cancellation prevents admission entry or rejects its otherwise valid returned plan.</summary>
    /// <param name="cancelInWriter">Whether cancellation happens during pure admission.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void PlanCancellationPreservesTokenAtBothBoundaries(bool cancelInWriter)
    {
        using var cancellation = new CancellationTokenSource();
        var writer = new ModelWriterContractTestWriter
        {
            OnPlan = (document, environment, options, supplied) =>
            {
                Assert.Equal(cancellation.Token, supplied);
                cancellation.Cancel();
                return new ModelWriterContractTestPlan(document, environment, options);
            }
        };
        var registry = new ModelWriterRegistry([writer]);
        if (!cancelInWriter)
        {
            cancellation.Cancel();
        }

        var error = Assert.ThrowsAny<OperationCanceledException>(() => registry.Plan(Document(),
            new ModelWriterContractTestEnvironment(), new ModelConvertOptions(), cancellation.Token));
        Assert.Equal(cancellation.Token, error.CancellationToken);
        Assert.Equal(cancelInWriter ? 1 : 0, writer.PlanCalls);
        Assert.Equal(0, writer.WriteCalls);
    }

    /// <summary>Plans cannot attach evidence to nonexistent elements or silently ignore missing explicit layers.</summary>
    [Fact]
    public void PlanRejectsTargetsAndExplicitLayersAbsentFromItsDocument()
    {
        var document = Document();
        var environment = new ModelWriterContractTestEnvironment();
        var invalidTarget = new ModelFidelityReport([
            FidelityRow("appearance", ModelFidelityOutcome.Exact,
                new SceneElementRef(SceneElementKind.Node, 0))
        ]);
        Assert.Throws<InvalidDataException>(() => new ModelWriterContractTestPlan(document, environment,
            new ModelConvertOptions(), invalidTarget));

        var explicitOptions =
            new ModelConvertOptions(layers: new ModelLayerSelection(ModelLayerSelectionMode.Explicit, ["missing"]));
        Assert.Throws<InvalidDataException>(() =>
            new ModelWriterContractTestPlan(document, environment, explicitOptions));
    }

    /// <summary>A completed report must account for the same exact planned feature identities.</summary>
    /// <param name="change">The final report's identity mismatch.</param>
    [Theory]
    [InlineData("lost")]
    [InlineData("added")]
    [InlineData("feature")]
    [InlineData("target")]
    public async Task WriteRejectsLostAddedOrSubstitutedFeatureRows(string change)
    {
        var planned = new ModelFidelityReport([FidelityRow("first"), FidelityRow("second")]);
        var request = Request(planned);
        var finalRows = new List<ModelFidelityRow>
        {
            FidelityRow("first", ModelFidelityOutcome.Exact),
            FidelityRow("second", ModelFidelityOutcome.Converted)
        };
        switch (change)
        {
            case "lost": finalRows.RemoveAt(1); break;
            case "added": finalRows.Add(FidelityRow("unplanned", ModelFidelityOutcome.Exact)); break;
            case "feature": finalRows[0] = FidelityRow("unplanned", ModelFidelityOutcome.Exact); break;
            case "target":
                finalRows[0] = FidelityRow("first", ModelFidelityOutcome.Exact,
                    new SceneElementRef(SceneElementKind.Node, 0)); break;
        }

        var writer = new ModelWriterContractTestWriter
        {
            OnWrite = (supplied, _) => Task.FromResult(new ModelWriteResult(ModelItemOutcome.Converted,
                supplied.OutputPath, 123, new ModelFidelityReport(finalRows)))
        };

        await Assert.ThrowsAsync<InvalidDataException>(() => new ModelWriterRegistry([writer])
            .WriteAsync(request, TestContext.Current.CancellationToken));
        Assert.Same(request, writer.LastWriteRequest);
        Assert.Equal(1, writer.WriteCalls);
    }

    /// <summary>A writer cannot report a successful commit to an unplanned destination.</summary>
    [Fact]
    public async Task WriteRejectsSubstitutedDestination()
    {
        var request = Request(new ModelFidelityReport([]));
        var writer = new ModelWriterContractTestWriter
        {
            OnWrite = (supplied, _) => Task.FromResult(new ModelWriteResult(ModelItemOutcome.Converted,
                Path.Combine(Path.GetTempPath(), "unplanned-destination.glb"), 123, supplied.Plan.Fidelity))
        };

        await Assert.ThrowsAsync<InvalidDataException>(() => new ModelWriterRegistry([writer])
            .WriteAsync(request, TestContext.Current.CancellationToken));
        Assert.Equal(1, writer.WriteCalls);
    }

    /// <summary>Pre-cancellation prevents writer entry and retains the original caller token.</summary>
    [Fact]
    public async Task WritePreCancellationDoesNotDispatch()
    {
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        var writer = new ModelWriterContractTestWriter();
        var request = Request(new ModelFidelityReport([]));

        var error = await Assert.ThrowsAnyAsync<OperationCanceledException>(() => new ModelWriterRegistry([writer])
            .WriteAsync(request, cancellation.Token));
        Assert.Equal(cancellation.Token, error.CancellationToken);
        Assert.Equal(0, writer.WriteCalls);
        Assert.Null(writer.LastWriteRequest);
    }

    /// <summary>A committed result wins a completion race with cancellation, retaining all resolved feature identities.</summary>
    [Fact]
    public async Task CommittedWriteWinsLaterCancellationAndAllowsReportReordering()
    {
        using var cancellation = new CancellationTokenSource();
        var request = Request(new ModelFidelityReport([FidelityRow("first"), FidelityRow("second")]));
        var expected = new ModelWriteResult(ModelItemOutcome.Converted, request.OutputPath, 123,
            new ModelFidelityReport([
                FidelityRow("second", ModelFidelityOutcome.Converted),
                FidelityRow("first", ModelFidelityOutcome.Exact)
            ]));
        var writer = new ModelWriterContractTestWriter
        {
            OnWrite = (supplied, token) =>
            {
                Assert.Same(request, supplied);
                Assert.Same(request.Plan, supplied.Plan);
                Assert.Equal(cancellation.Token, token);
                cancellation.Cancel();
                return Task.FromResult(expected);
            }
        };

        var result = await new ModelWriterRegistry([writer]).WriteAsync(request, cancellation.Token);
        Assert.True(cancellation.IsCancellationRequested);
        Assert.Same(expected, result);
        Assert.Equal(ModelItemOutcome.Converted, result.Outcome);
        Assert.Equal(0, result.Fidelity.PendingCount);
        Assert.Equal(1, writer.WriteCalls);
    }

    /// <summary>Dispatch preserves a writer failure rather than manufacturing a successful or skipped result.</summary>
    [Fact]
    public async Task WritePreservesOriginalFailure()
    {
        var expected = new IOException("Synthetic staging failure.");
        var writer = new ModelWriterContractTestWriter
        {
            OnWrite = (_, _) => Task.FromException<ModelWriteResult>(expected)
        };

        var actual = await Assert.ThrowsAsync<IOException>(() => new ModelWriterRegistry([writer])
            .WriteAsync(Request(new ModelFidelityReport([])), TestContext.Current.CancellationToken));
        Assert.Same(expected, actual);
        Assert.Equal(1, writer.WriteCalls);
    }

    /// <summary>Creates an exact-document feature whose classification may still await write-time evidence.</summary>
    /// <param name="feature">The ordinal feature-instance key.</param>
    /// <param name="outcome">The established outcome, if any.</param>
    /// <param name="target">The target; null selects the existing document root.</param>
    /// <returns>A small feature row.</returns>
    private static ModelFidelityRow FidelityRow(string feature, ModelFidelityOutcome? outcome = null,
        SceneElementRef? target = null)
    {
        return new ModelFidelityRow(target ?? new SceneElementRef(SceneElementKind.Document), feature, outcome,
            "fixture",
            "Fixture feature handling.");
    }

    /// <summary>Creates a request with valid document-root features and no external resources.</summary>
    /// <param name="fidelity">The exact planned rows.</param>
    /// <returns>An admitted source-bound request.</returns>
    private static ModelWriteRequest Request(ModelFidelityReport fidelity)
    {
        return new ModelWriteRequest(new ModelWriterContractTestPlan(Document(),
                new ModelWriterContractTestEnvironment(), new ModelConvertOptions(), fidelity),
            Path.Combine(Path.GetTempPath(), "model-contract.glb"));
    }

    /// <summary>Creates value-equivalent independent source snapshots so identity substitution remains observable.</summary>
    /// <returns>A small document with the same declared source identity each time.</returns>
    private static ModelDocument Document()
    {
        return new ModelDocument("fixture", "same display name", [], [], [], sourceIdentity: "same-source");
    }
}
