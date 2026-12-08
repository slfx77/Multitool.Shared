// SPDX-License-Identifier: 0BSD
// Owned BMT adaptation; see Browsing/NOTICE.md in Core for source provenance.

using Slfx77.Multitool.Core.Browsing;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>
///     Checks the asset tree's Up one level choice, ported from BMT's ExploreLevels facts: the parent level inside the
///     tree, the folder a container was opened from at its root, nowhere at the top of what was opened, and with no
///     tree only the way back. Each fact names its near miss.
/// </summary>
public sealed class BrowserTreeUpTests
{
    /// <summary>The way back out of the opened container: the folder that holds it.</summary>
    private const string HoldingFolder = "Data";

    /// <summary>
    ///     At the top of what was opened (no level given, or the root), with no container, there is no level above: Up
    ///     one level shows, does nothing and names nowhere. The near miss walks above the opened folder.
    /// </summary>
    [Fact]
    public void AtTheTopNothingIsAbove()
    {
        var root = BrowseTestNode.Sample();
        AssertNothingAbove(Choose(root, null, null));
        AssertNothingAbove(Choose(root, root, null));
    }

    /// <summary>
    ///     At the root of a container opened from a folder's tree, one level up is the folder that holds it, named as
    ///     that folder is. The near miss shows nothing above the container's root.
    /// </summary>
    [Fact]
    public void ContainerRootLeavesForTheHoldingFolder()
    {
        var container = new BrowseTestNode("CD.WAD", BrowseTestKind.Folder);
        var choice = Choose(container, container, HoldingFolder);
        Assert.NotNull(choice);
        Assert.True(choice.LeavesContainer);
        Assert.True(choice.Enabled);
        Assert.Null(choice.Destination);
        Assert.Equal(HoldingFolder, choice.DestinationName);
    }

    /// <summary>
    ///     Inside a container, below its root, Up one level stays inside it: the parent folder, not the holding folder.
    ///     The near miss leaves the whole container from a folder deep inside it.
    /// </summary>
    [Fact]
    public void InsideAContainerStaysInsideItUntilItsRoot()
    {
        var root = BrowseTestNode.Sample();
        var choice = Choose(root, root.Find("Psx/Ps1"), HoldingFolder);
        Assert.NotNull(choice);
        Assert.False(choice.LeavesContainer);
        Assert.True(choice.Enabled);
        Assert.Same(root.Find("Psx"), choice.Destination);
        Assert.Equal("Psx", choice.DestinationName);
    }

    /// <summary>
    ///     No tree shown (the presentation not ready, or failed) and a holder present: Up one level still shows and
    ///     leaves for the holding folder; with no holder it hides. The near miss hides it whenever the tree is missing,
    ///     which left no way back in the pane.
    /// </summary>
    [Fact]
    public void NoTreeKeepsTheWayBackOnly()
    {
        var choice = Choose(null, null, HoldingFolder);
        Assert.NotNull(choice);
        Assert.True(choice.LeavesContainer);
        Assert.True(choice.Enabled);
        Assert.Equal(HoldingFolder, choice.DestinationName);
        Assert.Null(Choose(null, null, null));
    }

    /// <summary>Up one level shows, does nothing and names nowhere.</summary>
    /// <param name="choice">The choice.</param>
    private static void AssertNothingAbove(BrowserTreeUpChoice<BrowseTestNode>? choice)
    {
        Assert.NotNull(choice);
        Assert.False(choice.Enabled);
        Assert.False(choice.LeavesContainer);
        Assert.Null(choice.Destination);
        Assert.Null(choice.DestinationName);
    }

    /// <summary>Chooses with the sample tree's delegates, from the tree's offer when a tree is shown.</summary>
    /// <param name="root">The opened root, or null when no tree is shown.</param>
    /// <param name="level">The level shown, or null for the root.</param>
    /// <param name="containerExitName">The way back out of the opened container, or null outside one.</param>
    /// <returns>The choice, or null when Up one level hides.</returns>
    private static BrowserTreeUpChoice<BrowseTestNode>? Choose(BrowseTestNode? root, BrowseTestNode? level,
        string? containerExitName)
    {
        var offer = root is null
            ? null
            : BrowserLevels.Offer(root, level ?? root, node => node.Parent, node => node.Name);
        return BrowserTreeUp.Choose(offer, containerExitName);
    }
}
