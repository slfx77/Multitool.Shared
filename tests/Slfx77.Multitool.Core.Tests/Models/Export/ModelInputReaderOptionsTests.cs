using System.Text;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Core.Models.Sources;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks immutable input choices through real conversion reads, output planning and ownership retirement.</summary>
public sealed class ModelInputReaderOptionsTests : IDisposable
{
    private readonly string _directory = Path.GetFullPath(Path.Combine(Path.GetTempPath(),
        "multitool-reader-options-" + Guid.NewGuid().ToString("N")));

    /// <summary>Removes only this instance's checked temporary output directory.</summary>
    public void Dispose()
    {
        var relative = Path.GetRelativePath(Path.GetFullPath(Path.GetTempPath()), _directory);
        Assert.False(Path.IsPathRooted(relative));
        Assert.StartsWith("multitool-reader-options-", relative, StringComparison.Ordinal);
        Assert.DoesNotContain(Path.DirectorySeparatorChar.ToString(), relative, StringComparison.Ordinal);
        Assert.DoesNotContain(Path.AltDirectorySeparatorChar.ToString(), relative, StringComparison.Ordinal);
        if (Directory.Exists(_directory))
        {
            Directory.Delete(_directory, true);
        }
    }

    /// <summary>Each read selects its captured ordinal, keeps unrelated batch options and retires its own cache.</summary>
    [Fact]
    public async Task ConversionUsesCapturedItemOverridesWithoutLeakingIntoLaterReads()
    {
        await using var source = new ModelOutputTestSource();
        var supplied = new Dictionary<string, string> { ["meshOrdinal"] = "17", ["Mode"] = "item-case" };
        var plain = Input(source, "a.nif");
        var first = plain.WithReaderOptions(supplied).WithOutputRelativePath("shapes/body.mesh");
        var second = Input(source, "b.nif").WithReaderOptions(
            new Dictionary<string, string> { ["meshOrdinal"] = "23" });
        var cleared = Input(source, "c.nif").WithReaderOptions(supplied).WithReaderOptions(null);
        var ordinary = Input(source, "d.nif");
        var global = new Dictionary<string, string> { ["meshOrdinal"] = "all", ["mode"] = "batch-case" };
        var events = new List<string>();
        var caches = new List<ModelConversionTestCache>();
        var reader = new ModelConversionTestReader();
        var expected = new Dictionary<string, string>
            { ["a.nif"] = "17", ["b.nif"] = "23", ["c.nif"] = "all", ["d.nif"] = "all" };
        reader.OnRead = (item, context, token) =>
        {
            Assert.Same(item, context.Item);
            Assert.Same(source, item.Source);
            Assert.Same(caches[^1], context.CacheScope);
            Assert.Equal(expected[item.Reference.Path], context.AppOptions["meshOrdinal"]);
            Assert.Equal("batch-case", context.AppOptions["mode"]);
            Assert.Equal(item.Reference.Path == "a.nif", context.AppOptions.ContainsKey("Mode"));
            Assert.All(caches.Take(caches.Count - 1), cache => Assert.Equal(1, cache.DisposeCalls));
            return ReadSelectedModel(item, context, token);
        };
        var request = new ModelConvertRequest(new ModelOutputRequest([ordinary, second, cleared, first], At("output")),
            input =>
            {
                var cache = new ModelConversionTestCache(input.Source.Reference.Path, events);
                caches.Add(cache);
                return cache;
            }, Estimate, appOptions: global);
        supplied["meshOrdinal"] = "999";
        supplied["Mode"] = "mutated";
        global["meshOrdinal"] = "mutated";
        global["mode"] = "mutated";

        var result = await Operation(reader).ExecuteAsync(request, TestContext.Current.CancellationToken);

        Assert.Equal(0, result.ExitCode);
        Assert.All(result.Items, item => Assert.Equal(ModelItemOutcome.Converted, item.Outcome));
        Assert.Equal([first.Source, second.Source, cleared.Source, ordinary.Source],
            reader.Reads.Select(read => read.Item));
        Assert.Equal("17",
            await File.ReadAllTextAsync(At("output/shapes/body.glb"), TestContext.Current.CancellationToken));
        Assert.Equal("23", await File.ReadAllTextAsync(At("output/b.glb"), TestContext.Current.CancellationToken));
        Assert.Equal("all", await File.ReadAllTextAsync(At("output/c.glb"), TestContext.Current.CancellationToken));
        Assert.Equal("all", await File.ReadAllTextAsync(At("output/d.glb"), TestContext.Current.CancellationToken));
        Assert.Equal("all", request.AppOptions["meshOrdinal"]);
        Assert.Equal("batch-case", request.AppOptions["mode"]);
        Assert.False(request.AppOptions.ContainsKey("Mode"));
        Assert.Equal("17", first.ReaderOptions["meshOrdinal"]);
        Assert.Equal("item-case", first.ReaderOptions["Mode"]);
        Assert.Empty(plain.ReaderOptions);
        Assert.Empty(cleared.ReaderOptions);
        Assert.All(caches, cache => Assert.Equal(1, cache.DisposeCalls));
        Assert.All(reader.Reads, read => Assert.False(read.Context.Input.CanRead));
        Assert.Equal(8, source.StreamDisposals);
        Assert.Equal(0, source.SourceDisposals);
    }

    /// <summary>Individually valid option bags may fail their merged budget without stopping a later valid item.</summary>
    /// <param name="textBudget">Whether the union exceeds text rather than entry count.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task MergedBudgetFailureIsIsolatedAndLaterOutputSurvives(bool textBudget)
    {
        await using var source = new ModelOutputTestSource();
        var global = new Dictionary<string, string> { ["meshOrdinal"] = "all" };
        var overrides = new Dictionary<string, string> { ["meshOrdinal"] = "bad" };
        var value = textBudget ? new string('x', 32768) : "value";
        for (var index = 0; index < (textBudget ? 16 : 255); index++)
        {
            global.Add("global" + index, value);
        }

        for (var index = 0; index < (textBudget ? 16 : 1); index++)
        {
            overrides.Add("item" + index, value);
        }

        var first = Input(source, "a.nif").WithReaderOptions(overrides);
        var later = Input(source, "b.nif").WithReaderOptions(new Dictionary<string, string> { ["meshOrdinal"] = "23" });
        var caches = new List<ModelConversionTestCache>();
        var reader = new ModelConversionTestReader { OnRead = ReadSelectedModel };
        var request = new ModelConvertRequest(new ModelOutputRequest([first, later], At("output")),
            input =>
            {
                var cache = new ModelConversionTestCache(input.Source.Reference.Path, []);
                caches.Add(cache);
                return cache;
            }, Estimate, appOptions: global);

        var result = await Operation(reader).ExecuteAsync(request, TestContext.Current.CancellationToken);

        Assert.Equal(1, result.ExitCode);
        Assert.False(result.MemoryStopped);
        Assert.Equal(ModelItemOutcome.Failed, result.Items[0].Outcome);
        Assert.Equal(ModelItemOutcome.Converted, result.Items[1].Outcome);
        Assert.Same(later.Source, Assert.Single(reader.Reads).Item);
        Assert.False(File.Exists(At("output/a.glb")));
        Assert.Equal("23", await File.ReadAllTextAsync(At("output/b.glb"), TestContext.Current.CancellationToken));
        Assert.Equal("all", request.AppOptions["meshOrdinal"]);
        Assert.Equal(global.Count, request.AppOptions.Count);
        Assert.All(caches, cache => Assert.Equal(1, cache.DisposeCalls));
        Assert.Equal(source.Opened.Count, source.StreamDisposals);
        Assert.Equal(0, source.SourceDisposals);
    }

    /// <summary>Both fluent copies preserve every source mapping and independently clear only their selected policy.</summary>
    [Fact]
    public async Task ReaderAndOutputCopiesRetainOriginalSourceMappings()
    {
        await using var source = new ModelOutputTestSource();
        var occurrence = source.Add("actors/body.nif", occurrence: "archive:17");
        ModelInputItem[] originals =
        [
            ModelInputItem.File(occurrence, At("input/body.nif")),
            ModelInputItem.DirectoryFile(occurrence, At("input"), "actors/body.nif"),
            ModelInputItem.ContainerEntry(occurrence, At("input/archive.bin"), explicitlyNamed: true)
        ];
        foreach (var original in originals)
        {
            var configured = original.WithOutputRelativePath("shapes/part.mesh")
                .WithReaderOptions(new Dictionary<string, string> { ["meshOrdinal"] = "17" });
            var mapped = configured.WithOutputRelativePath("other/part.mesh");
            var cleared = mapped.WithReaderOptions(null);
            Assert.Same(original.Source, configured.Source);
            Assert.Same(original.Source, cleared.Source);
            Assert.Equal(original.Origin, cleared.Origin);
            Assert.Equal(original.PhysicalInputPath, cleared.PhysicalInputPath);
            Assert.Equal(original.RelativePath, cleared.RelativePath);
            Assert.Equal(original.InputDirectory, cleared.InputDirectory);
            Assert.Equal(original.ExplicitlyNamed, cleared.ExplicitlyNamed);
            Assert.Equal("other/part.mesh", cleared.OutputRelativePath);
            Assert.Equal("17", mapped.ReaderOptions["meshOrdinal"]);
            Assert.Empty(cleared.ReaderOptions);
            Assert.Null(mapped.WithOutputRelativePath(null).OutputRelativePath);
            Assert.Equal("17", mapped.WithOutputRelativePath(null).ReaderOptions["meshOrdinal"]);
            Assert.Empty(original.ReaderOptions);
            Assert.Null(original.OutputRelativePath);
        }

        var container = originals[2].WithReaderOptions(new Dictionary<string, string> { ["meshOrdinal"] = "17" })
            .WithOutputRelativePath("shapes/part.mesh");
        var result = await Operation(new ModelConversionTestReader { OnRead = ReadSelectedModel }).ExecuteAsync(
            new ModelConvertRequest(new ModelOutputRequest([container], At("output")),
                _ => new ModelConversionTestCache("container", []), Estimate), TestContext.Current.CancellationToken);
        Assert.Equal(0, result.ExitCode);
        Assert.Equal(At("output/shapes/part.glb"), Assert.Single(result.Items).Item.OutputPath);
        Assert.Equal("17",
            await File.ReadAllTextAsync(At("output/shapes/part.glb"), TestContext.Current.CancellationToken));
        Assert.Equal(0, source.SourceDisposals);
    }

    /// <summary>Declared filenames still participate in collision and original physical-source protection before probing.</summary>
    /// <param name="protectInput">Selects a physical input alias instead of two declared output aliases.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ExplicitOutputMappingsCannotBypassPlannerProtection(bool protectInput)
    {
        await using var source = new ModelOutputTestSource();
        var first = ModelInputItem.File(source.Add("a.nif"), protectInput ? At("output/part.glb") : At("input/a.nif"))
            .WithReaderOptions(new Dictionary<string, string> { ["meshOrdinal"] = "17" })
            .WithOutputRelativePath("part.mesh");
        var second = Input(source, "b.nif").WithOutputRelativePath(protectInput ? "other.mesh" : "part.obj");
        var writers = new ModelWriterRegistry([Writer()]);
        var planner = new ModelOutputPlanner(new ModelSourceRegistry([new ModelConversionTestReader()]), writers);
        var plan = await planner.PlanAsync(new ModelOutputRequest([first, second], At("output"),
            new ModelConvertOptions(overwrite: true)), TestContext.Current.CancellationToken);
        Assert.Contains(plan.Errors, issue => issue.Code == (protectInput ? "output-is-input" : "output-collision"));
        Assert.Empty(source.Opened);
        Assert.False(Directory.Exists(_directory));
    }

    /// <summary>Input snapshots enforce all existing per-bag limits before any payload or output is touched.</summary>
    /// <param name="limit">The independently exceeded option limit.</param>
    [Theory]
    [InlineData("entries")]
    [InlineData("key")]
    [InlineData("value")]
    [InlineData("text")]
    public async Task ReaderOptionsRetainExistingBagLimits(string limit)
    {
        await using var source = new ModelOutputTestSource();
        var input = Input(source, "a.nif");
        var options = new Dictionary<string, string>();
        if (limit == "key")
        {
            options.Add(new string('k', 257), "value");
        }
        else if (limit == "value")
        {
            options.Add("key", new string('v', 32769));
        }
        else
        {
            var value = limit == "text" ? new string('v', 32768) : "value";
            for (var index = 0; index < (limit == "text" ? 32 : 257); index++)
            {
                options.Add("key" + index, value);
            }
        }

        Assert.Throws<ArgumentException>(() => input.WithReaderOptions(options));
        Assert.Empty(input.ReaderOptions);
        Assert.Empty(source.Opened);
        Assert.False(Directory.Exists(_directory));
    }

    /// <summary>Repeated borrowed mappings charge aggregate option text even when their immutable strings are shared.</summary>
    [Fact]
    public async Task OutputSnapshotBoundsAggregateReaderOptionText()
    {
        await using var source = new ModelOutputTestSource();
        var sharedValue = new string('v', 32760);
        var options = Enumerable.Range(0, 32).ToDictionary(index => "key" + index, _ => sharedValue);
        var input = Input(source, "a.nif").WithReaderOptions(options);
        var characters = options.Sum(pair => pair.Key.Length + pair.Value.Length);
        var count = ModelOutputRequest.MaximumReaderOptionCharacters / characters;
        var admitted = new ModelOutputRequest(Enumerable.Repeat(input, count), At("output"));
        Assert.Equal(count, admitted.Inputs.Count);
        Assert.Throws<ArgumentException>(() =>
            new ModelOutputRequest(Enumerable.Repeat(input, count + 1), At("output")));
        Assert.Empty(source.Opened);
        Assert.False(Directory.Exists(_directory));
    }

    /// <summary>Checked directory entries fail the run for unsupported content while ordinary discovery skips it.</summary>
    /// <param name="explicitlyNamed">Whether both directory entries were explicitly selected by the caller.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ExplicitDirectoryEntriesRetainFailurePolicyThroughExecution(bool explicitlyNamed)
    {
        await using var source = new ModelOutputTestSource();
        var unsupported = source.Add("a.nif", "UNS1"u8.ToArray());
        var nonModel = source.Add("b.nif", "TEXT"u8.ToArray());
        var first = explicitlyNamed
            ? ModelInputItem.DirectoryFile(unsupported, At("input"), "a.nif", true)
            : ModelInputItem.DirectoryFile(unsupported, At("input"), "a.nif");
        var second = explicitlyNamed
            ? ModelInputItem.DirectoryFile(nonModel, At("input"), "b.nif", true)
            : ModelInputItem.DirectoryFile(nonModel, At("input"), "b.nif");
        first = first.WithReaderOptions(new Dictionary<string, string> { ["meshOrdinal"] = "17" })
            .WithOutputRelativePath("shapes/first.mesh");
        second = second.WithOutputRelativePath("shapes/second.mesh").WithReaderOptions(null);
        var reader = new ModelConversionTestReader();
        var request = new ModelConvertRequest(new ModelOutputRequest([first, second], At("output")),
            _ => throw new InvalidOperationException("Unrecognized inputs must not acquire a cache."),
            _ => throw new InvalidOperationException("Unrecognized inputs must not begin conversion admission."));

        var result = await Operation(reader).ExecuteAsync(request, TestContext.Current.CancellationToken);

        Assert.True(result.Plan.CanExecute);
        Assert.Equal(explicitlyNamed ? 1 : 0, result.ExitCode);
        Assert.Equal([ModelItemOutcome.Unsupported, ModelItemOutcome.NotAModel],
            result.Items.Select(item => item.Outcome));
        Assert.Empty(reader.Reads);
        Assert.Equal(2, source.Opened.Count);
        Assert.Equal(2, source.StreamDisposals);
        Assert.Equal(0, source.SourceDisposals);
        Assert.False(Directory.Exists(_directory));
    }

    /// <summary>Consumes a real source stream, then makes the reader's selected ordinal observable in the output document.</summary>
    private static ModelReadResult ReadSelectedModel(ModelSourceItem item, ModelReadContext context,
        CancellationToken token)
    {
        var read = ModelConversionTestReader.ReadModel(item, context, token);
        var document = new ModelDocument("fixture.model", context.AppOptions["meshOrdinal"],
            [new SceneDefinition("root", [])], [], [], sourceIdentity: item.Reference.OccurrenceId);
        return new ModelReadResult(document, read.Coverage);
    }

    /// <summary>Publishes the actual reader-selected document name to a real destination file.</summary>
    private static ModelWriterContractTestWriter Writer()
    {
        return new ModelWriterContractTestWriter
        {
            OnWrite = async (request, token) =>
            {
                Directory.CreateDirectory(Path.GetDirectoryName(request.OutputPath)!);
                var bytes = Encoding.UTF8.GetBytes(request.Plan.Document.Name);
                await File.WriteAllBytesAsync(request.OutputPath, bytes, token);
                return new ModelWriteResult(ModelItemOutcome.Converted, request.OutputPath, bytes.Length,
                    request.Plan.Fidelity);
            }
        };
    }

    /// <summary>Runs production conversion under deterministic ample memory with the existing reader/writer fixtures.</summary>
    private static ModelConvertOperation Operation(ModelConversionTestReader reader)
    {
        var writers = new ModelWriterRegistry([Writer()]);
        return new ModelConvertOperation(new ModelOutputPlanner(new ModelSourceRegistry([reader]), writers),
            writers, new ModelMemoryGate(() => new ModelMemorySample(128L * 1024 * 1024 * 1024)));
    }

    /// <summary>Declares the fixture's exact source length without additional companion allocations.</summary>
    private static ModelMemoryEstimate Estimate(ModelInputItem input)
    {
        return new ModelMemoryEstimate(input.Source.Entry.Length!.Value, 0, "Exact fixture length; no companion data.");
    }

    /// <summary>Creates a borrowed exact occurrence with its independent physical filename.</summary>
    private ModelInputItem Input(ModelOutputTestSource source, string name)
    {
        return ModelInputItem.File(source.Add(name), At("input/" + name));
    }

    /// <summary>Resolves one test path beneath this instance's owned temporary directory.</summary>
    private string At(string relative)
    {
        return Path.GetFullPath(Path.Combine(_directory, relative.Replace('/', Path.DirectorySeparatorChar)));
    }
}
