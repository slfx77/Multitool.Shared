using Slfx77.Multitool.Core.Assets;
using Slfx77.Multitool.Core.Browsing;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks recursive selection, safe virtual identities, and ambiguous companion lookup.</summary>
public sealed class AssetSelectionTests
{
    /// <summary>Clears descendant exclusions when a comparer equates a nonempty spelling with the source root.</summary>
    /// <param name="customComparer">Whether to exercise the fallback for string-only custom comparers.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ComparerEquivalentRootReplacesDescendantExclusions(bool customComparer)
    {
        StringComparer comparer = customComparer ? new CustomPathComparer(linguistic: true) : StringComparer.InvariantCulture;
        Assert.True(comparer.Equals("\u00ad", ""));
        var selection = new AssetSelection("source", comparer);
        selection.SetSelected("a/b", false);
        selection.SetSelected("\u00ad", true);
        Assert.True(selection.IsSelected("a/b"));
        selection.SetSelected("a/b", false);
        Assert.False(selection.IsSelected("a/b"));
        selection.SetSelected("", true);
        Assert.True(selection.IsSelected("a/b"));
    }

    /// <summary>Preserves nearest-rule behavior for comparers with and without span lookup support.</summary>
    /// <param name="customComparer">Whether to use a caller-defined comparer that only accepts strings.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void NearestRulesAndRootFallbackPreserveComparerSemantics(bool customComparer)
    {
        StringComparer comparer = customComparer ? new CustomPathComparer() : StringComparer.OrdinalIgnoreCase;
        var selection = new AssetSelection("source", comparer);
        Assert.False(selection.IsSelected(""));
        selection.SetSelected("", true);
        selection.SetSelected("textures", false);
        selection.SetSelected("textures/faces", true);
        selection.SetSelected("textures/faces/missing.dds", false);
        Assert.True(selection.IsSelected(""));
        Assert.True(selection.IsSelected("other/a.dds"));
        Assert.False(selection.IsSelected("TEXTURES"));
        Assert.False(selection.IsSelected("textures/skin.dds"));
        Assert.True(selection.IsSelected("Textures\\Faces\\a.dds"));
        Assert.False(selection.IsSelected("textures/faces/missing.dds"));
        Assert.True(selection.IsSelected("textures-old/a.dds"));
        selection.SetSelected("textures", true);
        Assert.True(selection.IsSelected("textures/faces/missing.dds"));
    }

    /// <summary>Preserves equality for culture comparers whose equivalent ancestors can have different string lengths.</summary>
    [Fact]
    public void LinguisticallyEquivalentAncestorsRetainSelection()
    {
        var comparer = StringComparer.InvariantCulture;
        Assert.True(comparer.Equals("textures", "tex\0tures"));
        // A soft hyphen is ignorable under the invariant linguistic comparer and is a valid virtual-name character.
        Assert.True(comparer.Equals("textures", "tex\u00adtures"));
        var selection = new AssetSelection("source", comparer);
        selection.SetSelected("textures", true);
        Assert.True(selection.IsSelected("tex\u00adtures/face.dds"));
        Assert.False(selection.IsSelected("textures-old/face.dds"));
        selection.SetSelected("tex\u00adtures/face.dds", false);
        Assert.False(selection.IsSelected("textures/face.dds"));
        selection.SetSelected("textures", true);
        Assert.True(selection.IsSelected("tex\u00adtures/face.dds"));
    }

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
