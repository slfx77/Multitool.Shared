// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Assets;
using Slfx77.Multitool.Core.Browsing;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks the asset tree's three-state check rule over AssetCheckSelection, lifted from BMT's asset tree.</summary>
public sealed class BrowserTreeChecksTests
{
    /// <summary>Checking files one by one turns their folder mixed, then checked, and every ancestor follows.</summary>
    [Fact]
    public async Task CheckingFilesPropagatesThreeStatesToAncestors()
    {
        await using var owner = await OpenAsync();
        var root = BrowseTestNode.Sample();
        var checks = Attach(owner, root);
        var psx = root.Find("Psx");
        var ps1 = root.Find("Psx/Ps1");
        Assert.True(BrowserTreeChecks.Toggle(checks, root.Find("Psx/Ps1/bits.psx"), true));
        Assert.Null(BrowserTreeChecks.StateOf(checks, ps1));
        Assert.Null(BrowserTreeChecks.StateOf(checks, psx));
        Assert.Null(BrowserTreeChecks.StateOf(checks, root));
        Assert.True(BrowserTreeChecks.Toggle(checks, root.Find("Psx/Ps1/ring.psx"), true));
        Assert.True(BrowserTreeChecks.StateOf(checks, ps1));
        Assert.True(BrowserTreeChecks.StateOf(checks, psx));
        Assert.Null(BrowserTreeChecks.StateOf(checks, root));
        Assert.Equal(2, checks.SelectedCount);
    }

    /// <summary>
    ///     A click that lands on checked checks a folder's whole subtree, an archive's entries included; the box's next
    ///     step (mixed) and a click on a mixed folder (unchecked) both clear it, as BMT's tree does.
    /// </summary>
    [Fact]
    public async Task FolderClicksCheckOrClearTheWholeSubtree()
    {
        await using var owner = await OpenAsync();
        var root = BrowseTestNode.Sample();
        var checks = Attach(owner, root);
        var archives = root.Find("Archives");
        Assert.True(BrowserTreeChecks.Toggle(checks, archives, true));
        Assert.All(archives.Subtree(), node => Assert.True(BrowserTreeChecks.StateOf(checks, node)));
        Assert.Equal(5, checks.SelectedCount);
        Assert.True(BrowserTreeChecks.Toggle(checks, archives, null));
        Assert.All(archives.Subtree(), node => Assert.False(BrowserTreeChecks.StateOf(checks, node)));
        Assert.Equal(0, checks.SelectedCount);
        Assert.True(BrowserTreeChecks.Toggle(checks, root.Find("Archives/test.pkr"), true));
        Assert.Null(BrowserTreeChecks.StateOf(checks, archives));
        Assert.True(BrowserTreeChecks.Toggle(checks, archives, false));
        Assert.All(archives.Subtree(), node => Assert.False(BrowserTreeChecks.StateOf(checks, node)));
        Assert.False(BrowserTreeChecks.StateOf(checks, root));
    }

    /// <summary>A file's box landing on the mixed step clears the file: the tree never leaves a file mixed.</summary>
    [Fact]
    public async Task FileClickOnTheMixedStepClearsTheFile()
    {
        await using var owner = await OpenAsync();
        var root = BrowseTestNode.Sample();
        var checks = Attach(owner, root);
        var file = root.Find("top.txt");
        Assert.True(BrowserTreeChecks.Toggle(checks, file, true));
        Assert.Null(BrowserTreeChecks.StateOf(checks, root));
        Assert.True(BrowserTreeChecks.Toggle(checks, file, null));
        Assert.False(BrowserTreeChecks.StateOf(checks, file));
        Assert.False(BrowserTreeChecks.StateOf(checks, root));
        Assert.Equal(0, checks.SelectedCount);
    }

    /// <summary>
    ///     One click reports, once and in tree order, every node whose box changes with its final state: the rows the
    ///     pane updates, ancestors included.
    /// </summary>
    [Fact]
    public async Task OneClickReportsTheNodeAndItsChangedAncestorsOnce()
    {
        await using var owner = await OpenAsync();
        var root = BrowseTestNode.Sample();
        var checks = Attach(owner, root);
        var events = new List<AssetChecksChangedEventArgs<BrowseTestNode>>();
        checks.Changed += (_, args) => events.Add(args);
        var bits = root.Find("Psx/Ps1/bits.psx");
        Assert.True(BrowserTreeChecks.Toggle(checks, bits, true));
        var change = Assert.Single(events);
        Assert.Equal(new[] { root, root.Find("Psx"), root.Find("Psx/Ps1"), bits },
            change.Changes.Select(item => item.Node));
        Assert.Equal(new bool?[] { null, null, null, true }, change.Changes.Select(item => item.IsChecked));
        Assert.True(BrowserTreeChecks.Toggle(checks, bits, true));
        Assert.Single(events);
    }

    /// <summary>Without an owner, for a node the owner does not hold, or after the opening retired, a click changes nothing.</summary>
    [Fact]
    public async Task ClicksWithoutACurrentOwnerOrNodeChangeNothing()
    {
        await using var owner = await OpenAsync();
        var root = BrowseTestNode.Sample();
        var checks = Attach(owner, root);
        var file = root.Find("top.txt");
        Assert.False(BrowserTreeChecks.Toggle<BrowseTestNode>(null, file, true));
        Assert.False(BrowserTreeChecks.StateOf<BrowseTestNode>(null, file));
        var stranger = new BrowseTestNode("stranger.txt", BrowseTestKind.File);
        Assert.False(BrowserTreeChecks.Toggle(checks, stranger, true));
        Assert.False(BrowserTreeChecks.StateOf(checks, stranger));
        await owner.ReplaceAsync(new TestAssetSource("source"), TestContext.Current.CancellationToken);
        Assert.False(BrowserTreeChecks.Toggle(checks, file, true));
        Assert.False(BrowserTreeChecks.StateOf(checks, file));
        Assert.Equal(0, checks.SelectedCount);
    }

    /// <summary>Opens an in-memory session with the source identity the check owner's references use.</summary>
    /// <returns>The opened session, which the calling test must dispose.</returns>
    private static async Task<BrowserSession> OpenAsync()
    {
        var owner = new BrowserSession();
        await owner.ReplaceAsync(new TestAssetSource("source"), TestContext.Current.CancellationToken);
        return owner;
    }

    /// <summary>Attaches the sample tree: every node is checkable, and every node but a folder is exported.</summary>
    /// <param name="owner">The session supplying the current snapshot.</param>
    /// <param name="root">The tree's root.</param>
    /// <returns>An unchecked owner.</returns>
    private static AssetCheckSelection<BrowseTestNode> Attach(BrowserSession owner, BrowseTestNode root)
    {
        return new AssetCheckSelection<BrowseTestNode>(owner.Current!, [root], static node => node.Children,
            static node => node.IsFolder ? null : new AssetReference("source", PathOf(node)));
    }

    /// <summary>A node's path below the root, "/" between names.</summary>
    /// <param name="node">A node of the sample tree.</param>
    /// <returns>The path.</returns>
    private static string PathOf(BrowseTestNode node)
    {
        var names = new List<string>();
        for (var current = node; current.Parent is not null; current = current.Parent)
        {
            names.Add(current.Name);
        }

        names.Reverse();
        return string.Join('/', names);
    }
}
