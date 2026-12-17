// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Browsing;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks the level and Up rules lifted from BMT's ExploreLevels.</summary>
public sealed class BrowserLevelsTests
{
    /// <summary>At the root of what was opened Up offers nothing.</summary>
    [Fact]
    public void OfferAtRootHasNoDestination()
    {
        var root = BrowseTestNode.Sample();
        var offer = Offer(root, root);
        Assert.False(offer.CanGoUp);
        Assert.Null(offer.Destination);
        Assert.Null(offer.DestinationName);
    }

    /// <summary>The opened root is the top even when the application's tree continues above it.</summary>
    [Fact]
    public void OfferAtRootIgnoresTheRootsOwnParent()
    {
        var opened = BrowseTestNode.Sample().Find("Archives");
        Assert.NotNull(opened.Parent);
        Assert.False(Offer(opened, opened).CanGoUp);
    }

    /// <summary>Below the root Up offers the level's parent and names it for the tooltip.</summary>
    [Fact]
    public void OfferFromFolderNamesParent()
    {
        var root = BrowseTestNode.Sample();
        var offer = Offer(root, root.Find("Psx/Ps1"));
        Assert.True(offer.CanGoUp);
        Assert.Same(root.Find("Psx"), offer.Destination);
        Assert.Equal("Psx", offer.DestinationName);
        Assert.Same(root, Offer(root, root.Find("Psx")).Destination);
    }

    /// <summary>An archive entered in place goes up to the folder that lists it.</summary>
    [Fact]
    public void OfferFromEnteredArchiveNamesItsFolder()
    {
        var root = BrowseTestNode.Sample();
        var offer = Offer(root, root.Find("Archives/Wad/CD.WAD"));
        Assert.Equal("Wad", offer.DestinationName);
    }

    /// <summary>Nothing selected is shown at the root.</summary>
    [Fact]
    public void LevelOfNullIsRoot()
    {
        var root = BrowseTestNode.Sample();
        Assert.Same(root, LevelOf(root, null));
    }

    /// <summary>A file is shown by its parent.</summary>
    [Fact]
    public void LevelOfLeafIsParentLevel()
    {
        var root = BrowseTestNode.Sample();
        Assert.Same(root.Find("Psx/Ps1"), LevelOf(root, root.Find("Psx/Ps1/bits.psx")));
        Assert.Same(root.Find("Archives/Wad/CD.WAD"), LevelOf(root, root.Find("Archives/Wad/CD.WAD/readme.txt")));
    }

    /// <summary>A level node is its own level.</summary>
    [Fact]
    public void LevelOfLevelNodeIsItself()
    {
        var root = BrowseTestNode.Sample();
        Assert.Same(root.Find("Psx"), LevelOf(root, root.Find("Psx")));
        Assert.Same(root.Find("Archives/Wad/CD.WAD"), LevelOf(root, root.Find("Archives/Wad/CD.WAD")));
    }

    /// <summary>Offers Up with the sample tree's delegates.</summary>
    /// <param name="root">The opened root.</param>
    /// <param name="level">The level shown.</param>
    /// <returns>The offer.</returns>
    private static BrowserUpOffer<BrowseTestNode> Offer(BrowseTestNode root, BrowseTestNode level) =>
        BrowserLevels.Offer(root, level, node => node.Parent, node => node.Name);

    /// <summary>Finds a node's level with the sample tree's delegates.</summary>
    /// <param name="root">The opened root.</param>
    /// <param name="node">The node, or null.</param>
    /// <returns>The level.</returns>
    private static BrowseTestNode LevelOf(BrowseTestNode root, BrowseTestNode? node) =>
        BrowserLevels.LevelOf(root, node, candidate => candidate.IsEnterable, candidate => candidate.Parent);
}
