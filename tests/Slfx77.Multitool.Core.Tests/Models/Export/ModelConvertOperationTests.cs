using System.Text.Json;
using Slfx77.Multitool.Core.Browsing;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Core.Models.Sources;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks the shared serial executor against real input streams, output files and per-item ownership boundaries.</summary>
public sealed class ModelConvertOperationTests : IDisposable
{
    private readonly string _directory = Path.GetFullPath(Path.Combine(Path.GetTempPath(),
        "multitool-model-convert-" + Guid.NewGuid().ToString("N")));

    /// <summary>Deletes only this test instance's checked, unique temporary directory.</summary>
    public void Dispose()
    {
        var relative = Path.GetRelativePath(Path.GetFullPath(Path.GetTempPath()), _directory);
        Assert.False(Path.IsPathRooted(relative));
        Assert.StartsWith("multitool-model-convert-", relative, StringComparison.Ordinal);
        Assert.DoesNotContain(Path.DirectorySeparatorChar.ToString(), relative, StringComparison.Ordinal);
        Assert.DoesNotContain(Path.AltDirectorySeparatorChar.ToString(), relative, StringComparison.Ordinal);
        if (Directory.Exists(_directory))
        {
            Directory.Delete(_directory, true);
        }
    }

    /// <summary>Execution cannot substitute another registry after planning validated different writer implementations.</summary>
    [Fact]
    public void DifferentExecutionWriterRegistryIsRejectedBeforeAnyDispatch()
    {
        var writer = Writer([]);
        var planningWriters = new ModelWriterRegistry([writer]);
        var executionWriters = new ModelWriterRegistry([writer]);
        var planner =
            new ModelOutputPlanner(new ModelSourceRegistry([new ModelConversionTestReader()]), planningWriters);
        var memory = new ModelMemoryGate(() =>
            throw new InvalidOperationException("Construction must not observe memory."));

        var failure =
            Assert.Throws<ArgumentException>(() => new ModelConvertOperation(planner, executionWriters, memory));

        Assert.Equal("writers", failure.ParamName);
        Assert.Equal(0, writer.PreflightCalls);
        Assert.Equal(0, writer.PlanCalls);
        Assert.Equal(0, writer.WriteCalls);
        Assert.False(Directory.Exists(_directory));
    }

    /// <summary>An expired admission wait leaves both the waiting item and later work NotAttempted without full reads.</summary>
    [Fact]
    public async Task AdmissionTimeoutRetainsNotAttemptedOutcomes()
    {
        await using var source = new ModelOutputTestSource();
        var inputs = new[] { Input(source, "a.nif"), Input(source, "b.nif") };
        var clock = new ModelMemoryTimeProvider();
        var writer = Writer([]);
        var writers = new ModelWriterRegistry([writer]);
        var reader = new ModelConversionTestReader();
        var operation = new ModelConvertOperation(new ModelOutputPlanner(new ModelSourceRegistry([reader]), writers),
            writers,
            new ModelMemoryGate(() => new ModelMemorySample(3L * 1024 * 1024 * 1024), clock), clock);
        var request = new ModelConvertRequest(new ModelOutputRequest(inputs, At("output")),
            _ => throw new InvalidOperationException("An unadmitted item must not create a cache."), Estimate);
        var running = operation.ExecuteAsync(request, TestContext.Current.CancellationToken);
        for (var index = 0; index < 12; index++)
        {
            await clock.WaitForTimerAsync(TestContext.Current.CancellationToken);
            clock.Advance(TimeSpan.FromSeconds(5));
        }

        var result = await running;

        Assert.Equal(1, result.ExitCode);
        Assert.True(result.MemoryStopped);
        Assert.All(result.Items, item => Assert.Equal(ModelItemOutcome.NotAttempted, item.Outcome));
        Assert.Equal(TimeSpan.FromSeconds(60), result.Items[0].Memory!.AdmissionWait);
        Assert.Empty(reader.Reads);
        Assert.Equal(0, writer.WriteCalls);
        Assert.Equal(2, source.Opened.Count);
        Assert.False(Directory.Exists(_directory));
    }

    /// <summary>Execution deletes exact observed orphan stages only under overwrite, retaining unrelated temporary files.</summary>
    /// <param name="overwrite">Whether the user authorized replacement and exact orphan cleanup.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task OrphanCleanupHonorsOverwriteAndExactStagingPattern(bool overwrite)
    {
        await using var source = new ModelOutputTestSource();
        var input = Input(source, "a.nif");
        Directory.CreateDirectory(At("output"));
        var orphan = At("output/.a.glb.0123456789abcdef0123456789abcdef.tmp");
        var unrelated = At("output/.a.glb.unrelated.tmp");
        await File.WriteAllTextAsync(orphan, "orphan", TestContext.Current.CancellationToken);
        await File.WriteAllTextAsync(unrelated, "unrelated", TestContext.Current.CancellationToken);
        var request = new ModelConvertRequest(
            new ModelOutputRequest([input], At("output"), new ModelConvertOptions(overwrite: overwrite)),
            _ => new ModelConversionTestCache("a", []), Estimate);
        var result = await Operation(new ModelConversionTestReader(), Writer([]))
            .ExecuteAsync(request, TestContext.Current.CancellationToken);

        Assert.Equal(0, result.ExitCode);
        Assert.Equal(ModelItemOutcome.Converted, Assert.Single(result.Items).Outcome);
        Assert.Equal(!overwrite, File.Exists(orphan));
        Assert.Equal("unrelated", await File.ReadAllTextAsync(unrelated, TestContext.Current.CancellationToken));
        Assert.Single(result.Plan.Warnings, issue => issue.Code == "orphaned-stage");
    }

    /// <summary>Each exact occurrence has one full read, write and fresh retired cache before the next item begins.</summary>
    [Fact]
    public async Task ConversionIsSerialAndPreservesExactReaderAndWriterDependencies()
    {
        await using var source = new ModelOutputTestSource();
        var first = ModelInputItem.File(source.Add("a.nif", occurrence: "archive:17"), At("input/a.nif"));
        var second = ModelInputItem.File(source.Add("b.nif", occurrence: "archive:18"), At("input/b.nif"));
        var events = new List<string>();
        var caches = new List<ModelConversionTestCache>();
        var options = new ModelConvertOptions(scale: 2,
            writerOptions: new Dictionary<string, string> { ["axis"] = "source" });
        var reader = new ModelConversionTestReader();
        ModelCompanionResolver companions = (_, _, token) =>
        {
            token.ThrowIfCancellationRequested();
            return ValueTask.FromResult<IReadOnlyList<ModelSourceItem>>([]);
        };
        reader.OnRead = (item, context, token) =>
        {
            Assert.Same(item, context.Item);
            Assert.Same(source, item.Source);
            Assert.Same(caches[^1], context.CacheScope);
            Assert.Same(companions, context.CompanionResolver);
            Assert.Equal(ModelNativeDetail.Metadata, context.NativeDetail);
            Assert.Equal("preserved", context.AppOptions["variant"]);
            Assert.All(caches.Take(caches.Count - 1), cache => Assert.Equal(1, cache.DisposeCalls));
            events.Add("read:" + item.Reference.Path);
            return ModelConversionTestReader.ReadModel(item, context, token);
        };
        var writer = Writer(events);
        writer.OnPlan = (document, environment, actualOptions, token) =>
        {
            Assert.Same(options, actualOptions);
            Assert.Equal("source", environment.Options["axis"]);
            return new ModelWriterContractTestPlan(document, environment, actualOptions, Fidelity(), token);
        };
        var request = new ModelConvertRequest(new ModelOutputRequest([second, first], At("output"), options), input =>
            {
                var cache = new ModelConversionTestCache(input.Source.Reference.Path, events);
                caches.Add(cache);
                return cache;
            }, Estimate, appOptions: new Dictionary<string, string> { ["variant"] = "preserved" },
            companionResolver: companions);

        var result = await Operation(reader, writer).ExecuteAsync(request, TestContext.Current.CancellationToken);

        Assert.Equal(0, result.ExitCode);
        Assert.All(result.Items, item => Assert.Equal(ModelItemOutcome.Converted, item.Outcome));
        Assert.Equal([
            "cache:a.nif", "read:a.nif", "write:a.nif", "dispose:a.nif",
            "cache:b.nif", "read:b.nif", "write:b.nif", "dispose:b.nif"
        ], events);
        Assert.Same(first.Source, reader.Reads[0].Item);
        Assert.Same(second.Source, reader.Reads[1].Item);
        Assert.All(reader.Reads, read => Assert.False(read.Context.Input.CanRead));
        Assert.All(caches, cache => Assert.Equal(1, cache.DisposeCalls));
        Assert.Equal(4, source.Opened.Count);
        Assert.Equal(4, source.StreamDisposals);
        Assert.Equal(0, source.SourceDisposals);
        Assert.Equal(1, writer.PreflightCalls);
        Assert.Equal(2, writer.PlanCalls);
        Assert.Equal(2, writer.WriteCalls);
        Assert.True(File.Exists(At("output/a.glb")));
        Assert.True(File.Exists(At("output/b.glb")));
    }

    /// <summary>A preexisting output prevents every payload open, memory estimate and cache factory call for that source.</summary>
    [Fact]
    public async Task ExistingOutputSkipsBeforeProbeEstimateAndCacheCreation()
    {
        await using var source = new ModelOutputTestSource();
        var input = ModelInputItem.File(source.Add("a.nif"), At("input/a.nif"));
        Directory.CreateDirectory(At("output"));
        await File.WriteAllTextAsync(At("output/a.glb"), "original", TestContext.Current.CancellationToken);
        var reader = new ModelConversionTestReader();
        var writer = Writer([]);
        var request = new ModelConvertRequest(new ModelOutputRequest([input], At("output")),
            _ => throw new InvalidOperationException("Skipped source must not create a cache."),
            _ => throw new InvalidOperationException("Skipped source must not estimate memory."));

        var result = await Operation(reader, writer).ExecuteAsync(request, TestContext.Current.CancellationToken);

        Assert.Equal(0, result.ExitCode);
        Assert.Equal(ModelItemOutcome.Skipped, Assert.Single(result.Items).Outcome);
        Assert.Empty(source.Opened);
        Assert.Empty(reader.Reads);
        Assert.Equal(0, writer.WriteCalls);
        Assert.Equal("original",
            await File.ReadAllTextAsync(At("output/a.glb"), TestContext.Current.CancellationToken));
    }

    /// <summary>Export retains the caller's source lease across browser replacement and never disposes that borrowed owner.</summary>
    [Fact]
    public async Task BrowserReplacementDoesNotRetireTheExportSourceBeforeCallerRelease()
    {
        var source = new ModelOutputTestSource();
        var native = source.Add("a.nif", occurrence: "resource:language:1041");
        await using var browser = new BrowserSession();
        await browser.ReplaceAsync(source, TestContext.Current.CancellationToken);
        await using var lease = browser.AcquireCurrent()!;
        await browser.ReplaceAsync(new ModelOutputTestSource(), TestContext.Current.CancellationToken);
        var input = ModelInputItem.File(native, At("input/a.nif"));
        var reader = new ModelConversionTestReader();
        var result = await Operation(reader, Writer([]))
            .ExecuteAsync(Request([input]), TestContext.Current.CancellationToken);

        Assert.Equal(0, result.ExitCode);
        Assert.Same(lease.Snapshot.Source, Assert.Single(reader.Reads).Item.Source);
        Assert.All(source.Opened, reference => Assert.Same(native.Reference, reference));
        Assert.Equal(2, source.StreamDisposals);
        Assert.Equal(0, source.SourceDisposals);
        await lease.DisposeAsync();
        Assert.Equal(1, source.SourceDisposals);
        Assert.Equal(["stream", "stream", "source"], source.Events);
    }

    /// <summary>Read and writer failures are per-item outcomes; later successes survive and every cache is retired.</summary>
    [Fact]
    public async Task ItemFailuresPreserveSuccessfulOutputsAndContinueSerially()
    {
        await using var source = new ModelOutputTestSource();
        var inputs = new[]
            { Input(source, "a.nif"), Input(source, "b.nif"), Input(source, "c.nif"), Input(source, "d.nif") };
        var events = new List<string>();
        var reader = new ModelConversionTestReader
        {
            OnRead = (item, context, token) => item.Reference.Path == "b.nif"
                ? throw new InvalidDataException("Broken b header.")
                : ModelConversionTestReader.ReadModel(item, context, token)
        };
        var writer = Writer(events);
        var write = writer.OnWrite!;
        writer.OnWrite = (request, token) => request.Plan.Document.Name == "c.nif"
            ? throw new IOException("Cannot publish c.")
            : write(request, token);

        var result = await Operation(reader, writer)
            .ExecuteAsync(Request(inputs, events), TestContext.Current.CancellationToken);

        Assert.Equal(1, result.ExitCode);
        Assert.Equal(
            [ModelItemOutcome.Converted, ModelItemOutcome.Failed, ModelItemOutcome.Failed, ModelItemOutcome.Converted],
            result.Items.Select(item => item.Outcome));
        Assert.Contains("Broken b header", result.Items[1].Reason, StringComparison.Ordinal);
        Assert.Contains("Cannot publish c", result.Items[2].Reason, StringComparison.Ordinal);
        Assert.True(File.Exists(At("output/a.glb")));
        Assert.True(File.Exists(At("output/d.glb")));
        Assert.False(File.Exists(At("output/b.glb")));
        Assert.False(File.Exists(At("output/c.glb")));
        Assert.Equal(4, events.Count(entry => entry.StartsWith("dispose:", StringComparison.Ordinal)));
    }

    /// <summary>A writer's committed result wins a simultaneous cancellation; subsequent sources are not fully opened.</summary>
    [Fact]
    public async Task CancellationAfterCommitKeepsConvertedOutputAndStopsRemainder()
    {
        await using var source = new ModelOutputTestSource();
        var inputs = new[] { Input(source, "a.nif"), Input(source, "b.nif") };
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var reader = new ModelConversionTestReader();
        var writer = Writer([]);
        var write = writer.OnWrite!;
        writer.OnWrite = async (request, token) =>
        {
            var committed = await write(request, token);
            cancellation.Cancel();
            return committed;
        };

        var result = await Operation(reader, writer).ExecuteAsync(Request(inputs), cancellation.Token);

        Assert.Equal(130, result.ExitCode);
        Assert.True(result.Canceled);
        Assert.Equal(ModelItemOutcome.Converted, result.Items[0].Outcome);
        Assert.Equal(ModelItemOutcome.Canceled, result.Items[1].Outcome);
        Assert.Single(reader.Reads);
        Assert.Equal(1, writer.WriteCalls);
        Assert.True(File.Exists(At("output/a.glb")));
        Assert.False(File.Exists(At("output/b.glb")));
    }

    /// <summary>A canceled reader retires its cache and stream and prevents remaining full reads.</summary>
    [Fact]
    public async Task CancellationDuringReadRetiresActiveResourcesAndStopsRemainder()
    {
        await using var source = new ModelOutputTestSource();
        var inputs = new[] { Input(source, "a.nif"), Input(source, "b.nif") };
        var events = new List<string>();
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var reader = new ModelConversionTestReader
        {
            OnRead = (_, _, token) =>
            {
                cancellation.Cancel();
                token.ThrowIfCancellationRequested();
                throw new InvalidOperationException("The canceled reader must not continue.");
            }
        };
        var writer = Writer(events);

        var result = await Operation(reader, writer).ExecuteAsync(Request(inputs, events), cancellation.Token);

        Assert.Equal(130, result.ExitCode);
        Assert.True(result.Canceled);
        Assert.Equal(ModelItemOutcome.Canceled, result.Items[0].Outcome);
        Assert.Equal(ModelItemOutcome.Canceled, result.Items[1].Outcome);
        Assert.Equal(["cache:a.nif", "dispose:a.nif"], events);
        Assert.Single(reader.Reads);
        Assert.False(reader.Reads[0].Context.Input.CanRead);
        Assert.Equal(0, writer.WriteCalls);
    }

    /// <summary>A cache retirement failure cannot relabel a committed output but makes the batch fail and halts unsafe reuse.</summary>
    [Fact]
    public async Task CleanupFailurePreservesCommittedResultAndStopsRemainingItems()
    {
        await using var source = new ModelOutputTestSource();
        var inputs = new[] { Input(source, "a.nif"), Input(source, "b.nif") };
        var events = new List<string>();
        var cache = new ModelConversionTestCache("a.nif", events)
            { DisposeFailure = new IOException("Cache retirement failed.") };
        var request = new ModelConvertRequest(new ModelOutputRequest(inputs, At("output")), _ => cache, Estimate);
        var reader = new ModelConversionTestReader();

        var result = await Operation(reader, Writer(events))
            .ExecuteAsync(request, TestContext.Current.CancellationToken);

        Assert.Equal(1, result.ExitCode);
        Assert.Equal(ModelItemOutcome.Converted, result.Items[0].Outcome);
        Assert.Contains("Cache retirement failed", result.Items[0].CleanupFailure, StringComparison.Ordinal);
        Assert.Equal(ModelItemOutcome.NotAttempted, result.Items[1].Outcome);
        Assert.Single(reader.Reads);
        Assert.Equal(1, cache.DisposeCalls);
        Assert.Same(cache, result.Items[0].UnretiredCache);
        Assert.Null(result.Items[0].UnretiredInput);
        Assert.True(File.Exists(At("output/a.glb")));
        Assert.False(File.Exists(At("output/b.glb")));
    }

    /// <summary>A reused cache scope fails the later item without reopening its source or disposing the same scope twice.</summary>
    [Fact]
    public async Task ReusedCacheScopeFailsSecondItemWithoutDoubleRetirement()
    {
        await using var source = new ModelOutputTestSource();
        var inputs = new[] { Input(source, "a.nif"), Input(source, "b.nif") };
        var events = new List<string>();
        var cache = new ModelConversionTestCache("shared", events);
        var request = new ModelConvertRequest(new ModelOutputRequest(inputs, At("output")), _ => cache, Estimate);
        var reader = new ModelConversionTestReader();
        var writer = Writer(events);

        var result = await Operation(reader, writer).ExecuteAsync(request, TestContext.Current.CancellationToken);

        Assert.Equal(1, result.ExitCode);
        Assert.Equal(ModelItemOutcome.Converted, result.Items[0].Outcome);
        Assert.Equal(ModelItemOutcome.Failed, result.Items[1].Outcome);
        Assert.Contains("reused a model cache scope", result.Items[1].Reason, StringComparison.Ordinal);
        Assert.Null(result.Items[1].CleanupFailure);
        Assert.Null(result.Items[1].UnretiredCache);
        Assert.Equal(1, cache.DisposeCalls);
        Assert.Single(reader.Reads);
        Assert.Equal(1, writer.WriteCalls);
        Assert.Equal(3, source.Opened.Count);
        Assert.True(File.Exists(At("output/a.glb")));
        Assert.False(File.Exists(At("output/b.glb")));
    }

    /// <summary>Unsupported writer admission preserves source coverage and does not invent output fidelity or write a file.</summary>
    [Fact]
    public async Task WriterAdmissionRejectionIsUnsupportedForExplicitInput()
    {
        await using var source = new ModelOutputTestSource();
        var input = Input(source, "a.nif");
        var events = new List<string>();
        var reader = new ModelConversionTestReader();
        var writer = Writer(events);
        writer.OnPlan = (_, _, _, _) =>
            throw new NotSupportedException("This writer cannot preserve the source deformation.");

        var result = await Operation(reader, writer)
            .ExecuteAsync(Request([input], events), TestContext.Current.CancellationToken);

        Assert.Equal(1, result.ExitCode);
        var item = Assert.Single(result.Items);
        Assert.Equal(ModelItemOutcome.Unsupported, item.Outcome);
        Assert.Contains("cannot preserve the source deformation", item.Reason, StringComparison.Ordinal);
        Assert.NotNull(item.Coverage);
        Assert.Equal(3, item.Coverage.Total);
        Assert.Null(item.Fidelity);
        Assert.Equal(0, item.BytesWritten);
        Assert.Single(reader.Reads);
        Assert.Equal(1, writer.PlanCalls);
        Assert.Equal(0, writer.WriteCalls);
        Assert.Equal(["cache:a.nif", "dispose:a.nif"], events);
        Assert.False(File.Exists(At("output/a.glb")));
    }

    /// <summary>Global path errors prohibit memory estimates, source probes, cache creation and writes.</summary>
    [Fact]
    public async Task GlobalPlanErrorDoesNotBeginExecution()
    {
        await using var source = new ModelOutputTestSource();
        var inputs = new[] { Input(source, "a.nif"), Input(source, "a.glb") };
        var reader = new ModelConversionTestReader();
        var writer = Writer([]);
        var request = new ModelConvertRequest(new ModelOutputRequest(inputs, At("output")),
            _ => throw new InvalidOperationException("A global plan error cannot create a cache."),
            _ => throw new InvalidOperationException("A global plan error cannot estimate memory."));

        var result = await Operation(reader, writer).ExecuteAsync(request, TestContext.Current.CancellationToken);

        Assert.Equal(2, result.ExitCode);
        Assert.False(result.Plan.CanExecute);
        Assert.Empty(source.Opened);
        Assert.Empty(reader.Reads);
        Assert.Equal(0, writer.WriteCalls);
        Assert.False(Directory.Exists(_directory));
    }

    /// <summary>
    ///     Explicit unsupported input is a failure while unrecognized directory members are ordinary non-model
    ///     accounting.
    /// </summary>
    /// <param name="explicitInput">Whether the user explicitly named this input.</param>
    /// <param name="unsupported">Whether content identifies an unsupported model revision.</param>
    /// <param name="exitCode">The required shared compatibility exit code.</param>
    [Theory]
    [InlineData(true, true, 1)]
    [InlineData(true, false, 1)]
    [InlineData(false, true, 0)]
    [InlineData(false, false, 0)]
    public async Task UnrecognizedOutcomeUsesOriginalInputIntent(bool explicitInput, bool unsupported, int exitCode)
    {
        await using var source = new ModelOutputTestSource();
        var native = source.Add("a.nif", unsupported ? "UNS1"u8.ToArray() : "text"u8.ToArray());
        var input = explicitInput
            ? ModelInputItem.File(native, At("input/a.nif"))
            : ModelInputItem.DirectoryFile(native, At("input"), "a.nif");
        var writer = Writer([]);
        var reader = new ModelConversionTestReader();
        var request = new ModelConvertRequest(new ModelOutputRequest([input], At("output")),
            _ => throw new InvalidOperationException("An unsupported item cannot create a cache."),
            _ => throw new InvalidOperationException("An unsupported item cannot estimate memory."));

        var result = await Operation(reader, writer).ExecuteAsync(request, TestContext.Current.CancellationToken);

        Assert.Equal(exitCode, result.ExitCode);
        Assert.Equal(unsupported ? ModelItemOutcome.Unsupported : ModelItemOutcome.NotAModel,
            Assert.Single(result.Items).Outcome);
        Assert.Empty(reader.Reads);
        Assert.Equal(0, writer.WriteCalls);
    }

    /// <summary>
    ///     The optional streamed report preserves complete census and feature evidence while returned results retain only
    ///     totals.
    /// </summary>
    [Fact]
    public async Task ReportContainsDetailedCensusAndFidelityForEveryConvertedItem()
    {
        await using var source = new ModelOutputTestSource();
        var inputs = new[] { Input(source, "a.nif"), Input(source, "b.nif") };
        var request = new ModelConvertRequest(
            new ModelOutputRequest(inputs, At("output"), reportPath: At("reports/conversion.json")),
            input => new ModelConversionTestCache(input.RelativePath, []), Estimate);

        var result = await Operation(new ModelConversionTestReader(), Writer([]))
            .ExecuteAsync(request, TestContext.Current.CancellationToken);

        Assert.Equal(0, result.ExitCode);
        Assert.Null(result.ReportFailure);
        Assert.Equal(At("reports/conversion.json"), result.ReportPath);
        await using var report = File.OpenRead(result.ReportPath!);
        using var json =
            await JsonDocument.ParseAsync(report, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(0, json.RootElement.GetProperty("exitCode").GetInt32());
        var items = json.RootElement.GetProperty("items").EnumerateArray().ToArray();
        Assert.Equal(2, items.Length);
        foreach (var item in items)
        {
            var coverage = item.GetProperty("coverage");
            Assert.Equal(3, coverage.GetProperty("total").GetInt32());
            Assert.Equal(["block:0", "block:1", "block:2"], coverage.GetProperty("elements").EnumerateArray()
                .Select(element => element.GetProperty("identity").GetString()));
            Assert.Equal("Opaque extension retained verbatim.",
                coverage.GetProperty("classifications")[1].GetProperty("reason").GetString());
            Assert.Equal("The source record is malformed.",
                coverage.GetProperty("classifications")[2].GetProperty("reason").GetString());
            var fidelity = Assert.Single(item.GetProperty("fidelity").GetProperty("rows").EnumerateArray());
            Assert.Equal("source.identity", fidelity.GetProperty("featureId").GetString());
            Assert.Equal("Exact source occurrence retained.", fidelity.GetProperty("description").GetString());
        }

        Assert.All(result.Items, item =>
        {
            Assert.NotNull(item.Coverage);
            Assert.Equal(3, item.Coverage.Total);
            Assert.Equal(1, item.Coverage.Typed);
            Assert.Equal(1, item.Coverage.NativeOnly);
            Assert.Equal(1, item.Coverage.Dropped);
            Assert.NotNull(item.Fidelity);
            Assert.Equal(1, item.Fidelity.Count(ModelFidelityOutcome.Exact));
        });
    }

    /// <summary>A report publication failure is independently reported after preserving successful model output.</summary>
    [Fact]
    public async Task ReportPublicationFailureDoesNotDiscardConvertedOutput()
    {
        await using var source = new ModelOutputTestSource();
        var input = Input(source, "a.nif");
        var writer = Writer([]);
        Directory.CreateDirectory(_directory);
        await File.WriteAllTextAsync(At("reports"), "Parent is a file.", TestContext.Current.CancellationToken);
        var request = new ModelConvertRequest(
            new ModelOutputRequest([input], At("output"), reportPath: At("reports/report.json")),
            _ => new ModelConversionTestCache("a", []), Estimate);

        var result = await Operation(new ModelConversionTestReader(), writer)
            .ExecuteAsync(request, TestContext.Current.CancellationToken);

        Assert.Equal(1, result.ExitCode);
        Assert.Equal(ModelItemOutcome.Converted, Assert.Single(result.Items).Outcome);
        Assert.NotNull(result.ReportFailure);
        Assert.Null(result.ReportPath);
        Assert.True(File.Exists(At("output/a.glb")));
    }

    /// <summary>A failed platform memory observation halts the batch before full reading without fabricating availability.</summary>
    [Fact]
    public async Task MemoryObservationFailureStopsBeforeFullReadsAndCacheCreation()
    {
        await using var source = new ModelOutputTestSource();
        var inputs = new[] { Input(source, "a.nif"), Input(source, "b.nif") };
        var reader = new ModelConversionTestReader();
        var writer = Writer([]);
        var writers = new ModelWriterRegistry([writer]);
        var operation = new ModelConvertOperation(new ModelOutputPlanner(new ModelSourceRegistry([reader]), writers),
            writers,
            new ModelMemoryGate(() => throw new IOException("Memory observation unavailable.")));
        var request = new ModelConvertRequest(new ModelOutputRequest(inputs, At("output")),
            _ => throw new InvalidOperationException("Failed memory observation cannot create a cache."), Estimate);

        var result = await operation.ExecuteAsync(request, TestContext.Current.CancellationToken);

        Assert.Equal(1, result.ExitCode);
        Assert.True(result.MemoryStopped);
        Assert.Equal(ModelItemOutcome.Failed, result.Items[0].Outcome);
        Assert.Contains("Memory observation unavailable", result.Items[0].Reason, StringComparison.Ordinal);
        Assert.Equal(ModelItemOutcome.NotAttempted, result.Items[1].Outcome);
        Assert.Empty(reader.Reads);
        Assert.Equal(0, writer.WriteCalls);
        Assert.Equal(2, source.Opened.Count);
        Assert.False(Directory.Exists(_directory));
    }

    /// <summary>External job observations survive execution, retirement and streamed reporting separately from host counters.</summary>
    [Fact]
    public async Task PreservesWriterMemoryWithoutReplacingHostMemory()
    {
        await using var source = new ModelOutputTestSource();
        var input = Input(source, "a.nif");
        var memory = new ModelWriterMemoryUsage(null, 256, 512, 1024);
        var writer = Writer([]);
        var publish = writer.OnWrite!;
        writer.OnWrite = async (request, token) =>
        {
            var result = await publish(request, token);
            return new ModelWriteResult(result.Outcome, result.OutputPath, result.BytesWritten, result.Fidelity,
                result.Reason, memory);
        };
        var request = new ModelConvertRequest(
            new ModelOutputRequest([input], At("output"), reportPath: At("reports/conversion.json")),
            _ => new ModelConversionTestCache("a", []), Estimate);

        var result = await Operation(new ModelConversionTestReader(), writer)
            .ExecuteAsync(request, TestContext.Current.CancellationToken);

        Assert.Equal(0, result.ExitCode);
        var item = Assert.Single(result.Items);
        Assert.Same(memory, item.WriterMemory);
        Assert.NotNull(item.WriterMemory);
        Assert.NotNull(item.Memory);
        Assert.Equal(32L * 1024 * 1024, item.Memory.PeakPrivateBytes);
        Assert.Null(item.WriterMemory.PeakPrivateBytes);
        await using var report = File.OpenRead(result.ReportPath!);
        using var json =
            await JsonDocument.ParseAsync(report, cancellationToken: TestContext.Current.CancellationToken);
        var entry = json.RootElement.GetProperty("items")[0];
        var external = entry.GetProperty("writerMemory");
        Assert.Equal(JsonValueKind.Null, external.GetProperty("peakPrivateBytes").ValueKind);
        Assert.Equal(256, external.GetProperty("peakWorkingSetBytes").GetInt64());
        Assert.Equal(512, external.GetProperty("minimumAvailableBytes").GetInt64());
        Assert.Equal(1024, external.GetProperty("peakJobBytes").GetInt64());
        Assert.Equal(32L * 1024 * 1024, entry.GetProperty("memory").GetProperty("peakPrivateBytes").GetInt64());
    }

    /// <summary>Creates a named input with a distinct source occurrence and a stable physical mapping.</summary>
    private ModelInputItem Input(ModelOutputTestSource source, string name)
    {
        return ModelInputItem.File(source.Add(name), At("input/" + name));
    }

    /// <summary>Composes a request using fresh observable scopes and explicit source-byte estimates.</summary>
    private ModelConvertRequest Request(IEnumerable<ModelInputItem> inputs, List<string>? events = null)
    {
        return new ModelConvertRequest(new ModelOutputRequest(inputs, At("output")),
            input => new ModelConversionTestCache(input.Source.Reference.Path, events ?? []), Estimate);
    }

    /// <summary>Supplies the fixture's known source length and explicitly empty companion set.</summary>
    private static ModelMemoryEstimate Estimate(ModelInputItem input)
    {
        return new ModelMemoryEstimate(input.Source.Entry.Length!.Value, 0,
            "Fixture metadata supplies exact source bytes and no companions.");
    }

    /// <summary>Creates an operation whose memory observations are synthetic, ample and independent of machine load.</summary>
    private static ModelConvertOperation Operation(ModelConversionTestReader reader,
        ModelWriterContractTestWriter writer)
    {
        var writers = new ModelWriterRegistry([writer]);
        var planner = new ModelOutputPlanner(new ModelSourceRegistry([reader]), writers);
        return new ModelConvertOperation(planner, writers, new ModelMemoryGate(() =>
            new ModelMemorySample(128L * 1024 * 1024 * 1024,
                32L * 1024 * 1024, 64L * 1024 * 1024)));
    }

    /// <summary>Creates a real file publisher with completed fidelity evidence and observable write order.</summary>
    private static ModelWriterContractTestWriter Writer(List<string> events)
    {
        return new ModelWriterContractTestWriter
        {
            OnPlan = (document, environment, options, token) =>
                new ModelWriterContractTestPlan(document, environment, options, Fidelity(), token),
            OnWrite = async (request, token) =>
            {
                events.Add("write:" + request.Plan.Document.Name);
                Directory.CreateDirectory(Path.GetDirectoryName(request.OutputPath)!);
                var bytes = "converted model fixture"u8.ToArray();
                await File.WriteAllBytesAsync(request.OutputPath, bytes, token);
                return new ModelWriteResult(ModelItemOutcome.Converted, request.OutputPath, bytes.Length,
                    request.Plan.Fidelity);
            }
        };
    }

    /// <summary>Produces one complete exact feature row whose original evidence must survive streamed reporting.</summary>
    private static ModelFidelityReport Fidelity()
    {
        return new ModelFidelityReport([
            new ModelFidelityRow(new SceneElementRef(SceneElementKind.Document), "source.identity",
                ModelFidelityOutcome.Exact, "retained", "Exact source occurrence retained.")
        ]);
    }

    /// <summary>Maps a test-relative path beneath the uniquely owned temporary directory.</summary>
    private string At(string relative)
    {
        return Path.GetFullPath(Path.Combine(_directory, relative.Replace('/', Path.DirectorySeparatorChar)));
    }
}
