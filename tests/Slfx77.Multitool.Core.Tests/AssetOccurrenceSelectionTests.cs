using Slfx77.Multitool.Core.Assets;
using Slfx77.Multitool.Core.Browsing;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks distinct source occurrences through recursive rules, fixed-tree checks and strict payload resolution.</summary>
public sealed class AssetOccurrenceSelectionTests
{
    /// <summary>Overlapping enumerations collapse only complete identities, retaining original paths and first metadata.</summary>
    [Fact]
    public void ResolvePreservesDuplicatePathsAndDeduplicatesOnlyExactOccurrences()
    {
        var selection = new AssetSelection("source", StringComparer.OrdinalIgnoreCase);
        selection.SetSelected("videos", true);
        var second = new AssetEntry(new AssetReference("source", "videos/same.vid", "entry:002"), 2);
        var alias = new AssetEntry(new AssetReference("source", "VIDEOS/SAME.VID", "entry:002"), 999);
        var first = new AssetEntry(new AssetReference("source", "videos/same.vid", "entry:001"), 1);
        var legacy = new AssetEntry(new AssetReference("source", "videos/same.vid"), 0);
        var outside = new AssetEntry(new AssetReference("source", "videos-old/same.vid", "entry:003"), 3);
        var result = selection.Resolve([second, alias, first, legacy, second, outside]);
        Assert.Equal(new[] { legacy, first, second }, result);
        Assert.Same(second, result[2]);
        Assert.All(result, entry => Assert.Equal("videos/same.vid", entry.Reference.Path));
    }

    /// <summary>Exact exclusions leave sibling occurrences intact and covering path commands replace those overrides.</summary>
    [Fact]
    public void ExactOverridesAndSubtreeReplacementRetainIndependentChecks()
    {
        var selection = new AssetSelection("source", StringComparer.OrdinalIgnoreCase);
        var first = new AssetReference("source", "videos/same.vid", "entry:1");
        var second = new AssetReference("source", "videos/same.vid", "entry:2");
        var legacy = new AssetReference("source", "videos/same.vid");
        var neighbor = new AssetReference("source", "videos-old/same.vid", "entry:1");
        selection.SetSelected("", true);
        selection.SetSelected(first, false);
        selection.SetSelected(legacy, false);
        selection.SetSelected(neighbor, false);
        Assert.False(selection.IsSelected(first));
        Assert.False(selection.IsSelected(legacy));
        Assert.True(selection.IsSelected(second));
        Assert.True(selection.IsSelected("videos/same.vid"));
        Assert.False(selection.IsSelected(new AssetReference("source", "VIDEOS/SAME.VID", "entry:1")));
        selection.SetSelected("VIDEOS", true);
        Assert.True(selection.IsSelected(first));
        Assert.True(selection.IsSelected(legacy));
        Assert.True(selection.IsSelected(second));
        Assert.False(selection.IsSelected(neighbor));
        selection.SetSelected("videos", false);
        selection.SetSelected(first, true);
        Assert.True(selection.IsSelected(first));
        Assert.False(selection.IsSelected(second));
        selection.SetSelected("videos/same.vid", false);
        Assert.False(selection.IsSelected(first));
        selection.SetSelected("", true);
        Assert.True(selection.IsSelected(neighbor));
    }

    /// <summary>Source-comparer equivalent roots and ancestors clear exact overrides even with different string lengths.</summary>
    /// <param name="custom">Whether to use a user-defined linguistic comparer.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void EquivalentSubtreesClearExactOverridesWithCustomComparers(bool custom)
    {
        var comparer = custom ? new CustomPathComparer(true) : StringComparer.InvariantCulture;
        var selection = new AssetSelection("source", comparer);
        var reference = new AssetReference("source", "tex\u00adtures/skin.dds", "token");
        selection.SetSelected("", true);
        selection.SetSelected(reference, false);
        Assert.False(selection.IsSelected(new AssetReference("source", "textures/skin.dds", "token")));
        selection.SetSelected("textures", true);
        Assert.True(selection.IsSelected(reference));
        selection.SetSelected(reference, false);
        selection.SetSelected("\u00ad", true);
        Assert.True(selection.IsSelected(reference));
    }

    /// <summary>Foreign exact-reference commands fail without changing existing selection state.</summary>
    [Fact]
    public void ExactOverridesRejectForeignSourcesBeforeMutation()
    {
        var selection = new AssetSelection("source", StringComparer.OrdinalIgnoreCase);
        var reference = new AssetReference("source", "same", "entry");
        selection.SetSelected(reference, true);
        var foreign = new AssetReference("Source", "same", "entry");
        Assert.Throws<ArgumentException>(() => selection.SetSelected(foreign, false));
        Assert.Throws<ArgumentException>(() => selection.IsSelected(foreign));
        Assert.Throws<ArgumentNullException>(() => selection.SetSelected((AssetReference)null!, false));
        Assert.True(selection.IsSelected(reference));
    }

    /// <summary>
    ///     Fixed-tree checks admit duplicate paths, retain exact captured identities and reject duplicate full
    ///     identities.
    /// </summary>
    [Fact]
    public async Task FixedChecksKeepOccurrencesDistinctAndCaptureTheSelectedPayload()
    {
        var first = new AssetReference("source", "same.vid", "entry:1");
        var second = new AssetReference("source", "same.vid", "entry:2");
        var source =
            new OccurrenceAssetTestSource("source", StringComparer.OrdinalIgnoreCase, (first, [11]), (second, [22]));
        await using var session = new BrowserSession();
        await session.ReplaceAsync(source, TestContext.Current.CancellationToken);
        await using var lease = session.AcquireCurrent()!;
        var rows = new List<AssetEntry>();
        await foreach (var entry in source.EnumerateAsync(cancellationToken: TestContext.Current.CancellationToken))
        {
            rows.Add(entry);
        }

        var root = new object();
        var checks = new AssetCheckSelection<object>(lease.Snapshot, [root],
            node => ReferenceEquals(node, root) ? rows.Cast<object>() : [],
            node => (node as AssetEntry)?.Reference);
        checks.Apply(lease.Snapshot,
            [new AssetCheckChange<object>(root, true), new AssetCheckChange<object>(rows[0], false)]);
        Assert.Equal(1, checks.SelectedCount);
        Assert.Null(checks.GetState(root));
        Assert.Same(second, Assert.Single(checks.CaptureSelected(lease.Snapshot)));
        var duplicate = new AssetEntry(new AssetReference("source", "SAME.VID", "entry:1"), 1);
        Assert.Throws<ArgumentException>(() => new AssetCheckSelection<AssetEntry>(lease.Snapshot,
            [rows[0], duplicate], static _ => [], static node => node.Reference));
        var captured = Assert.Single(checks.CaptureSelected(lease.Snapshot));
        await session.ReplaceAsync(new OccurrenceAssetTestSource("next", StringComparer.Ordinal),
            TestContext.Current.CancellationToken);
        await using var input =
            await lease.Snapshot.Source.OpenReadAsync(captured, TestContext.Current.CancellationToken);
        Assert.Equal(22, input.ReadByte());
        Assert.Equal(-1, input.ReadByte());
        Assert.Throws<InvalidOperationException>(() => checks.CaptureSelected(session.Current!));
    }

    /// <summary>Strict source routing rejects a wrong or absent token even when the original path exists twice.</summary>
    [Fact]
    public async Task StrictSourceNeverFallsBackFromAnUnknownOccurrenceToItsPath()
    {
        var first = new AssetReference("source", "same", "a");
        var second = new AssetReference("source", "same", "b");
        await using var source =
            new OccurrenceAssetTestSource("source", StringComparer.Ordinal, (first, [1]), (second, [2]));
        await Assert.ThrowsAsync<FileNotFoundException>(async () =>
            await source.OpenReadAsync(new AssetReference("source", "same", "unknown"),
                TestContext.Current.CancellationToken));
        await Assert.ThrowsAsync<FileNotFoundException>(async () =>
            await source.OpenReadAsync(new AssetReference("source", "same"), TestContext.Current.CancellationToken));
        Assert.Equal(0, source.Opens);
        await using var a = await source.OpenReadAsync(first, TestContext.Current.CancellationToken);
        await using var b = await source.OpenReadAsync(second, TestContext.Current.CancellationToken);
        Assert.Equal(1, a.ReadByte());
        Assert.Equal(2, b.ReadByte());
    }

    /// <summary>Generic companion lookup preserves every same-path occurrence instead of guessing a unique binding.</summary>
    [Fact]
    public async Task DuplicateSiblingCompanionsRemainAmbiguousAndIndependentlyReadable()
    {
        var first = new AssetReference("source", "scene/skin.dds", "container:1/entry:2");
        var second = new AssetReference("source", "scene/skin.dds", "container:2/entry:2");
        var other = new AssetReference("source", "elsewhere/skin.dds", "container:3/entry:2");
        await using var source = new OccurrenceAssetTestSource("source", StringComparer.Ordinal,
            (first, [31]), (second, [32]), (other, [33]));
        var candidates = await CompanionResolver.FindAsync(source,
            new AssetReference("source", "scene/actor.nif", "container:1/entry:1"), "skin.dds",
            TestContext.Current.CancellationToken);
        Assert.Equal(new[] { first, second }, candidates.Select(entry => entry.Reference));
        Assert.Equal(2, candidates.Select(entry => entry.Reference).Distinct().Count());
        await using var a = await source.OpenReadAsync(candidates[0].Reference, TestContext.Current.CancellationToken);
        await using var b = await source.OpenReadAsync(candidates[1].Reference, TestContext.Current.CancellationToken);
        Assert.Equal(31, a.ReadByte());
        Assert.Equal(32, b.ReadByte());
        var fallback = await CompanionResolver.FindAsync(source,
            new AssetReference("source", "missing/actor.nif", "missing-owner"), "skin.dds",
            TestContext.Current.CancellationToken);
        Assert.Equal(3, fallback.Count);
    }
}
