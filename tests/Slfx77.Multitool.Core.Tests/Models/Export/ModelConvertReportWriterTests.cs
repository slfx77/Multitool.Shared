using System.Text.Json;
using Slfx77.Multitool.Core.Concurrency;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Core.Models.Sources;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks report evidence, bounded writes and independent cancellation-safe finalization.</summary>
public sealed class ModelConvertReportWriterTests
{
    /// <summary>Complete source dispositions and indexed fidelity survive serialization independently of their summaries.</summary>
    [Fact]
    public async Task WritesExactOccurrenceCompleteCoverageAndFidelityEvidence()
    {
        await using var source = new ModelOutputTestSource();
        var sourceItem = source.Add("nested/same.nif", occurrence: "archive-entry:7:language:1033");
        var input = ModelInputItem.ContainerEntry(sourceItem, At("input.bsa"));
        var item = new ModelOutputItem(input, At("input/nested/same.nif.glb"), null, null, null);
        var plan = Plan([item], new ModelConvertOptions(scale: 0.5, overwrite: true,
            layers: new ModelLayerSelection(ModelLayerSelectionMode.Explicit, ["authored"]),
            writerOptions: new Dictionary<string, string> { ["quality"] = "exact" }));
        var coverage = new ModelSourceCoverage(sourceItem.Reference, "Original header block table",
            [
                new ModelSourceElement("block:0", "Node"), new ModelSourceElement("block:1", "NativeState"),
                new ModelSourceElement("block:2", "Unknown")
            ],
            [
                new ModelSourceClassification("block:2", ModelSourceCoverageKind.Dropped, "Unsupported payload"),
                new ModelSourceClassification("block:0", ModelSourceCoverageKind.Typed),
                new ModelSourceClassification("block:1", ModelSourceCoverageKind.NativeOnly, "Retained native values")
            ],
            TestContext.Current.CancellationToken);
        var fidelity = new ModelFidelityReport([
                new ModelFidelityRow(new SceneElementRef(SceneElementKind.MorphTarget, 2, 3, 4), "positions",
                    ModelFidelityOutcome.Approximated,
                    "quantization-bound", "Measured position error",
                    new ModelFidelityBounds("output position", "meters", 0.01, 0.001)),
                new ModelFidelityRow(new SceneElementRef(SceneElementKind.Material, 5), "texture", null,
                    "decode-pending", "Awaiting decoder")
            ],
            TestContext.Current.CancellationToken);
        var memory = new ModelMemoryUsage(new ModelMemoryEstimate(4096, 256, "Fixture source plus companion allowance"),
            null, 500, 6L * 1024 * 1024 * 1024, TimeSpan.FromSeconds(5));
        var result = new ModelConversionItemResult(item, ModelItemOutcome.Failed, "Texture decode failed", 0,
            new ModelCoverageSummary(coverage), new ModelFidelitySummary(fidelity), memory, TimeSpan.FromSeconds(7.5),
            "Cache retirement failed");
        using var output = new ModelReportTestStream();
        await using (var writer = new ModelConvertReportWriter(output, plan))
        {
            await writer.WriteItemAsync(new ModelConversionDetail(result, coverage, fidelity));
            Assert.True(output.Length > 0);
            await writer.CompleteAsync(Final(plan, [result]));
        }

        Assert.True(output.CanWrite);
        Assert.Empty(source.Opened);
        Assert.Equal(0, source.SourceDisposals);
        using var document = JsonDocument.Parse(output.ToArray());
        var root = document.RootElement;
        Assert.Equal(1, root.GetProperty("version").GetInt32());
        Assert.Equal(0.5, root.GetProperty("options").GetProperty("scale").GetDouble());
        Assert.Equal("Explicit", root.GetProperty("options").GetProperty("layers").GetProperty("mode").GetString());
        Assert.Equal("exact",
            root.GetProperty("options").GetProperty("writerOptions").GetProperty("quality").GetString());
        var json = root.GetProperty("items")[0];
        Assert.Equal(sourceItem.Reference.SourceId, json.GetProperty("source").GetProperty("sourceId").GetString());
        Assert.Equal(sourceItem.Reference.Path, json.GetProperty("source").GetProperty("path").GetString());
        Assert.Equal(sourceItem.Reference.OccurrenceId,
            json.GetProperty("source").GetProperty("occurrenceId").GetString());
        Assert.Equal(sourceItem.Entry.Provenance, json.GetProperty("provenance").GetString());
        Assert.Equal(input.RelativePath, json.GetProperty("relativePath").GetString());
        Assert.Equal(input.PhysicalInputPath, json.GetProperty("physicalInputPath").GetString());
        Assert.Equal("Cache retirement failed", json.GetProperty("cleanupFailure").GetString());
        var census = json.GetProperty("coverage");
        Assert.Equal(3, census.GetProperty("total").GetInt32());
        Assert.Equal(1, census.GetProperty("typed").GetInt32());
        Assert.Equal(1, census.GetProperty("nativeOnly").GetInt32());
        Assert.Equal(1, census.GetProperty("dropped").GetInt32());
        Assert.Equal("block:0", census.GetProperty("elements")[0].GetProperty("identity").GetString());
        Assert.Equal("block:2", census.GetProperty("classifications")[0].GetProperty("elementIdentity").GetString());
        Assert.Equal("Dropped", census.GetProperty("classifications")[0].GetProperty("kind").GetString());
        var feature = json.GetProperty("fidelity").GetProperty("rows")[0];
        Assert.Equal("MorphTarget", feature.GetProperty("target").GetProperty("kind").GetString());
        Assert.Equal(2, feature.GetProperty("target").GetProperty("index").GetInt32());
        Assert.Equal(3, feature.GetProperty("target").GetProperty("primitiveIndex").GetInt32());
        Assert.Equal(4, feature.GetProperty("target").GetProperty("morphTargetIndex").GetInt32());
        Assert.Equal(0.001, feature.GetProperty("bounds").GetProperty("observedError").GetDouble());
        Assert.Equal(JsonValueKind.Null,
            json.GetProperty("fidelity").GetProperty("rows")[1].GetProperty("outcome").ValueKind);
        Assert.Equal(1, json.GetProperty("fidelity").GetProperty("pending").GetInt32());
        Assert.Equal(JsonValueKind.Null, json.GetProperty("memory").GetProperty("peakPrivateBytes").ValueKind);
        Assert.Equal(5, json.GetProperty("memory").GetProperty("admissionWaitSeconds").GetDouble());
        Assert.Equal(JsonValueKind.Null, json.GetProperty("memory").GetProperty("lastCapacity").ValueKind);
        Assert.Equal(JsonValueKind.Null, json.GetProperty("memory").GetProperty("policyId").ValueKind);
        Assert.Equal(1, root.GetProperty("totals").GetProperty("Failed").GetInt64());
    }

    /// <summary>Host and writer reports distinguish actual commit tuples from physical minima and capacity requirements.</summary>
    [Fact]
    public async Task WritesAdditiveCommitPolicyWithoutRelabelingPhysicalEvidence()
    {
        const long gib = 1024L * 1024 * 1024;
        await using var source = new ModelOutputTestSource();
        var item = Item(source);
        var plan = Plan([item]);
        var admission = new SystemMemoryCapacity(2 * gib, 7 * gib, 12 * gib);
        var last = new SystemMemoryCapacity(gib, 9 * gib, 12 * gib);
        var estimate = new ModelMemoryEstimate(16, 0, "Known source length.");
        var memory = new ModelMemoryUsage(estimate, 100, 200, gib, TimeSpan.FromSeconds(5), last, 3 * gib)
        {
            AdmissionCapacity = admission
        };
        var writerMemory = new ModelWriterMemoryUsage(300, 400, gib, 500)
        {
            AdmissionCapacity = admission,
            LastCapacity = new SystemMemoryCapacity(gib, 10 * gib, 12 * gib),
            MinimumAvailableCommitBytes = 2 * gib,
            RequiredAvailableCapacityBytes = 4 * gib
        };
        var result = new ModelConversionItemResult(item, ModelItemOutcome.Converted, null, 100,
            memory: memory, writerMemory: writerMemory);
        using var output = new MemoryStream();
        await using (var writer = new ModelConvertReportWriter(output, plan))
        {
            await writer.WriteItemAsync(new ModelConversionDetail(result));
            await writer.CompleteAsync(Final(plan, [result]));
        }

        using var document = JsonDocument.Parse(output.ToArray());
        var row = document.RootElement.GetProperty("items")[0];
        var host = row.GetProperty("memory");
        Assert.Equal("windows-current-commit", host.GetProperty("policyId").GetString());
        Assert.Equal(4 * gib, host.GetProperty("estimate").GetProperty("requiredAvailableBytes").GetInt64());
        Assert.Equal(gib, host.GetProperty("minimumAvailableBytes").GetInt64());
        Assert.Equal(0L, host.GetProperty("requiredPhysicalBytes").GetInt64());
        Assert.Equal(4 * gib, host.GetProperty("requiredCommitBytes").GetInt64());
        Assert.Equal(3 * gib, host.GetProperty("minimumAvailableCommitBytes").GetInt64());
        Assert.Equal(5 * gib, host.GetProperty("admissionCapacity").GetProperty("availableCommitBytes").GetInt64());
        var tuple = host.GetProperty("lastCapacity");
        Assert.Equal(gib, tuple.GetProperty("availablePhysicalBytes").GetInt64());
        Assert.Equal(9 * gib, tuple.GetProperty("committedBytes").GetInt64());
        Assert.Equal(12 * gib, tuple.GetProperty("commitLimitBytes").GetInt64());
        Assert.True(tuple.GetProperty("usesCommitHeadroom").GetBoolean());
        var external = row.GetProperty("writerMemory");
        Assert.Equal("windows-current-commit", external.GetProperty("policyId").GetString());
        Assert.Equal(gib, external.GetProperty("minimumAvailableBytes").GetInt64());
        Assert.Equal(2 * gib, external.GetProperty("minimumAvailableCommitBytes").GetInt64());
        Assert.Equal(0L, external.GetProperty("requiredPhysicalBytes").GetInt64());
        Assert.Equal(4 * gib, external.GetProperty("requiredCommitBytes").GetInt64());
        Assert.Equal(4 * gib, external.GetProperty("requiredAvailableCapacityBytes").GetInt64());
        Assert.Equal(10 * gib, external.GetProperty("lastCapacity").GetProperty("committedBytes").GetInt64());
        Assert.Equal(300, external.GetProperty("peakPrivateBytes").GetInt64());
        Assert.Equal(500, external.GetProperty("peakJobBytes").GetInt64());
    }

    /// <summary>Canceled runs preserve terminal items and never advertise a report path before atomic publication.</summary>
    [Fact]
    public async Task FinalizesCanceledRunWithoutInventingPublishedReportPath()
    {
        await using var source = new ModelOutputTestSource();
        var item = Item(source);
        var plan = Plan([item]);
        var result = new ModelConversionItemResult(item, ModelItemOutcome.Canceled, "Canceled by caller");
        using var output = new MemoryStream();
        await using var writer = new ModelConvertReportWriter(output, plan);
        await writer.WriteItemAsync(new ModelConversionDetail(result));
        await writer.CompleteAsync(new ModelConvertResult(plan, [result], true, false, TimeSpan.FromSeconds(2),
            At("not-yet-published.json"), null, "Presentation callback failed"));

        using var document = JsonDocument.Parse(output.ToArray());
        var root = document.RootElement;
        Assert.True(root.GetProperty("canceled").GetBoolean());
        Assert.Equal(130, root.GetProperty("exitCode").GetInt32());
        Assert.Equal(1, root.GetProperty("totals").GetProperty("Canceled").GetInt64());
        Assert.Equal("Presentation callback failed", root.GetProperty("observerFailure").GetString());
        Assert.False(root.TryGetProperty("reportPath", out _));
        var json = root.GetProperty("items")[0];
        Assert.Equal(JsonValueKind.Null, json.GetProperty("source").GetProperty("occurrenceId").ValueKind);
        Assert.Equal(JsonValueKind.Null, json.GetProperty("coverage").ValueKind);
        Assert.Equal(JsonValueKind.Null, json.GetProperty("fidelity").ValueKind);
        Assert.Equal(JsonValueKind.Null, json.GetProperty("memory").ValueKind);
    }

    /// <summary>A large feature census reaches the stream in bounded chunks rather than one whole-item allocation.</summary>
    [Fact]
    public async Task FlushesLargeFeatureTablesIncrementally()
    {
        await using var source = new ModelOutputTestSource();
        var item = Item(source);
        var plan = Plan([item]);
        var rows = new List<ModelFidelityRow>();
        for (var index = 0; index < 512; index++)
        {
            rows.Add(new ModelFidelityRow(new SceneElementRef(SceneElementKind.Node, index), "node",
                ModelFidelityOutcome.Exact,
                "exact-node", new string('x', 4096)));
        }

        var fidelity = new ModelFidelityReport(rows, TestContext.Current.CancellationToken);
        var result = new ModelConversionItemResult(item, ModelItemOutcome.Converted, null, 100,
            fidelity: new ModelFidelitySummary(fidelity));
        using var output = new ModelReportTestStream();
        await using var writer = new ModelConvertReportWriter(output, plan);
        await writer.WriteItemAsync(new ModelConversionDetail(result, Fidelity: fidelity));

        Assert.True(output.Length > 2 * 1024 * 1024);
        Assert.True(output.WriteCount > 20);
        Assert.InRange(output.MaximumWriteBytes, 1, 80 * 1024);
        await writer.CompleteAsync(Final(plan, [result]));
        using var document = JsonDocument.Parse(output.ToArray());
        Assert.Equal(512, document.RootElement.GetProperty("items")[0].GetProperty("fidelity")
            .GetProperty("rows").GetArrayLength());
    }

    /// <summary>A summary without detailed evidence is explicit and cannot masquerade as a complete empty census.</summary>
    [Fact]
    public async Task SummaryOnlyEvidenceKeepsMissingRowsExplicit()
    {
        await using var source = new ModelOutputTestSource();
        var item = Item(source);
        var plan = Plan([item]);
        var coverage = new ModelSourceCoverage(item.Input.Source.Reference, "Fixture census",
            [new ModelSourceElement("block:0", "Node")],
            [new ModelSourceClassification("block:0", ModelSourceCoverageKind.Typed)],
            TestContext.Current.CancellationToken);
        var fidelity = new ModelFidelityReport([
                new ModelFidelityRow(new SceneElementRef(SceneElementKind.Document), "document",
                    ModelFidelityOutcome.Exact, "exact", "Retained")
            ],
            TestContext.Current.CancellationToken);
        var result = new ModelConversionItemResult(item, ModelItemOutcome.Failed, "Interrupted report details",
            coverage: new ModelCoverageSummary(coverage), fidelity: new ModelFidelitySummary(fidelity));
        using var output = new MemoryStream();
        await using var writer = new ModelConvertReportWriter(output, plan);
        await writer.WriteItemAsync(new ModelConversionDetail(result));
        await writer.CompleteAsync(Final(plan, [result]));

        using var document = JsonDocument.Parse(output.ToArray());
        var json = document.RootElement.GetProperty("items")[0];
        Assert.Equal(1, json.GetProperty("coverage").GetProperty("total").GetInt32());
        Assert.Equal(JsonValueKind.Null, json.GetProperty("coverage").GetProperty("elements").ValueKind);
        Assert.Equal(JsonValueKind.Null, json.GetProperty("coverage").GetProperty("classifications").ValueKind);
        Assert.Equal(JsonValueKind.Null, json.GetProperty("fidelity").GetProperty("rows").ValueKind);
    }

    /// <summary>One finalization prevents duplicate footers or subsequently appended item objects.</summary>
    [Fact]
    public async Task RejectsCompletionAndWritesAfterCompletion()
    {
        await using var source = new ModelOutputTestSource();
        var item = Item(source);
        var plan = Plan([item]);
        var result = new ModelConversionItemResult(item, ModelItemOutcome.Skipped, "exists");
        var final = Final(plan, [result]);
        using var output = new MemoryStream();
        var writer = new ModelConvertReportWriter(output, plan);
        await writer.WriteItemAsync(new ModelConversionDetail(result));
        await writer.CompleteAsync(final);
        var length = output.Length;

        await Assert.ThrowsAsync<InvalidOperationException>(() => writer.CompleteAsync(final));
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            writer.WriteItemAsync(new ModelConversionDetail(result)).AsTask());
        Assert.Equal(length, output.Length);
        await writer.DisposeAsync();
        await writer.DisposeAsync();
        await Assert.ThrowsAsync<ObjectDisposedException>(() => writer.CompleteAsync(final));
        Assert.True(output.CanWrite);
    }

    /// <summary>A storage failure cannot be followed by a success footer or another item on the corrupt stream.</summary>
    [Fact]
    public async Task StorageFailureMakesWriterTerminalWithoutClosingOutput()
    {
        await using var source = new ModelOutputTestSource();
        var item = Item(source);
        var plan = Plan([item]);
        var result = new ModelConversionItemResult(item, ModelItemOutcome.Skipped, "exists");
        using var output = new ModelReportTestStream();
        var writer = new ModelConvertReportWriter(output, plan);
        output.FailWrites = true;
        await Assert.ThrowsAsync<IOException>(() => writer.WriteItemAsync(new ModelConversionDetail(result)).AsTask());
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            writer.WriteItemAsync(new ModelConversionDetail(result)).AsTask());
        await Assert.ThrowsAsync<InvalidOperationException>(() => writer.CompleteAsync(Final(plan, [result])));
        await writer.DisposeAsync();
        Assert.True(output.CanWrite);
        Assert.Equal(0, output.Length);
    }

    /// <summary>A constructor-time header flush failure preserves the original error and leaves its borrowed stream open.</summary>
    [Fact]
    public async Task HeaderFailureDoesNotRetryOrCloseBorrowedStream()
    {
        await using var source = new ModelOutputTestSource();
        var item = Item(source);
        var baseline = Plan([item]);
        var warnings = Enumerable.Repeat(new ModelPlanIssue("large-header", new string('x', 2048), 0), 40).ToList();
        var plan = new ModelOutputPlan(baseline.Request, [item], null, baseline.Environment, [], warnings);
        using var output = new ModelReportTestStream { FailWrites = true };
        Assert.Throws<IOException>(() => new ModelConvertReportWriter(output, plan));
        Assert.True(output.CanWrite);
        Assert.Equal(0, output.Length);
        Assert.Empty(source.Opened);
    }

    /// <summary>Creates one metadata-only planned input without opening its payload or creating directories.</summary>
    private static ModelOutputItem Item(ModelOutputTestSource source)
    {
        var input = ModelInputItem.File(source.Add("model.nif"), At("input/model.nif"));
        return new ModelOutputItem(input, At("output/model.glb"), null, null, null);
    }

    /// <summary>Creates the complete immutable plan used to exercise serialization independently of filesystem planning.</summary>
    private static ModelOutputPlan Plan(List<ModelOutputItem> items, ModelConvertOptions? options = null)
    {
        var request = new ModelOutputRequest(items.Select(item => item.Input), At("output"), options,
            At("report.json"), TestContext.Current.CancellationToken);
        return new ModelOutputPlan(request, items, null, new ModelWriterContractTestEnvironment(),
            [], [new ModelPlanIssue("fixture-warning", "A fixture warning", 0)]);
    }

    /// <summary>Creates ordinary compact final accounting without assuming report publication has already succeeded.</summary>
    private static ModelConvertResult Final(ModelOutputPlan plan, List<ModelConversionItemResult> items)
    {
        return new ModelConvertResult(plan, items, false, false, TimeSpan.FromSeconds(10), null, null);
    }

    /// <summary>Supplies absolute synthetic paths; these report tests never access them.</summary>
    private static string At(string relative)
    {
        return Path.GetFullPath(Path.Combine(Path.GetTempPath(),
            "multitool-report-fixture", relative.Replace('/', Path.DirectorySeparatorChar)));
    }
}
