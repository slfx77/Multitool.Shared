using Slfx77.Multitool.Core.Assets;
using Slfx77.Multitool.Core.Browsing;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

public sealed class AssetCheckSelectionTests
{
    /// <summary>
    ///     Checks that filtered batches preserve hidden choices, catalog ordering and immutable export captures after
    ///     clear.
    /// </summary>
    [Fact]
    public async Task FlatCatalogPreservesHiddenSelectionAndCaptureOrder()
    {
        await using var owner = await OpenAsync();
        Node[] rows = [new("records/00000002"), new("records/00000000"), new("records/00000001")];
        var selection = Attach(owner, rows);
        selection.SetChecked(owner.Current!, rows[0], true);
        // A filtered native view supplies only its visible rows, without replacing the attached catalog.
        selection.Apply(owner.Current!, rows.Skip(1).Select(row => new AssetCheckChange<Node>(row, true)));
        var capture = selection.CaptureSelected(owner.Current!);
        Assert.Equal(rows.Select(row => row.Identity), capture.Select(reference => reference.Path));
        Assert.Equal(3, selection.SelectedCount);
        selection.Clear(owner.Current!);
        Assert.Equal(0, selection.SelectedCount);
        Assert.All(rows, row => Assert.False(selection.GetState(row)));
        Assert.Equal(3, capture.Count);
    }

    /// <summary>
    ///     Checks nested exclusions and folder reselection without selecting a similarly named sibling outside the
    ///     subtree.
    /// </summary>
    [Fact]
    public async Task FolderExclusionAndReselectionKeepUnrelatedSiblingUnchecked()
    {
        await using var owner = await OpenAsync();
        var a = new Node("textures/a");
        var b = new Node("textures/deep/b");
        var nested = new Node(null, b);
        var folder = new Node(null, a, nested);
        var sibling = new Node("textures-old/c");
        var root = new Node(null, folder, sibling);
        var selection = Attach(owner, root);
        selection.Apply(owner.Current!,
            [new AssetCheckChange<Node>(folder, true), new AssetCheckChange<Node>(b, false)]);
        Assert.True(selection.GetState(a));
        Assert.False(selection.GetState(b));
        Assert.Null(selection.GetState(folder));
        Assert.Null(selection.GetState(root));
        Assert.False(selection.GetState(sibling));
        Assert.Single(selection.CaptureSelected(owner.Current!));
        selection.SetChecked(owner.Current!, folder, true);
        Assert.True(selection.GetState(folder));
        Assert.True(selection.GetState(b));
        Assert.Equal(2, selection.SelectedCount);
        Assert.Null(selection.GetState(root));
    }

    /// <summary>Checks last-command precedence when repeated parent commands override earlier descendant exclusions.</summary>
    [Fact]
    public async Task LaterParentCommandReplacesEarlierNestedCommands()
    {
        await using var owner = await OpenAsync();
        var leaf = new Node("a");
        var other = new Node("b");
        var root = new Node(null, new Node(null, leaf), other);
        var selection = Attach(owner, root);
        selection.Apply(owner.Current!,
        [
            new AssetCheckChange<Node>(leaf, false), new AssetCheckChange<Node>(root, true),
            new AssetCheckChange<Node>(other, false), new AssetCheckChange<Node>(root, true)
        ]);
        Assert.Equal(2, selection.SelectedCount);
        Assert.True(selection.GetState(leaf));
        Assert.True(selection.GetState(other));
        Assert.True(selection.GetState(root));
    }

    /// <summary>
    ///     Checks one final-state notification, coherent ancestor reads, rejected reentrant mutation and silence for a
    ///     net no-op.
    /// </summary>
    [Fact]
    public async Task NotificationsContainOnlyFinalChangesAndReadCoherentAncestors()
    {
        await using var owner = await OpenAsync();
        var a = new Node("a");
        var b = new Node("b");
        var root = new Node(null, a, b);
        var selection = Attach(owner, root);
        var events = new List<AssetChecksChangedEventArgs<Node>>();
        selection.Changed += (_, args) =>
        {
            events.Add(args);
            Assert.Equal(args.SelectedCount, selection.SelectedCount);
            Assert.All(args.Changes, change => Assert.Equal(change.IsChecked, selection.GetState(change.Node)));
            Assert.Throws<InvalidOperationException>(() => selection.Clear(owner.Current!));
            Assert.Null(selection.GetState(root));
        };
        selection.Apply(owner.Current!, [new AssetCheckChange<Node>(root, true), new AssetCheckChange<Node>(b, false)]);
        var change = Assert.Single(events);
        Assert.Equal(new[] { root, a }, change.Changes.Select(item => item.Node));
        Assert.Equal(1, change.SelectedCount);
        selection.Apply(owner.Current!, [new AssetCheckChange<Node>(root, true), new AssetCheckChange<Node>(b, false)]);
        Assert.Single(events);
    }

    /// <summary>
    ///     Checks that observer failure preserves committed checks and releases the mutation guard for the next
    ///     operation.
    /// </summary>
    [Fact]
    public async Task ThrowingNotificationDoesNotRollBackCommittedStateOrLockController()
    {
        await using var owner = await OpenAsync();
        var node = new Node("a");
        var selection = Attach(owner, node);
        EventHandler<AssetChecksChangedEventArgs<Node>> handler = (_, _) =>
            throw new InvalidOperationException("observer");
        selection.Changed += handler;
        Assert.Throws<InvalidOperationException>(() => selection.SetChecked(owner.Current!, node, true));
        Assert.True(selection.GetState(node));
        Assert.Equal(1, selection.SelectedCount);
        selection.Changed -= handler;
        selection.Clear(owner.Current!);
        Assert.False(selection.GetState(node));
    }

    /// <summary>Checks that a foreign node late in a batch rejects every command before any attached state changes.</summary>
    [Fact]
    public async Task InvalidLaterCommandLeavesWholeBatchUnchanged()
    {
        await using var owner = await OpenAsync();
        var leaf = new Node("a");
        var selection = Attach(owner, leaf);
        Assert.Throws<ArgumentException>(() => selection.Apply(owner.Current!,
            [new AssetCheckChange<Node>(leaf, true), new AssetCheckChange<Node>(new Node("foreign"), true)]));
        Assert.False(selection.GetState(leaf));
        Assert.Equal(0, selection.SelectedCount);
    }

    /// <summary>
    ///     Checks that equal source labels and per-session generation numbers cannot substitute for the exact attached
    ///     snapshot.
    /// </summary>
    [Fact]
    public async Task ExactSnapshotRequiredEvenForEqualSourceIdAndGeneration()
    {
        await using var first = await OpenAsync();
        await using var second = await OpenAsync();
        Assert.Equal(first.Current!.Generation, second.Current!.Generation);
        Assert.Equal(first.Current.Source.Id, second.Current.Source.Id);
        var node = new Node("a");
        var selection = Attach(first, node);
        Assert.Throws<InvalidOperationException>(() => selection.SetChecked(second.Current, node, true));
        Assert.Throws<InvalidOperationException>(() => selection.CaptureSelected(second.Current));
        Assert.Equal(0, selection.SelectedCount);
    }

    /// <summary>
    ///     Checks source replacement rejects stale handles while a captured identity list and retained lease preserve the
    ///     old export source.
    /// </summary>
    [Fact]
    public async Task ReplacementRejectsOldCallbacksButRetainsCapturedExportAndLease()
    {
        await using var owner = await OpenAsync();
        var snapshot = owner.Current!;
        var source = (TestAssetSource)snapshot.Source;
        var lease = snapshot.AcquireLease();
        var node = new Node("same-path");
        var selection = Attach(owner, node);
        selection.SetChecked(snapshot, node, true);
        var capture = selection.CaptureSelected(snapshot);
        await owner.ReplaceAsync(new TestAssetSource("source"), TestContext.Current.CancellationToken);
        Assert.Throws<InvalidOperationException>(() => selection.Clear(snapshot));
        Assert.Throws<InvalidOperationException>(() => selection.CaptureSelected(owner.Current!));
        var replacement = Attach(owner, new Node("same-path"));
        Assert.False(replacement.ContainsNode(node));
        Assert.True(selection.ContainsNode(node));
        Assert.Throws<ArgumentException>(() => replacement.SetChecked(owner.Current!, node, true));
        Assert.Single(capture);
        Assert.Equal(0, source.DisposeCount);
        await lease.DisposeAsync();
        Assert.Equal(1, source.DisposeCount);
    }

    /// <summary>
    ///     Checks opaque resource-language and record-index identities remain distinct through repeated selections and
    ///     exclusions.
    /// </summary>
    [Fact]
    public async Task OpaqueResourceLanguagesAndDuplicateAuthoredNamesRemainDistinct()
    {
        await using var owner = await OpenAsync();
        var english = new Node("nested%2Fres.dll#type=id:000a&name=id:0007&language=0409");
        var german = new Node("nested%2Fres.dll#type=id:000a&name=id:0007&language=0407");
        var root = new Node(null, english, german, new Node("records/00000000"), new Node("records/00000001"));
        var selection = Attach(owner, root);
        selection.Apply(owner.Current!,
        [
            new AssetCheckChange<Node>(root, true), new AssetCheckChange<Node>(english, true),
            new AssetCheckChange<Node>(german, true)
        ]);
        Assert.Equal(4, selection.SelectedCount);
        Assert.Equal(4, selection.CaptureSelected(owner.Current!).Count);
        selection.SetChecked(owner.Current!, german, false);
        Assert.True(selection.GetState(english));
        Assert.Equal(3, selection.SelectedCount);
    }

    /// <summary>Checks source-comparer identity collisions and references from a foreign source fail during attachment.</summary>
    [Fact]
    public async Task ConflictingIdentityAndForeignSourceAreRejectedAtAttachment()
    {
        await using var owner = await OpenAsync();
        Assert.Throws<ArgumentException>(() => Attach(owner, new Node("a"), new Node("A")));
        Assert.Throws<ArgumentException>(() => new AssetCheckSelection<Node>(owner.Current!, [new Node("a")],
            node => node.Children, node => new AssetReference("foreign", node.Identity!)));
    }

    /// <summary>
    ///     Checks shared-node topology, cycles and nodes discovered after attachment cannot enter the fixed selection
    ///     graph.
    /// </summary>
    [Fact]
    public async Task RepeatedNodesCyclesAndLateHandlesAreRejected()
    {
        await using var owner = await OpenAsync();
        var shared = new Node("a");
        Assert.Throws<ArgumentException>(() => Attach(owner, new Node(null, shared), new Node(null, shared)));
        var root = new Node(null);
        root.Children.Add(root);
        Assert.Throws<ArgumentException>(() => Attach(owner, root));
        var attached = new Node(null);
        var selection = Attach(owner, attached);
        var late = new Node("new");
        attached.Children.Add(late);
        Assert.Throws<ArgumentException>(() => selection.SetChecked(owner.Current!, late, true));
    }

    /// <summary>
    ///     Checks nonexportable children affect tri-state parents while only eligible checked nodes contribute to export
    ///     count.
    /// </summary>
    [Fact]
    public async Task UnsupportedChildrenAffectMixedStateButNeverExportCount()
    {
        await using var owner = await OpenAsync();
        var unsupported = new Node(null);
        var exportable = new Node("a");
        var root = new Node(null, unsupported, exportable);
        var selection = Attach(owner, root);
        selection.SetChecked(owner.Current!, exportable, true);
        Assert.Null(selection.GetState(root));
        Assert.Equal(1, selection.SelectedCount);
        selection.SetChecked(owner.Current!, root, true);
        Assert.True(selection.GetState(unsupported));
        Assert.True(selection.GetState(root));
        Assert.Equal(1, selection.SelectedCount);
    }

    /// <summary>Checks nullable leaf state, boolean-only nonempty containers and nonexportable empty-node behavior.</summary>
    [Fact]
    public async Task NullableLeafAndEmptyContainerStateAreExplicit()
    {
        await using var owner = await OpenAsync();
        var leaf = new Node("a");
        var empty = new Node(null);
        var root = new Node(null, leaf, empty);
        var selection = Attach(owner, root);
        selection.SetChecked(owner.Current!, leaf, null);
        Assert.Null(selection.GetState(leaf));
        Assert.Null(selection.GetState(root));
        Assert.Equal(0, selection.SelectedCount);
        Assert.Throws<ArgumentException>(() => selection.SetChecked(owner.Current!, root, null));
        selection.SetChecked(owner.Current!, empty, true);
        Assert.True(selection.GetState(empty));
        Assert.Empty(selection.CaptureSelected(owner.Current!));
    }

    /// <summary>
    ///     Checks a ten-thousand-level chain and two-thousand-wide batch without recursion or reenumerating child
    ///     collections.
    /// </summary>
    [Fact]
    public async Task DeepAndWideBatchesNeverReenumerateTopology()
    {
        await using var owner = await OpenAsync();
        var leaf = new Node("deep");
        var deep = leaf;
        for (var depth = 0; depth < 10000; depth++)
        {
            deep = new Node(null, deep);
        }

        var wide = Enumerable.Range(0, 2000).Select(index => new Node("wide/" + index)).ToArray();
        var root = new Node(null, [deep, .. wide]);
        var visits = 0;
        var selection = new AssetCheckSelection<Node>(owner.Current!, [root], node =>
        {
            visits++;
            return node.Children;
        }, node => node.Identity is { } id ? new AssetReference("source", id) : null);
        Assert.Equal(12002, visits);
        selection.Apply(owner.Current!, wide.Select(node => new AssetCheckChange<Node>(node, true)));
        selection.SetChecked(owner.Current!, leaf, true);
        Assert.Equal(2001, selection.SelectedCount);
        Assert.True(selection.GetState(root));
        selection.Clear(owner.Current!);
        Assert.Equal(0, selection.SelectedCount);
        Assert.Equal(12002, visits);
    }

    /// <summary>Creates an independently owned in-memory session with the fixed source identity used by these tests.</summary>
    /// <returns>The opened session, which the calling test must dispose.</returns>
    private static async Task<BrowserSession> OpenAsync()
    {
        var owner = new BrowserSession();
        await owner.ReplaceAsync(new TestAssetSource("source"), TestContext.Current.CancellationToken);
        return owner;
    }

    /// <summary>Attaches the supplied fixed node graph and maps eligible strings to opaque source references.</summary>
    /// <param name="owner">The existing test session supplying the exact current snapshot.</param>
    /// <param name="roots">Ordered roots, whose child lists are captured once by the controller.</param>
    /// <returns>An initially unchecked controller that borrows the current snapshot without owning a lease.</returns>
    private static AssetCheckSelection<Node> Attach(BrowserSession owner, params Node[] roots)
    {
        return new AssetCheckSelection<Node>(owner.Current!, roots, node => node.Children,
            node => node.Identity is { } identity ? new AssetReference("source", identity) : null);
    }

    /// <summary>Creates a reference-identity test node while copying its initial child array into a mutable list.</summary>
    /// <param name="identity">The opaque export key, or null for a nonexportable node.</param>
    /// <param name="children">Initially known ordered children; later mutations test fixed-topology rejection.</param>
    private sealed class Node(string? identity, params Node[] children)
    {
        public string? Identity { get; } = identity;
        public List<Node> Children { get; } = [.. children];
    }
}
