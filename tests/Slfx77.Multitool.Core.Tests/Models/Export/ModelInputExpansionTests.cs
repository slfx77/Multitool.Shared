using System.Runtime.CompilerServices;
using Slfx77.Multitool.Core.Assets;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Core.Models.Sources;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks metadata-only expansion, exact borrowed identities and bounded request snapshots.</summary>
public sealed class ModelInputExpansionTests
{
    private readonly string _directory = Path.GetFullPath(Path.Combine(Path.GetTempPath(),
        "multitool-model-expansion-" + Guid.NewGuid().ToString("N")));

    private int _sequenceDisposals;
    private int _sequenceYields;

    /// <summary>
    ///     A source prefix is removed using its own comparer while nested output paths are excluded at directory
    ///     boundaries.
    /// </summary>
    [Fact]
    public async Task DirectoryMapsPrefixAndExcludesOnlyNestedOutputSubtree()
    {
        await using var source = new ModelExpansionTestSource(StringComparer.OrdinalIgnoreCase);
        source.Add("ROOT/Models");
        var body = source.Add("root/models/actors/body.nif", "original-body");
        source.Add("root/models/out/generated.nif");
        source.Add("root/models/out/nested/generated.nif");
        var sibling = source.Add("root/models/out-other/keep.nif");
        source.Add("root/models-other/unrelated.nif");
        var root = At("input");

        var items = await CollectAsync(ModelInputExpansion.DirectoryAsync(source, root, "ROOT\\Models/",
            At("input/out"), TestContext.Current.CancellationToken));

        Assert.Equal("ROOT/Models", source.LastPrefix);
        Assert.Equal(["actors/body.nif", "out-other/keep.nif"], items.Select(item => item.RelativePath));
        Assert.Equal([body, sibling], items.Select(item => item.Source.Entry));
        Assert.Equal([At("input/actors/body.nif"), At("input/out-other/keep.nif")],
            items.Select(item => item.PhysicalInputPath));
        Assert.All(items, item =>
        {
            Assert.Equal(ModelInputOrigin.DirectoryFile, item.Origin);
            Assert.Equal(root, item.InputDirectory);
            Assert.False(item.ExplicitlyNamed);
            Assert.Same(source, item.Source.Source);
        });
        AssertMetadataOnly(source);
    }

    /// <summary>An output outside the input tree does not accidentally exclude a same-named virtual directory.</summary>
    [Fact]
    public async Task ExternalOutputLeavesAllInputMetadata()
    {
        await using var source = new ModelExpansionTestSource();
        source.Add("out/body.nif");
        source.Add("other.nif");
        var items = await CollectAsync(ModelInputExpansion.DirectoryAsync(source, At("input"),
            outputDirectory: At("input-other/out"), cancellationToken: TestContext.Current.CancellationToken));

        Assert.Equal(2, items.Count);
        AssertMetadataOnly(source);
    }

    /// <summary>A root that is also the excluded output cannot silently become an empty conversion batch.</summary>
    [Fact]
    public async Task EqualInputAndOutputRootsRejectBeforeEnumeration()
    {
        await using var source = new ModelExpansionTestSource();
        source.Add("model.nif");
        await Assert.ThrowsAsync<ArgumentException>(() => CollectAsync(ModelInputExpansion.DirectoryAsync(source,
            At("input"), outputDirectory: At("input"), cancellationToken: TestContext.Current.CancellationToken)));

        Assert.Equal(0, source.EnumerationStarts);
        Assert.Equal(0, source.OpenCalls);
        Assert.Equal(0, source.SourceDisposals);
    }

    /// <summary>Malformed source enumeration outside the requested directory fails rather than changing its physical mapping.</summary>
    [Fact]
    public async Task OutOfPrefixMetadataFailsAndRetiresEnumeration()
    {
        await using var source = new ModelExpansionTestSource { IgnorePrefix = true };
        source.Add("models-other/body.nif");
        await Assert.ThrowsAsync<InvalidDataException>(() => CollectAsync(ModelInputExpansion.DirectoryAsync(source,
            At("input"), "models", cancellationToken: TestContext.Current.CancellationToken)));

        AssertMetadataOnly(source);
    }

    /// <summary>
    ///     Container expansion preserves duplicate paths with distinct resource-language occurrences and complete
    ///     provenance.
    /// </summary>
    [Fact]
    public async Task ContainerPreservesResourceLanguageOccurrencesAndFullEntryPaths()
    {
        await using var source = new ModelExpansionTestSource();
        var english = source.Add("resources/actor.nif", "type=10;name=actor;language=1033;offset=16", "PE .rsrc en-US");
        var french = source.Add("resources/actor.nif", "type=10;name=actor;language=1036;offset=128", "PE .rsrc fr-FR");
        source.Add("outside/actor.nif");
        var items = await CollectAsync(ModelInputExpansion.ContainerAsync(source, At("game.exe"),
            sourcePrefix: "resources", explicitlyNamed: true,
            cancellationToken: TestContext.Current.CancellationToken));

        Assert.Equal(2, items.Count);
        Assert.Same(english, items[0].Source.Entry);
        Assert.Same(french, items[1].Source.Entry);
        Assert.NotEqual(items[0].Source.Reference, items[1].Source.Reference);
        Assert.All(items, item =>
        {
            Assert.Equal("resources/actor.nif", item.RelativePath);
            Assert.Equal(At("game.exe"), item.PhysicalInputPath);
            Assert.Equal(ModelInputOrigin.ContainerEntry, item.Origin);
            Assert.Null(item.InputDirectory);
            Assert.True(item.ExplicitlyNamed);
            Assert.Same(source, item.Source.Source);
        });
        AssertMetadataOnly(source);
    }

    /// <summary>
    ///     The application predicate selects occurrences from original metadata without opening content or stripping
    ///     directories.
    /// </summary>
    [Fact]
    public async Task ContainerPredicateSelectsOriginalMetadata()
    {
        await using var source = new ModelExpansionTestSource();
        source.Add("models/body.nif", "entry-1");
        var selected = source.Add("models/body.nif", "entry-2");
        var inspected = new List<AssetEntry>();
        var items = await CollectAsync(ModelInputExpansion.ContainerAsync(source, At("archive.bsa"), entry =>
        {
            inspected.Add(entry);
            return ReferenceEquals(entry, selected);
        }, cancellationToken: TestContext.Current.CancellationToken));

        Assert.Equal(2, inspected.Count);
        var item = Assert.Single(items);
        Assert.Same(selected, item.Source.Entry);
        Assert.Equal("models/body.nif", item.RelativePath);
        Assert.False(item.ExplicitlyNamed);
        AssertMetadataOnly(source);
    }

    /// <summary>Canceling an active expansion retires its enumerator while keeping the original source owned by its caller.</summary>
    /// <param name="container">Whether to exercise the container or directory expansion path.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task CancellationRetiresEnumerationWithoutDisposingBorrowedSource(bool container)
    {
        await using var source = new ModelExpansionTestSource();
        source.Add("first.nif");
        source.Add("second.nif");
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var expansion = container
            ? ModelInputExpansion.ContainerAsync(source, At("archive.bsa"), cancellationToken: cancellation.Token)
            : ModelInputExpansion.DirectoryAsync(source, At("input"), cancellationToken: cancellation.Token);
        await using var enumerator = expansion.GetAsyncEnumerator(cancellation.Token);
        Assert.True(await enumerator.MoveNextAsync());
        await cancellation.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(async () => { await enumerator.MoveNextAsync(); });
        AssertMetadataOnly(source);
    }

    /// <summary>
    ///     An asynchronous request retains exact options and input order while normalizing only physical output/report
    ///     paths.
    /// </summary>
    [Fact]
    public async Task RequestSnapshotsExactOptionsPathsAndBorrowedInputs()
    {
        await using var source = new ModelExpansionTestSource();
        var first = ModelInputItem.File(new ModelSourceItem(source, source.Add("first.nif")), At("input/first.nif"));
        var second =
            ModelInputItem.ContainerEntry(new ModelSourceItem(source, source.Add("models/second.nif", "entry-2")),
                At("archive.bsa"));
        var options = new ModelConvertOptions("blend", 2, true,
            writerOptions: new Dictionary<string, string> { ["executable"] = "custom-blender" });
        var request = await ModelInputExpansion.CreateRequestAsync(
            SequenceAsync([first, second], TestContext.Current.CancellationToken),
            Path.Combine(_directory, "output", "..", "converted") + Path.DirectorySeparatorChar,
            options, Path.Combine(_directory, "reports", "..", "result.json"),
            TestContext.Current.CancellationToken);

        Assert.Same(options, request.Options);
        Assert.Same(first, request.Inputs[0]);
        Assert.Same(second, request.Inputs[1]);
        Assert.Equal(At("converted"), request.OutputPath);
        Assert.True(request.OutputIsDirectoryHint);
        Assert.Equal(At("result.json"), request.ReportPath);
        Assert.Equal(1, _sequenceDisposals);
        Assert.Equal(0, source.SourceDisposals);
        Assert.Equal(0, source.OpenCalls);
        Assert.False(Directory.Exists(_directory));
    }

    /// <summary>Null sequence input fails before a request can retain source metadata.</summary>
    [Fact]
    public async Task NullExpansionIsRejected()
    {
        await Assert.ThrowsAsync<ArgumentNullException>(() => ModelInputExpansion.CreateRequestAsync(null!,
            At("output"),
            cancellationToken: TestContext.Current.CancellationToken));
    }

    /// <summary>Empty and null-containing sequences cannot create a request and are disposed on rejection.</summary>
    /// <param name="containsNull">Whether the sequence contains one invalid item or is empty.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task EmptyOrNullItemExpansionIsRejectedAndDisposed(bool containsNull)
    {
        var items = containsNull ? new ModelInputItem?[] { null } : [];
        await Assert.ThrowsAsync<ArgumentException>(() => ModelInputExpansion.CreateRequestAsync(
            SequenceAsync(items, TestContext.Current.CancellationToken),
            At("output"), cancellationToken: TestContext.Current.CancellationToken));

        Assert.Equal(1, _sequenceDisposals);
    }

    /// <summary>Large repeated borrowed paths stop at the bounded text budget without retaining a million-item list.</summary>
    [Fact]
    public async Task PathTextBudgetStopsExpansionAtFirstExcessItem()
    {
        await using var source = new ModelExpansionTestSource();
        var entry = source.Add(new string('a', 32760));
        var item = ModelInputItem.ContainerEntry(new ModelSourceItem(source, entry), At("archive.bsa"));
        var perItemCharacters = item.PhysicalInputPath.Length + item.RelativePath.Length;
        var allowed = ModelOutputRequest.MaximumPathCharacters / perItemCharacters;
        await Assert.ThrowsAsync<ArgumentException>(() => ModelInputExpansion.CreateRequestAsync(
            RepeatAsync(item, allowed + 5, TestContext.Current.CancellationToken), At("output"),
            cancellationToken: TestContext.Current.CancellationToken));

        Assert.Equal(allowed + 1, _sequenceYields);
        Assert.Equal(1, _sequenceDisposals);
        Assert.Equal(0, source.OpenCalls);
        Assert.Equal(0, source.SourceDisposals);
    }

    /// <summary>A pre-canceled request never starts enumerating its borrowed input sequence.</summary>
    [Fact]
    public async Task PreCanceledRequestDoesNotEnumerateInputs()
    {
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        await cancellation.CancelAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => ModelInputExpansion.CreateRequestAsync(
            SequenceAsync([], cancellation.Token), At("output"), cancellationToken: cancellation.Token));

        Assert.Equal(0, _sequenceYields);
        Assert.Equal(0, _sequenceDisposals);
    }

    /// <summary>Collects bounded fixture metadata using the test cancellation token.</summary>
    /// <param name="inputs">The expansion being verified.</param>
    /// <returns>The enumerated borrowed mappings in their original order.</returns>
    private static async Task<List<ModelInputItem>> CollectAsync(IAsyncEnumerable<ModelInputItem> inputs)
    {
        var result = new List<ModelInputItem>();
        await foreach (var item in inputs.WithCancellation(TestContext.Current.CancellationToken))
        {
            result.Add(item);
        }

        return result;
    }

    /// <summary>Asserts that exactly one metadata enumerator retired while payload and source ownership stayed untouched.</summary>
    /// <param name="source">The source borrowed by one expansion.</param>
    private static void AssertMetadataOnly(ModelExpansionTestSource source)
    {
        Assert.Equal(1, source.EnumerationStarts);
        Assert.Equal(1, source.EnumerationDisposals);
        Assert.Equal(0, source.OpenCalls);
        Assert.Equal(0, source.SourceDisposals);
    }

    /// <summary>Yields supplied references and records iterator cleanup, including null-item rejection.</summary>
    /// <param name="items">The small fixture sequence, optionally including a malformed null item.</param>
    /// <param name="cancellationToken">Cancels between entries.</param>
    /// <returns>The borrowed input sequence without content reads.</returns>
    private async IAsyncEnumerable<ModelInputItem> SequenceAsync(IEnumerable<ModelInputItem?> items,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        try
        {
            foreach (var item in items)
            {
                cancellationToken.ThrowIfCancellationRequested();
                _sequenceYields++;
                yield return item!;
            }

            await Task.CompletedTask;
        }
        finally
        {
            _sequenceDisposals++;
        }
    }

    /// <summary>Repeats one borrowed mapping to cross the request's path budget without generating distinct long strings.</summary>
    /// <param name="item">The immutable mapping repeated for the size-bound check.</param>
    /// <param name="count">The maximum number of references to yield.</param>
    /// <param name="cancellationToken">Cancels between yielded references.</param>
    /// <returns>A lazy metadata sequence with observable cleanup and yield count.</returns>
    private async IAsyncEnumerable<ModelInputItem> RepeatAsync(ModelInputItem item, int count,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        try
        {
            for (var index = 0; index < count; index++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                _sequenceYields++;
                yield return item;
            }

            await Task.CompletedTask;
        }
        finally
        {
            _sequenceDisposals++;
        }
    }

    /// <summary>Returns an absolute fixture path without creating directories or files.</summary>
    /// <param name="relative">The portable fixture-relative path.</param>
    /// <returns>A normalized path beneath the test's unique temporary root.</returns>
    private string At(string relative)
    {
        return Path.GetFullPath(Path.Combine(_directory,
            relative.Replace('/', Path.DirectorySeparatorChar)));
    }
}
