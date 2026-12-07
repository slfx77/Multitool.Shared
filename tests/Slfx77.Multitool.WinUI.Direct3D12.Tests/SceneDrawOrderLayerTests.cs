// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.WinUI.Direct3D12.Scenes;
using Xunit;
using SceneDrawOrder = Slfx77.Multitool.WinUI.Direct3D12.Scenes.SceneDrawOrder;

namespace Slfx77.Multitool.WinUI.Direct3D12.Tests;

/// <summary>
///     Checks that a layer toggle reaches the draw order through a presentation update of the same published pose:
///     the hidden placement leaves the order and returns.
/// </summary>
/// <remarks>
///     This portable project does not compile SceneRenderer, so the renderer's own toggle path (no restage, one
///     redraw) is not exercised here.
/// </remarks>
public sealed class SceneDrawOrderLayerTests
{
    private static readonly int[] BothNodes = [0, 1];
    private static readonly int[] NearNode = [0];

    /// <summary>Hiding a layer drops its placement from the next order and showing it restores it.</summary>
    [Fact]
    public void HiddenLayerLeavesTheDrawOrderAndReturns()
    {
        var token = TestContext.Current.CancellationToken;
        var document = Layered();
        var pose = Posed(document);
        var layers = new SceneLayerVisibility(document);
        var presentation = ScenePresentationWorkspace.CreateForPose(pose, layers, token);
        var camera = Camera();
        presentation.Update(pose, null, token);
        var order = new SceneDrawOrder(pose, presentation);
        order.Update(camera, presentation, token);
        Assert.Equal(BothNodes, Nodes(pose, order));

        Assert.True(layers.SetShown("far", false));
        Assert.False(presentation.IsCurrentFor(pose));
        presentation.Update(pose, null, token);
        order.Update(camera, presentation, token);
        Assert.Equal(NearNode, Nodes(pose, order));

        Assert.True(layers.SetShown("far", true));
        presentation.Update(pose, null, token);
        order.Update(camera, presentation, token);
        Assert.Equal(BothNodes, Nodes(pose, order));
    }

    /// <summary>Maps the ordered draw indices to their source nodes.</summary>
    /// <param name="pose">The pose whose instances the order indexes.</param>
    /// <param name="order">An updated draw order.</param>
    /// <returns>The drawn source node indices, ascending; the order itself is pinned by SceneDrawOrderTests.</returns>
    private static int[] Nodes(ScenePoseWorkspace pose, SceneDrawOrder order)
    {
        var nodes = new List<int>();
        foreach (var index in order.Indices)
        {
            nodes.Add(pose.Instances[index].NodeIndex);
        }

        nodes.Sort();
        return [.. nodes];
    }

    /// <summary>Evaluates the rest pose for a document's only scene.</summary>
    /// <param name="document">The source.</param>
    /// <returns>A published pose.</returns>
    private static ScenePoseWorkspace Posed(ModelDocument document)
    {
        var token = TestContext.Current.CancellationToken;
        var evaluator = new ScenePoseEvaluator(document, token);
        var workspace = evaluator.CreateWorkspace(0, token);
        evaluator.EvaluateRest(workspace, token);
        return workspace;
    }

    /// <summary>A camera at the origin looking toward increasing Z with an orthographic volume around both triangles.</summary>
    /// <returns>One coherent camera sample.</returns>
    private static SceneRenderParameters Camera()
    {
        var eye = Vector3.Zero;
        var view = Matrix4x4.CreateLookAt(eye, eye + Vector3.UnitZ, Vector3.UnitY);
        var projection = Matrix4x4.CreateOrthographic(8, 8, -1000, 1000);
        return new SceneRenderParameters(view * projection, eye, Vector3.UnitZ, Vector3.Zero, -Vector3.UnitZ, 1f,
            Vector3.Zero);
    }

    /// <summary>Places one opaque triangle on root 0 (set "near") and one on root 1 (set "far"), both shown.</summary>
    /// <returns>A source document with two placements.</returns>
    private static ModelDocument Layered()
    {
        SceneVertex[] vertices =
        [
            new(new Vector3(0f, 0f, 1f), Vector3.UnitY, Vector4.One, Vector2.Zero),
            new(new Vector3(1f, 0f, 1f), Vector3.UnitY, Vector4.One, Vector2.Zero),
            new(new Vector3(0f, 1f, 1f), Vector3.UnitY, Vector4.One, Vector2.Zero)
        ];
        return new ModelDocument("test", "layer-order", [new SceneDefinition("scene", [0, 1])],
            [
                new SceneNode("near", Matrix4x4.Identity, meshIndex: 0),
                new SceneNode("far", Matrix4x4.CreateTranslation(1f, 1f, 0f), meshIndex: 0)
            ],
            [new SceneMesh("mesh", [new ScenePrimitive("p0", vertices, [0, 1, 2], 0)])],
            [new SceneMaterial("opaque", Vector4.One)], [], [],
            layerSets:
            [
                new SceneLayerSet("near", "near", [0], true, "test.kind"),
                new SceneLayerSet("far", "far", [1], true, "test.kind")
            ]);
    }
}
