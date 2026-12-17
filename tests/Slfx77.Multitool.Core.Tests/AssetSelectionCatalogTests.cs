using Slfx77.Multitool.Core.Assets;
using Slfx77.Multitool.Core.Browsing;
using Xunit;
using Handle = System.Tuple<string>;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks dynamic membership, source occurrence identity, atomic commands and retained export captures.</summary>
public sealed class AssetSelectionCatalogTests
{
    /// <summary>An independent input retains recursive exclusions and deduplicates aliases without a browser owner.</summary>
    [Fact]
    public void IndependentInputSharesOccurrenceAndGroupRules()
    {
        var group = Tuple.Create("bank");
        var alias = Tuple.Create("BANK");
        var first = Tuple.Create("first");
        var same = Tuple.Create("same occurrence");
        var second = Tuple.Create("second");
        var selection = new AssetSelectionCatalog<Handle, Handle>("source", StringComparer.OrdinalIgnoreCase,
            [group, alias], handle => handle.Item1, handle => ReferenceEquals(handle, group)
                ? [Member(first, "bank/model", "0"), Member(second, "bank/model", "1")]
                : [Member(same, "BANK/MODEL", "0")], TestContext.Current.CancellationToken);

        Assert.Null(selection.Snapshot);
        selection.SetChecked(group, true);
        Assert.Equal(2, selection.SelectedCount);
        selection.SetChecked(group, second, false);
        Assert.Null(selection.GetState(group));
        Assert.True(selection.GetState(alias));
        var captured = selection.CaptureSelected();
        Assert.Same(first, Assert.Single(captured));
        selection.Clear();
        Assert.Empty(selection.CaptureSelected());
        Assert.Same(first, Assert.Single(captured));
    }

    /// <summary>A caller's retirement token rejects stale handles while previously captured export inputs remain immutable.</summary>
    [Fact]
    public void IndependentRetirementRejectsCommandsAndPreservesCapturedItems()
    {
        using var lifetime = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var group = Tuple.Create("bank");
        var item = Tuple.Create("model");
        var selection = new AssetSelectionCatalog<Handle, Handle>("source", StringComparer.Ordinal,
            [group], handle => handle.Item1, _ => [Member(item, "bank/model")], lifetime.Token);
        selection.SetChecked(group, true);
        var captured = selection.CaptureSelected();

        lifetime.Cancel();

        Assert.False(selection.Contains(group, item));
        Assert.Throws<OperationCanceledException>(() => selection.SetChecked(group, true));
        Assert.Throws<OperationCanceledException>(() => selection.SetChecked(group, item, false));
        Assert.Throws<OperationCanceledException>(() => selection.GetState(group));
        Assert.Throws<OperationCanceledException>(() => selection.ReplaceItems(group, []));
        Assert.Throws<OperationCanceledException>(() => selection.CaptureSelected());
        Assert.Same(item, Assert.Single(captured));
    }

    /// <summary>Independent catalogs preserve the exact source comparer and reject foreign occurrence identities.</summary>
    [Fact]
    public void IndependentInputValidatesSourceAndCaseSensitiveContainment()
    {
        var group = Tuple.Create("bank");
        var item = Tuple.Create("model");
        Assert.Throws<ArgumentException>(() => new AssetSelectionCatalog<Handle, Handle>("source",
            StringComparer.Ordinal, [group], handle => handle.Item1,
            _ => [Member(item, "BANK/model")], TestContext.Current.CancellationToken));
        Assert.Throws<ArgumentException>(() => new AssetSelectionCatalog<Handle, Handle>("source",
            StringComparer.Ordinal, [group], handle => handle.Item1,
            _ => [new KeyValuePair<Handle, AssetReference>(item, new AssetReference("other-source", "bank/model"))],
            TestContext.Current.CancellationToken));
    }

    /// <summary>Already retired independent inputs never invoke metadata discovery callbacks.</summary>
    [Fact]
    public void IndependentPreCancellationDoesNotEnumerateMembers()
    {
        using var lifetime = new CancellationTokenSource();
        lifetime.Cancel();
        var group = Tuple.Create("bank");
        var visited = false;
        Assert.Throws<OperationCanceledException>(() => new AssetSelectionCatalog<Handle, Handle>("source",
            StringComparer.Ordinal, [group], handle => handle.Item1,
            _ =>
            {
                visited = true;
                return [];
            }, lifetime.Token));
        Assert.False(visited);
    }

    /// <summary>Rediscovery replaces object handles while preserving both recursive inclusion and exact exclusions.</summary>
    [Fact]
    public async Task ReplacementsRetireHandlesAndPreserveExcludedRediscovery()
    {
        await using var owner = await OpenAsync();
        var group = Tuple.Create("bank");
        var included = Tuple.Create("included");
        var excluded = Tuple.Create("excluded");
        var selection = Attach(owner,
            (group, [Member(included, "bank/sound", "1"), Member(excluded, "bank/sound", "2")]));
        selection.SetChecked(group, true);
        selection.SetChecked(group, excluded, false);
        Assert.Null(selection.GetState(group));
        var original = selection.CaptureSelected();
        selection.ReplaceItems(group, []);
        Assert.False(selection.Contains(group, included));
        Assert.True(selection.GetState(group));
        Assert.Empty(selection.CaptureSelected());
        Assert.Throws<ArgumentException>(() => selection.IsChecked(group, excluded));
        Assert.Throws<ArgumentException>(() => selection.SetChecked(group, included, true));

        var newIncluded = Tuple.Create("included");
        var newExcluded = Tuple.Create("excluded");
        var discovered = Tuple.Create("discovered");
        selection.ReplaceItems(group, [
            Member(newExcluded, "bank/sound", "2"),
            Member(discovered, "bank/sound", "3"), Member(newIncluded, "bank/sound", "1")
        ]);
        Assert.False(selection.Contains(group, included));
        Assert.True(selection.Contains(group, newIncluded));
        Assert.False(selection.IsChecked(group, newExcluded));
        Assert.Equal([newIncluded, discovered], selection.CaptureSelected());
        Assert.Same(included, Assert.Single(original));
        selection.SetChecked(group, true);
        Assert.True(selection.GetState(group));
        Assert.Equal(3, selection.SelectedCount);
    }

    /// <summary>Path aliases share rules, deduplicate full occurrences and retain ordinal language/occurrence distinctions.</summary>
    [Fact]
    public async Task AliasGroupsShareRulesAndCaptureInSharedReferenceOrder()
    {
        await using var owner = await OpenAsync();
        var firstGroup = Tuple.Create("BANK/./");
        var aliasGroup = Tuple.Create("bank");
        var lower = Tuple.Create("lower");
        var upper = Tuple.Create("upper");
        var duplicate = Tuple.Create("same occurrence through alias");
        var earlierPath = Tuple.Create("earlier");
        var selection = Attach(owner,
            (firstGroup, [Member(lower, "bank/z", "en"), Member(upper, "BANK/Z", "EN")]),
            (aliasGroup, [Member(duplicate, "BaNk/Z", "en"), Member(earlierPath, "bank/a", "resource:1033")]));
        selection.SetChecked(aliasGroup, true);
        Assert.True(selection.GetState(firstGroup));
        Assert.Equal([earlierPath, upper, lower], selection.CaptureSelected());
        Assert.Equal(3, selection.SelectedCount);
        selection.SetChecked(aliasGroup, duplicate, false);
        Assert.False(selection.IsChecked(firstGroup, lower));
        Assert.True(selection.IsChecked(firstGroup, upper));
        Assert.Equal(2, selection.SelectedCount);
        selection.ReplaceItems(firstGroup, []);
        Assert.False(selection.IsChecked(aliasGroup, duplicate));
        selection.SetChecked(firstGroup, true);
        Assert.Equal([earlierPath, duplicate], selection.CaptureSelected());
    }

    /// <summary>Ancestor checks apply to nested groups, preserve descendant exclusions and respect directory boundaries.</summary>
    [Fact]
    public async Task NestedGroupsKeepRecursiveRulesAndUnrelatedSiblingsIndependent()
    {
        await using var owner = await OpenAsync();
        var parent = Tuple.Create("textures");
        var child = Tuple.Create("textures/characters");
        var unrelated = Tuple.Create("textures-old");
        var a = Tuple.Create("a");
        var b = Tuple.Create("b");
        var c = Tuple.Create("c");
        var selection = Attach(owner, (parent, [Member(a, "textures/a")]),
            (child, [Member(b, "textures/characters/b")]), (unrelated, [Member(c, "textures-old/c")]));
        selection.SetChecked(parent, true);
        Assert.True(selection.IsChecked(child, b));
        Assert.False(selection.IsChecked(unrelated, c));
        selection.SetChecked(child, false);
        selection.ReplaceItems(child, []);
        Assert.False(selection.GetState(child));
        selection.ReplaceItems(child, [Member(b, "textures/characters/b")]);
        Assert.False(selection.IsChecked(child, b));
        selection.SetChecked(parent, true);
        Assert.True(selection.IsChecked(child, b));
        Assert.Equal(2, selection.SelectedCount);
    }

    /// <summary>Selection captures are cached, immutable and independent of later checks, memberships and filter projections.</summary>
    [Fact]
    public async Task CapturesAreCachedImmutableAndUnaffectedByLaterChanges()
    {
        await using var owner = await OpenAsync();
        var group = Tuple.Create("bank");
        var hidden = Tuple.Create("hidden");
        var visible = Tuple.Create("visible");
        var selection = Attach(owner, (group, [Member(hidden, "bank/z"), Member(visible, "bank/a")]));
        selection.SetChecked(group, hidden, true);
        selection.SetChecked([(group, visible), (group, visible)], true);
        var captured = selection.CaptureSelected();
        Assert.Same(captured, selection.CaptureSelected());
        Assert.Equal([visible, hidden], captured);
        var list = Assert.IsAssignableFrom<IList<Handle>>(captured);
        Assert.Throws<NotSupportedException>(() => list[0] = hidden);
        selection.Clear();
        Assert.Equal(0, selection.SelectedCount);
        Assert.Equal(2, captured.Count);
        selection.ReplaceItems(group, []);
        selection.ReplaceItems(group, [Member(hidden, "bank/z")]);
        Assert.False(selection.IsChecked(group, hidden));
    }

    /// <summary>
    ///     Complete replacement validation rejects foreign identities, sibling paths and conflicting repeated handles
    ///     atomically.
    /// </summary>
    /// <param name="invalidKind">
    ///     The invalid reference or repeated-handle condition introduced after a valid replacement
    ///     member.
    /// </param>
    [Theory]
    [InlineData("source")]
    [InlineData("path")]
    [InlineData("conflict")]
    public async Task FailedReplacementKeepsOriginalMembershipAndCapture(string invalidKind)
    {
        await using var owner = await OpenAsync();
        var group = Tuple.Create("bank");
        var old = Tuple.Create("old");
        var proposed = Tuple.Create("proposed");
        var selection = Attach(owner, (group, [Member(old, "bank/old")]));
        selection.SetChecked(group, true);
        var captured = selection.CaptureSelected();
        var invalid = invalidKind switch
        {
            "source" => new AssetReference("SOURCE", "bank/bad"),
            "path" => new AssetReference("source", "bank-old/bad"),
            _ => new AssetReference("source", "bank/proposed", "different")
        };
        Assert.Throws<ArgumentException>(() => selection.ReplaceItems(group,
            [Member(proposed, "bank/proposed"), new KeyValuePair<Handle, AssetReference>(proposed, invalid)]));
        Assert.True(selection.Contains(group, old));
        Assert.False(selection.Contains(group, proposed));
        Assert.Same(captured, selection.CaptureSelected());
        Assert.True(selection.IsChecked(group, old));
        selection.ReplaceItems(group, [Member(proposed, "bank/proposed")]);
        Assert.Same(proposed, Assert.Single(selection.CaptureSelected()));
    }

    /// <summary>
    ///     Reference-equal membership rejects value-equal groups and replaced items before any command in a batch
    ///     applies.
    /// </summary>
    [Fact]
    public async Task FailedBulkChecksLeaveAllEarlierCommandsUnchanged()
    {
        await using var owner = await OpenAsync();
        var group = Tuple.Create("bank");
        var a = Tuple.Create("a");
        var b = Tuple.Create("b");
        var stale = Tuple.Create("b");
        var selection = Attach(owner, (group, [Member(a, "bank/a"), Member(stale, "bank/b")]));
        selection.ReplaceItems(group, [Member(a, "bank/a"), Member(b, "bank/b")]);
        Assert.Throws<ArgumentException>(() => selection.SetChecked([(group, a), (group, stale)], true));
        Assert.False(selection.IsChecked(group, a));
        Assert.Throws<ArgumentException>(() => selection.SetChecked([(group, a), (Tuple.Create("bank"), b)], true));
        Assert.False(selection.Contains(Tuple.Create("bank"), b));
        Assert.False(selection.IsChecked(group, a));
        Assert.False(selection.IsChecked(group, b));
        Assert.Empty(selection.CaptureSelected());
    }

    /// <summary>Exceptions from lazy discovery and batch enumeration leave existing membership, checks and captures unchanged.</summary>
    [Fact]
    public async Task EnumerationFailuresDoNotPartiallyPublishChanges()
    {
        await using var owner = await OpenAsync();
        var group = Tuple.Create("bank");
        var a = Tuple.Create("a");
        var b = Tuple.Create("b");
        var selection = Attach(owner, (group, [Member(a, "bank/a")]));
        var capture = selection.CaptureSelected();
        Assert.Throws<FormatException>(() => selection.ReplaceItems(group, ThenThrow(Member(b, "bank/b"))));
        Assert.True(selection.Contains(group, a));
        Assert.False(selection.Contains(group, b));
        Assert.Throws<FormatException>(() => selection.SetChecked(ThenThrow((group, a)), true));
        Assert.False(selection.IsChecked(group, a));
        Assert.Same(capture, selection.CaptureSelected());
    }

    /// <summary>
    ///     Catalog construction rejects repeated group handles, invalid paths and foreign references before publishing a
    ///     controller.
    /// </summary>
    [Fact]
    public async Task AttachmentRejectsInvalidGroupAndMemberMappings()
    {
        await using var owner = await OpenAsync();
        var group = Tuple.Create("bank");
        var item = Tuple.Create("item");
        Assert.Throws<ArgumentException>(() => Attach(owner, (group, []), (group, [])));
        Assert.Throws<ArgumentException>(() => Attach(owner, (Tuple.Create("../bank"), [])));
        Assert.Throws<ArgumentException>(() => Attach(owner, (group, [Member(item, "other/file")])));
        Assert.Throws<ArgumentException>(() => Attach(owner,
            (group, [new KeyValuePair<Handle, AssetReference>(item, new AssetReference("foreign", "bank/a"))])));
        var selection = Attach(owner, (group, [Member(item, "bank/a"), Member(item, "BANK/A")]));
        selection.SetChecked(group, true);
        Assert.Same(item, Assert.Single(selection.CaptureSelected()));
    }

    /// <summary>
    ///     Retirement blocks commands and new captures, while previous captures retain handles without keeping the source
    ///     alive.
    /// </summary>
    [Fact]
    public async Task RetiredSnapshotRejectsUseAndCatalogOwnsNoLease()
    {
        await using var owner = await OpenAsync();
        var snapshot = owner.Current!;
        var source = Assert.IsType<TestAssetSource>(snapshot.Source);
        var group = Tuple.Create("bank");
        var item = Tuple.Create("a");
        var selection = Attach(owner, (group, [Member(item, "bank/a")]));
        selection.SetChecked(group, true);
        var captured = selection.CaptureSelected();
        await owner.ReplaceAsync(new TestAssetSource("source"), TestContext.Current.CancellationToken);
        Assert.Equal(1, source.DisposeCount);
        Assert.False(selection.Contains(group, item));
        Assert.Throws<OperationCanceledException>(() => selection.IsChecked(group, item));
        Assert.Throws<OperationCanceledException>(() => selection.GetState(group));
        Assert.Throws<OperationCanceledException>(() => selection.ReplaceItems(group, []));
        Assert.Throws<OperationCanceledException>(() => selection.SetChecked(group, true));
        Assert.Throws<OperationCanceledException>(() => selection.SetChecked(group, item, true));
        Assert.Throws<OperationCanceledException>(() => selection.SetChecked([], true));
        Assert.Throws<OperationCanceledException>(() => selection.Clear());
        Assert.Throws<OperationCanceledException>(() => selection.CaptureSelected());
        Assert.Throws<OperationCanceledException>(() => new AssetSelectionCatalog<Handle, Handle>(snapshot,
            [group], current => current.Item1, _ => []));
        Assert.Same(item, Assert.Single(captured));
    }

    /// <summary>Enumeration cannot reenter mutation, and a rejected nested command releases the outer guard for later use.</summary>
    [Fact]
    public async Task ReentrantEnumerationCannotMutateSelection()
    {
        await using var owner = await OpenAsync();
        var group = Tuple.Create("bank");
        var a = Tuple.Create("a");
        var selection = Attach(owner, (group, [Member(a, "bank/a")]));
        selection.SetChecked(group, true);
        var capture = selection.CaptureSelected();
        Assert.Throws<InvalidOperationException>(() => selection.ReplaceItems(group,
            AfterFirst(Member(a, "bank/a"), selection.Clear)));
        Assert.Same(capture, selection.CaptureSelected());
        Assert.True(selection.IsChecked(group, a));
        Assert.Throws<InvalidOperationException>(() =>
            selection.SetChecked(AfterFirst((group, a), selection.Clear), false));
        Assert.True(selection.IsChecked(group, a));
        selection.Clear();
        Assert.Empty(selection.CaptureSelected());
    }

    /// <summary>Cancellation raised by an enumeration callback rejects a validated prefix before any check changes.</summary>
    [Fact]
    public async Task RetirementDuringEnumerationDoesNotApplyValidatedPrefix()
    {
        await using var owner = await OpenAsync();
        var group = Tuple.Create("bank");
        var a = Tuple.Create("a");
        var selection = Attach(owner, (group, [Member(a, "bank/a")]));
        ValueTask retirement = default;
        Assert.Throws<OperationCanceledException>(() => selection.SetChecked(AfterFirst((group, a),
            () => retirement = owner.DisposeAsync()), true));
        await retirement;
        Assert.Equal(0, selection.SelectedCount);
    }

    /// <summary>Creates an independently owned source opening whose test paths compare without case.</summary>
    /// <returns>The session that the calling test disposes.</returns>
    private static async Task<BrowserSession> OpenAsync()
    {
        var owner = new BrowserSession();
        await owner.ReplaceAsync(new TestAssetSource("source"), TestContext.Current.CancellationToken);
        return owner;
    }

    /// <summary>Attaches reference-identity tuple handles without relying on their value equality.</summary>
    /// <param name="owner">The existing source owner.</param>
    /// <param name="groups">Group handles and their initial ordered memberships.</param>
    /// <returns>An initially unchecked catalog borrowing the current snapshot.</returns>
    private static AssetSelectionCatalog<Handle, Handle> Attach(BrowserSession owner,
        params (Handle Group, KeyValuePair<Handle, AssetReference>[] Items)[] groups)
    {
        return new AssetSelectionCatalog<Handle, Handle>(owner.Current!, groups.Select(pair => pair.Group),
            group => group.Item1,
            group => groups.First(pair => ReferenceEquals(group, pair.Group)).Items);
    }

    /// <summary>Creates one exact source-occurrence mapping without deriving identity from a display handle.</summary>
    /// <param name="item">The application handle.</param>
    /// <param name="path">The normalized or normalizable virtual source path.</param>
    /// <param name="occurrence">An optional opaque occurrence or resource-language identity.</param>
    /// <returns>A catalog member mapping.</returns>
    private static KeyValuePair<Handle, AssetReference> Member(Handle item, string path, string? occurrence = null)
    {
        return new KeyValuePair<Handle, AssetReference>(item, new AssetReference("source", path, occurrence));
    }

    /// <summary>Yields a valid prefix before discovery fails, testing prepublication enumeration failures.</summary>
    /// <typeparam name="T">The element type.</typeparam>
    /// <param name="first">The valid prefix element.</param>
    /// <returns>An enumeration that throws after its first element.</returns>
    private static IEnumerable<T> ThenThrow<T>(T first)
    {
        yield return first;
        throw new FormatException("Discovery failed after its first result.");
    }

    /// <summary>Invokes an external callback after a valid prefix but before enumeration completes.</summary>
    /// <typeparam name="T">The element type.</typeparam>
    /// <param name="first">The valid prefix element.</param>
    /// <param name="callback">A retirement or nested-mutation callback.</param>
    /// <returns>An enumeration whose completion invokes the callback.</returns>
    private static IEnumerable<T> AfterFirst<T>(T first, Action callback)
    {
        yield return first;
        callback();
    }
}
