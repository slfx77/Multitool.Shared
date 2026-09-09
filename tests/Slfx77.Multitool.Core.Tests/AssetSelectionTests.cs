using Slfx77.Multitool.Core.Assets;
using Slfx77.Multitool.Core.Browsing;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks recursive selection, safe virtual identities, and ambiguous companion lookup.</summary>
public sealed class AssetSelectionTests
{
    /// <summary>Verifies that a folder selection excludes unchecked descendants and collapses case-equivalent file identities.</summary>
    [Fact]
    public void FolderSelectionPreservesIndividualExclusionsAndDeduplicatesEntries()
    {
        var selection = new AssetSelection("source", StringComparer.OrdinalIgnoreCase);
        selection.SetSelected("textures", true);
        selection.SetSelected("textures/faces/excluded.ddx", false);
        string[] paths = ["textures/a.ddx", "textures/A.ddx", "textures/faces/excluded.ddx", "textures-old/b.ddx"];
        var entries = paths.Select(path => new AssetEntry(new AssetReference("source", path), 0));
        var selected = selection.Resolve(entries);
        Assert.Single(selected);
        Assert.Equal("textures/a.ddx", selected[0].Reference.Path);
    }

    /// <summary>
    ///     Verifies that explicitly selecting a subtree replaces its previous exclusions without selecting unrelated
    ///     descendants first.
    /// </summary>
    [Fact]
    public void ExplicitSubtreeSelectionReplacesDescendantExclusions()
    {
        var selection = new AssetSelection("source", StringComparer.Ordinal);
        selection.SetSelected("", true);
        selection.SetSelected("textures", false);
        selection.SetSelected("textures/a.ddx", true);
        Assert.True(selection.IsSelected("textures/a.ddx"));
        Assert.False(selection.IsSelected("textures/b.ddx"));
        selection.SetSelected("textures", true);
        Assert.True(selection.IsSelected("textures/b.ddx"));
    }

    /// <summary>Verifies that source-relative asset identities reject platform roots and upward traversal.</summary>
    /// <param name="path">An absolute or escaping path that must fail identity construction.</param>
    [Theory]
    [InlineData("../outside")]
    [InlineData("a/../../outside")]
    [InlineData("/absolute")]
    [InlineData("C:\\outside")]
    [InlineData("\\\\server\\outside")]
    public void AssetIdentityRejectsTraversalAndAbsolutePaths(string path)
    {
        Assert.Throws<ArgumentException>(() => new AssetReference("source", path));
    }

    /// <summary>Verifies that sibling companions win and that a missing sibling leaves every filename match visible.</summary>
    [Fact]
    public async Task CompanionResolutionPrefersSiblingAndRetainsAmbiguity()
    {
        await using var source = new TestAssetSource("source", "scene/skin.dds", "other/skin.dds", "third/skin.dds");
        var sibling = await CompanionResolver.FindAsync(source, new AssetReference("source", "scene/actor.nif"),
            "skin.dds", TestContext.Current.CancellationToken);
        Assert.Single(sibling);
        Assert.Equal("scene/skin.dds", sibling[0].Reference.Path);
        var ambiguous = await CompanionResolver.FindAsync(source, new AssetReference("source", "missing/actor.nif"),
            "skin.dds", TestContext.Current.CancellationToken);
        Assert.Equal(3, ambiguous.Count);
    }
}
