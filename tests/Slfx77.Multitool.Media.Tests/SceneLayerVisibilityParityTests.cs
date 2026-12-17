// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Models;
using Xunit;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>
///     Checks that the shared layer rule draws what the glTF layer planner writes, and that one layer state reaches
///     both alternating sample pairs.
/// </summary>
public sealed class SceneLayerVisibilityParityTests
{
    private static readonly string[] Ids = ["first", "second", "third"];

    /// <summary>
    ///     For the default selection and each sole explicit selection, a node is drawn by the written scene exactly when
    ///     the shared rule shows it, including a shown descendant under a hidden listed ancestor.
    /// </summary>
    /// <param name="selected">The explicit layer identity, or null for the source defaults.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("first")]
    [InlineData("second")]
    [InlineData("third")]
    public void SharedRuleMatchesTheGltfLayerPlan(string? selected)
    {
        var token = TestContext.Current.CancellationToken;
        var source = Layered();
        var selection = selected is null
            ? new ModelLayerSelection()
            : new ModelLayerSelection(ModelLayerSelectionMode.Explicit, [selected]);
        var plan = ModelGltfLayers.Plan(source, selection, token);
        Assert.True(plan.IsSupported);
        var written = ModelGltfLayers.Apply(source, plan, token);
        var drawn = new bool[source.Nodes.Count];
        foreach (var node in Reachable(written, written.DefaultSceneIndex))
        {
            drawn[node] = written.Nodes[node].MeshIndex is not null;
        }

        var states = selected is null ? null : Ids.ToDictionary(static id => id, id => id == selected);
        Assert.Equal(drawn, SceneLayerVisibility.ResolveLocal(source, states));
    }

    /// <summary>
    ///     One layer state is shared by reference, so a toggle reaches a presentation updated from either alternating
    ///     sample pair without sampling again.
    /// </summary>
    [Fact]
    public void ToggleReachesBothAlternatingSamplePairs()
    {
        var token = TestContext.Current.CancellationToken;
        var source = Layered();
        var evaluator = new SceneSampleEvaluator(source, cancellationToken: token);
        var sample = evaluator.CreateWorkspace(0, token);
        evaluator.EvaluateRest(sample, token);
        var first = sample.Pose;
        evaluator.EvaluateRest(sample, token);
        var second = sample.Pose;
        Assert.NotSame(first, second);

        var layers = new SceneLayerVisibility(source);
        var presentation = ScenePresentationWorkspace.CreateForPose(first, layers, token);
        presentation.Update(first, null, token);
        Assert.True(presentation.IsVisible(1));
        var revision = sample.Revision;
        Assert.True(layers.SetShown("first", false));
        Assert.False(presentation.IsCurrentFor(first));
        presentation.Update(first, null, token);
        Assert.False(presentation.IsVisible(1));
        presentation.Update(second, null, token);
        Assert.False(presentation.IsVisible(1));
        Assert.True(presentation.IsVisible(0));
        Assert.True(layers.SetShown("first", true));
        Assert.False(presentation.IsCurrentFor(second));
        presentation.Update(second, null, token);
        Assert.True(presentation.IsVisible(1));
        Assert.Equal(revision, sample.Revision);
    }

    /// <summary>
    ///     Builds root 0 with children 1 and 4, node 2 under 1 and node 3 under 2, each with a mesh; "first" lists 1
    ///     and 4 and is on, "second" lists 3 and is off, "third" lists 4 and is off.
    /// </summary>
    /// <returns>A lit source with one shared triangle mesh.</returns>
    private static ModelDocument Layered()
    {
        return new ModelDocument("fixture", "layers", [new SceneDefinition("scene", [0])],
            [
                new SceneNode("root", Matrix4x4.Identity, [1, 4], 0),
                new SceneNode("first", Matrix4x4.Identity, [2], 0),
                new SceneNode("inherits", Matrix4x4.Identity, [3], 0),
                new SceneNode("second", Matrix4x4.Identity, meshIndex: 0),
                new SceneNode("overlap", Matrix4x4.Identity, meshIndex: 0)
            ],
            [
                new SceneMesh("triangle", [
                    new ScenePrimitive("triangle",
                    [
                        new SceneVertex(Vector3.Zero, Vector3.UnitZ, Vector4.One, Vector2.Zero),
                        new SceneVertex(Vector3.UnitX, Vector3.UnitZ, Vector4.One, Vector2.UnitX),
                        new SceneVertex(Vector3.UnitY, Vector3.UnitZ, Vector4.One, Vector2.UnitY)
                    ], [0, 1, 2], 0)
                ])
            ],
            [new SceneMaterial("same", Vector4.One, unlit: false)],
            layerSets:
            [
                new SceneLayerSet("first", "same", [1, 4], true, "source.kind"),
                new SceneLayerSet("second", "same", [3], false, "source.kind"),
                new SceneLayerSet("third", "same", [4], false, "source.kind")
            ]);
    }

    /// <summary>Enumerates the roots and children a written scene actually reaches.</summary>
    /// <param name="document">The written document.</param>
    /// <param name="scene">The scene index.</param>
    /// <returns>Reachable node indices in breadth-first order.</returns>
    private static List<int> Reachable(ModelDocument document, int scene)
    {
        var result = new List<int>(document.Scenes[scene].RootNodeIndices);
        for (var index = 0; index < result.Count; index++)
        {
            TestContext.Current.CancellationToken.ThrowIfCancellationRequested();
            result.AddRange(document.Nodes[result[index]].Children);
        }

        return result;
    }
}
