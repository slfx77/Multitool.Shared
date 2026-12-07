// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Browsing;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks the Include subfolders listing lifted from BMT over an application-shaped tree.</summary>
public sealed class BrowserFolderListingTests
{
    private static readonly string[] RootShallow = ["Archives", "Psx", "empty", "top.txt", "theme.wav"];

    private static readonly string[] RootDeep =
        ["Archives", "Psx", "empty", "top.txt", "theme.wav", "test.pkr", "CD.WAD", "CD.HED", "bits.psx", "ring.psx"];

    private static readonly string[] ArchivesShallow = ["Wad", "test.pkr"];
    private static readonly string[] ArchivesDeep = ["Wad", "test.pkr", "CD.WAD", "CD.HED"];
    private static readonly string[] EnteredShallow = ["levels", "readme.txt"];
    private static readonly string[] EnteredDeep = ["levels", "readme.txt", "a.bsp"];

    /// <summary>Without subfolders a level lists its own folders and files in their order, and nothing deeper.</summary>
    [Fact]
    public void ListsOwnChildrenOnlyWithoutSubfolders()
    {
        var root = BrowseTestNode.Sample();
        Assert.Equal(RootShallow, Names(List(root, false)));
        Assert.Equal(ArchivesShallow, Names(List(root.Find("Archives"), false)));
    }

    /// <summary>With subfolders each subfolder's files follow the level's own children, depth first, folders in order.</summary>
    [Fact]
    public void AppendsSubfolderFilesDepthFirst()
    {
        var root = BrowseTestNode.Sample();
        Assert.Equal(RootDeep, Names(List(root, true)));
        Assert.Equal(ArchivesDeep, Names(List(root.Find("Archives"), true)));
    }

    /// <summary>At every level the listing without subfolders is the first rows of the listing with them.</summary>
    [Fact]
    public void ShallowListingIsPrefixOfDeepListing()
    {
        foreach (var level in BrowseTestNode.Sample().Subtree().Where(node => node.IsEnterable))
        {
            var shallow = List(level, false);
            var deep = List(level, true);
            Assert.True(deep.Length >= shallow.Length);
            Assert.Equal(shallow, deep.Take(shallow.Length));
        }
    }

    /// <summary>An archive with loaded children stays one row: Include subfolders traverses only folders.</summary>
    [Fact]
    public void DoesNotTraverseNonFolderNodesWithChildren()
    {
        var root = BrowseTestNode.Sample();
        var deep = List(root, true);
        Assert.Contains(root.Find("Archives/Wad/CD.WAD"), deep);
        Assert.DoesNotContain(root.Find("Archives/Wad/CD.WAD/readme.txt"), deep);
        Assert.DoesNotContain(root.Find("Archives/Wad/CD.WAD/levels/a.bsp"), deep);
    }

    /// <summary>An archive entered in place is a level: its folders are traversed like a folder's.</summary>
    [Fact]
    public void EnteredArchiveListsItsFolderFiles()
    {
        var archive = BrowseTestNode.Sample().Find("Archives/Wad/CD.WAD");
        Assert.Equal(EnteredShallow, Names(List(archive, false)));
        Assert.Equal(EnteredDeep, Names(List(archive, true)));
    }

    /// <summary>IsListed gives exactly Build's membership for every level, node and choice.</summary>
    [Fact]
    public void IsListedAgreesWithBuildForEveryNode()
    {
        var nodes = BrowseTestNode.Sample().Subtree().ToArray();
        foreach (var include in new[] { false, true })
        {
            foreach (var level in nodes.Where(node => node.IsEnterable))
            {
                var listed = List(level, include).ToHashSet();
                foreach (var node in nodes)
                {
                    Assert.Equal(listed.Contains(node),
                        BrowserFolderListing.IsListed(level, node, n => n.Parent, n => n.IsFolder, include));
                }
            }
        }
    }

    /// <summary>The check box applies only where a level has a folder child, including inside an entered archive.</summary>
    [Fact]
    public void HasSubfolderFalseWithoutFolderChild()
    {
        var root = BrowseTestNode.Sample();
        Assert.True(HasSubfolder(root));
        Assert.True(HasSubfolder(root.Find("Archives/Wad/CD.WAD")));
        Assert.False(HasSubfolder(root.Find("Psx/Ps1")));
        Assert.False(HasSubfolder(root.Find("empty")));
        Assert.False(HasSubfolder(root.Find("Archives/test.pkr")));
    }

    /// <summary>Each listing is a new array the caller owns, so a lazy tile collection can adopt it without copying.</summary>
    [Fact]
    public void EveryBuildReturnsANewArray()
    {
        var root = BrowseTestNode.Sample();
        var first = List(root, true);
        var second = List(root, true);
        Assert.NotSame(first, second);
        Assert.Equal(first, second);
        Assert.Empty(List(root.Find("empty"), true));
    }

    /// <summary>A canceled token stops a listing that may run on a worker.</summary>
    [Fact]
    public void CanceledTokenStopsListing()
    {
        using var canceled = new CancellationTokenSource();
        canceled.Cancel();
        Assert.Throws<OperationCanceledException>(() =>
            BrowserFolderListing.Build(BrowseTestNode.Sample(), n => n.Children, n => n.IsFolder, true,
                canceled.Token));
    }

    /// <summary>Lists a level with the sample tree's delegates.</summary>
    /// <param name="level">The level.</param>
    /// <param name="includeSubfolders">The choice.</param>
    /// <returns>The listing.</returns>
    private static BrowseTestNode[] List(BrowseTestNode level, bool includeSubfolders) =>
        BrowserFolderListing.Build(level, node => node.Children, node => node.IsFolder, includeSubfolders,
            TestContext.Current.CancellationToken);

    /// <summary>Whether the check box applies at a level of the sample tree.</summary>
    /// <param name="level">The level.</param>
    /// <returns>The answer.</returns>
    private static bool HasSubfolder(BrowseTestNode level) =>
        BrowserFolderListing.HasSubfolder(level, node => node.Children, node => node.IsFolder);

    /// <summary>The names of listed nodes, in order.</summary>
    /// <param name="nodes">The listing.</param>
    /// <returns>Their names.</returns>
    private static string[] Names(IEnumerable<BrowseTestNode> nodes) => [.. nodes.Select(node => node.Name)];
}
