// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Browsing;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks the tracked current level: entering, Up, the path text and the Up offer.</summary>
public sealed class BrowserLocationTests
{
    /// <summary>A new location shows the root, named by itself, with Up disabled.</summary>
    [Fact]
    public void StartsAtRootWithRootName()
    {
        var root = BrowseTestNode.Sample();
        var location = Create(root);
        Assert.Same(root, location.Current);
        Assert.True(location.IsAtRoot);
        Assert.Equal("TestData", location.DisplayPath);
        Assert.Equal([root], location.Trail);
        Assert.False(location.UpOffer.CanGoUp);
    }

    /// <summary>Entering folders tracks the level, its trail and its path, and notifies once per change.</summary>
    [Fact]
    public void EnterShowsLevelAndPath()
    {
        var root = BrowseTestNode.Sample();
        var location = Create(root);
        var changes = 0;
        location.Changed += (_, _) => changes++;
        Assert.True(location.Enter(root.Find("Psx")));
        Assert.True(location.Enter(root.Find("Psx/Ps1")));
        Assert.Same(root.Find("Psx/Ps1"), location.Current);
        Assert.Equal("TestData/Psx/Ps1", location.DisplayPath);
        Assert.Equal([root, root.Find("Psx"), root.Find("Psx/Ps1")], location.Trail);
        Assert.Equal(2, changes);
        Assert.True(location.Enter(root.Find("Psx/Ps1")));
        Assert.Equal(2, changes);
    }

    /// <summary>A file cannot be entered; the level stays and nothing is notified.</summary>
    [Fact]
    public void EnterRejectsFile()
    {
        var root = BrowseTestNode.Sample();
        var location = Create(root);
        var changes = 0;
        location.Changed += (_, _) => changes++;
        Assert.False(location.CanEnter(root.Find("top.txt")));
        Assert.False(location.Enter(root.Find("top.txt")));
        Assert.Same(root, location.Current);
        Assert.Equal(0, changes);
    }

    /// <summary>A node of another tree, such as a replaced source's, is refused.</summary>
    [Fact]
    public void EnterRejectsNodeOfAnotherTree()
    {
        var location = Create(BrowseTestNode.Sample());
        var other = BrowseTestNode.Sample();
        Assert.False(location.Contains(other.Find("Psx")));
        Assert.False(location.Enter(other.Find("Psx")));
        Assert.True(location.IsAtRoot);
    }

    /// <summary>Up shows the parent and returns the level left, so the browser can select it.</summary>
    [Fact]
    public void UpReturnsNodeLeft()
    {
        var root = BrowseTestNode.Sample();
        var location = Create(root);
        location.Enter(root.Find("Psx/Ps1"));
        Assert.Same(root.Find("Psx/Ps1"), location.GoUp());
        Assert.Same(root.Find("Psx"), location.Current);
        Assert.Equal("TestData/Psx", location.DisplayPath);
        Assert.Same(root.Find("Psx"), location.GoUp());
        Assert.True(location.IsAtRoot);
    }

    /// <summary>At the root Up does nothing and notifies nothing.</summary>
    [Fact]
    public void UpAtRootReturnsNull()
    {
        var location = Create(BrowseTestNode.Sample());
        var changes = 0;
        location.Changed += (_, _) => changes++;
        Assert.Null(location.GoUp());
        Assert.Equal(0, changes);
    }

    /// <summary>A location opened below a tree's top never goes above what was opened.</summary>
    [Fact]
    public void UpNeverLeavesTheOpenedRoot()
    {
        var opened = BrowseTestNode.Sample().Find("Archives");
        var location = Create(opened);
        Assert.Null(location.GoUp());
        Assert.Equal("Archives", location.DisplayPath);
        Assert.False(location.Enter(opened.Parent!));
    }

    /// <summary>The Up offer names the parent of the current level.</summary>
    [Fact]
    public void UpOfferNamesParent()
    {
        var root = BrowseTestNode.Sample();
        var location = Create(root);
        location.Enter(root.Find("Archives/Wad"));
        Assert.True(location.UpOffer.CanGoUp);
        Assert.Equal("Archives", location.UpOffer.DestinationName);
    }

    /// <summary>
    ///     An archive listed through Include subfolders is entered directly; its path shows every level and Up shows
    ///     the folder that holds it, not the level it was listed at.
    /// </summary>
    [Fact]
    public void DeepArchiveEntersDirectlyAndUpShowsItsFolder()
    {
        var root = BrowseTestNode.Sample();
        var location = Create(root);
        var archive = root.Find("Archives/Wad/CD.WAD");
        Assert.True(location.Enter(archive));
        Assert.Equal("TestData/Archives/Wad/CD.WAD", location.DisplayPath);
        Assert.Same(archive, location.GoUp());
        Assert.Same(root.Find("Archives/Wad"), location.Current);
    }

    /// <summary>A level on the trail, including the root, can be shown again (a later breadcrumb segment).</summary>
    [Fact]
    public void EnterTrailLevelGoesBack()
    {
        var root = BrowseTestNode.Sample();
        var location = Create(root);
        location.Enter(root.Find("Psx/Ps1"));
        Assert.True(location.Enter(location.Trail[0]));
        Assert.True(location.IsAtRoot);
        Assert.Equal("TestData", location.DisplayPath);
    }

    /// <summary>Creates a location over the sample tree's delegates.</summary>
    /// <param name="root">The opened root.</param>
    /// <returns>The location.</returns>
    internal static BrowserLocation<BrowseTestNode> Create(BrowseTestNode root) =>
        new(root, node => node.Parent, node => node.Name, node => node.IsEnterable);
}
