// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;

namespace Slfx77.Multitool.Media.Blender.Tests;

/// <summary>
///     Checks <see cref="BlendLayerVisibility" />, the writer's restatement of the importer's layer collections, on
///     hierarchies whose answer is worked out by hand from <c>import_model.py</c>, each rule able to fail on its own node.
/// </summary>
/// <remarks>
///     The hierarchy: root (0) with children group (1) and both (2); group with children nested (3) and inherits
///     (4). Sets: "off" lists group (default off), "on" lists nested (default on), "shared-off" and "shared-on" both list
///     both (default off and on). The importer links "on" under "off", because "off" lists nested's nearest listed
///     ancestor.
///     Under the default selection: root is listed by no set, nor is any ancestor, so it stays in the scene collection and
///     is
///     shown; nested is in a visible set nested inside a hidden one, so it is hidden (a reading without nesting shows it);
///     both is in one hidden and one visible set, so it is shown (a reading that needs every set visible hides it);
///     inherits
///     is listed by no set and takes group's, so it is hidden (a reading that shows unlisted nodes shows it).
/// </remarks>
public sealed class BlendLayerVisibilityTests
{
    /// <summary>
    ///     Default and All show the default-on sets; Explicit shows exactly the named sets. A named set nested in an
    ///     unnamed one stays hidden ("on"), and a node listed by a set of its own follows that set even when its parent is
    ///     shown ("off": nested is hidden under a shown group, while inherits, listed by no set, follows group).
    /// </summary>
    /// <param name="mode">The selection mode.</param>
    /// <param name="ids">The comma-separated explicit identities, or empty.</param>
    /// <param name="expected">One character per node in index order, 1 shown and 0 hidden.</param>
    [Theory]
    [InlineData(ModelLayerSelectionMode.Default, "", "10100")]
    [InlineData(ModelLayerSelectionMode.All, "", "10100")]
    [InlineData(ModelLayerSelectionMode.Explicit, "off,on", "11011")]
    [InlineData(ModelLayerSelectionMode.Explicit, "on", "10000")]
    [InlineData(ModelLayerSelectionMode.Explicit, "off", "11001")]
    public void ShownNodesFollowTheImportersCollections(ModelLayerSelectionMode mode, string ids, string expected)
    {
        SceneNode[] nodes =
        [
            new("root", Matrix4x4.Identity, [1, 2]),
            new("group", Matrix4x4.Identity, [3, 4]),
            new("both", Matrix4x4.Identity),
            new("nested", Matrix4x4.Identity),
            new("inherits", Matrix4x4.Identity)
        ];
        SceneLayerSet[] sets =
        [
            new("off", "off", [1], false, "fixture.layer"),
            new("on", "on", [3], true, "fixture.layer"),
            new("shared-off", "shared-off", [2], false, "fixture.layer"),
            new("shared-on", "shared-on", [2], true, "fixture.layer")
        ];
        Assert.Equal(expected, Shown(nodes, sets, Selection(mode, ids)));
    }

    /// <summary>
    ///     When the chain of enclosing sets loops, the importer links each set in the loop under the scene
    ///     collection, so each follows only its own choice. Here "a" lists node 2, whose parent "b" lists, and "b"'s first
    ///     member, node 3, has the parent "a" lists: a loop. "a" is shown although "b" is hidden (a reading that linked "a"
    ///     under "b" hides node 2), and the walk ends.
    /// </summary>
    [Fact]
    public void ALoopOfEnclosingSetsLinksEachUnderTheScene()
    {
        SceneNode[] nodes =
        [
            new("root", Matrix4x4.Identity, [1]),
            new("one", Matrix4x4.Identity, [2]),
            new("two", Matrix4x4.Identity, [3]),
            new("three", Matrix4x4.Identity)
        ];
        SceneLayerSet[] sets =
        [
            new("a", "a", [2], true, "fixture.layer"),
            new("b", "b", [3, 1], false, "fixture.layer")
        ];
        Assert.Equal("1010", Shown(nodes, sets, new ModelLayerSelection()));
    }

    /// <summary>A document without layer sets shows every node, whatever the selection mode.</summary>
    [Fact]
    public void WithoutLayerSetsEveryNodeIsShown()
    {
        SceneNode[] nodes = [new("root", Matrix4x4.Identity, [1]), new("child", Matrix4x4.Identity)];
        Assert.Equal("11", Shown(nodes, [], new ModelLayerSelection(ModelLayerSelectionMode.All)));
    }

    /// <summary>Builds the selection.</summary>
    /// <param name="mode">The selection mode.</param>
    /// <param name="ids">The comma-separated explicit identities, or empty.</param>
    /// <returns>The selection.</returns>
    private static ModelLayerSelection Selection(ModelLayerSelectionMode mode, string ids)
    {
        return new ModelLayerSelection(mode, ids.Length == 0 ? null : ids.Split(','));
    }

    /// <summary>Runs the visibility over a mesh-free document.</summary>
    /// <param name="nodes">The hierarchy.</param>
    /// <param name="sets">The layer sets.</param>
    /// <param name="selection">The selection.</param>
    /// <returns>One character per node in index order, 1 shown and 0 hidden.</returns>
    private static string Shown(SceneNode[] nodes, SceneLayerSet[] sets, ModelLayerSelection selection)
    {
        var document = new ModelDocument("fixture", "layers", [new SceneDefinition("scene", [0])], nodes, [],
            layerSets: sets);
        var shown = BlendLayerVisibility.ShownNodes(document, selection, TestContext.Current.CancellationToken);
        return string.Concat(shown.Select(static value => value ? '1' : '0'));
    }
}
