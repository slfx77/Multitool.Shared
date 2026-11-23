// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Composition;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks authored visibility independently of transforms and visibility animation.</summary>
public sealed class SceneNodeVisibilityTests
{
    /// <summary>Hidden rest is inherited for drawing while each node retains its local visibility and transform.</summary>
    [Fact]
    public void HiddenRestRetainsHierarchyAndDefaultVisibleChildren()
    {
        var token = TestContext.Current.CancellationToken;
        var source = Source();
        Assert.True(ScenePresentationWorkspace.HasEffects(source));
        var evaluator = new ScenePoseEvaluator(source, token);
        var pose = evaluator.CreateWorkspace(0, token);
        evaluator.EvaluateRest(pose, token);
        Assert.False(pose.IsNodeVisible(0));
        Assert.True(pose.IsNodeVisible(1));
        var presentation = new ScenePresentationWorkspace(source, 0, token);
        presentation.Update(pose, null, token);
        Assert.False(presentation.IsVisible(0));
        Assert.False(presentation.IsVisible(1));
        Assert.Equal(Matrix4x4.CreateTranslation(2, 0, 0), presentation.GetWorldTransform(1));
    }

    /// <summary>Seeking and partial layers use hidden authored rest rather than accumulating previous visibility.</summary>
    [Fact]
    public void AnimatedVisibilityResetsToHiddenRestAndUsesItsResidual()
    {
        var token = TestContext.Current.CancellationToken;
        var source = Source([
            new SceneAnimation("toggle", [], propertyTracks:
            [
                new ScenePropertyTrack(new ScenePropertyTarget(ScenePropertyKind.NodeVisibility, 0),
                    new SceneCurve(1, [0, 1], [1, 0], SceneInterpolation.Step))
            ])
        ]);
        var evaluator = new ScenePoseEvaluator(source, token);
        var pose = evaluator.CreateWorkspace(0, token);
        var presentation = new ScenePresentationWorkspace(source, 0, token);
        foreach (var time in new float[] { 0, 1, 0 })
        {
            evaluator.EvaluateClip(pose, 0, time, token);
            presentation.Update(pose, null, token);
            Assert.Equal(time == 0, presentation.IsVisible(1));
        }

        evaluator.EvaluateLayers(pose, [new SceneAnimationLayer(0, 0, MathF.BitDecrement(.5f))], 0, token);
        Assert.False(pose.IsNodeVisible(0));
        evaluator.EvaluateLayers(pose, [new SceneAnimationLayer(0, 0, .5f)], 0, token);
        Assert.True(pose.IsNodeVisible(0));
        evaluator.EvaluateLayers(pose, [], 0, token);
        Assert.False(pose.IsNodeVisible(0));
        evaluator.EvaluateClip(pose, 0, 0, token);
        evaluator.EvaluateRest(pose, token);
        Assert.False(pose.IsNodeVisible(0));
        Assert.False(source.Nodes[0].Visible);
    }

    /// <summary>Independent placements preserve matrix and TRS rest visibility without hiding their helper roots.</summary>
    [Fact]
    public void CompositionPreservesEachAuthoredNodeVisibility()
    {
        var token = TestContext.Current.CancellationToken;
        var source = Source();
        var result = ModelSceneComposer.Compose("composed",
            [
                new ModelScenePlacement("first", source, Matrix4x4.Identity),
                new ModelScenePlacement("second", source, Matrix4x4.CreateTranslation(10, 0, 0))
            ],
            SceneUnits.Unknown, cancellationToken: token);
        foreach (var placement in result.Placements)
        {
            Assert.False(result.Document.Nodes[placement.NodeOffset].Visible);
            Assert.True(result.Document.Nodes[placement.NodeOffset + 1].Visible);
        }

        var evaluator = new ScenePoseEvaluator(result.Document, token);
        var pose = evaluator.CreateWorkspace(0, token);
        evaluator.EvaluateRest(pose, token);
        var presentation = new ScenePresentationWorkspace(result.Document, 0, token);
        presentation.Update(pose, null, token);
        foreach (var placement in result.Placements)
        {
            Assert.False(presentation.IsVisible(placement.NodeOffset + 1));
        }
    }

    /// <summary>Creates a hidden matrix parent and default-visible authored TRS child.</summary>
    /// <param name="animations">Optional visibility clips targeting the parent.</param>
    /// <returns>An immutable transform hierarchy with no geometry dependency.</returns>
    private static ModelDocument Source(IEnumerable<SceneAnimation>? animations = null)
    {
        return new ModelDocument("fixture", "visibility", [new SceneDefinition("scene", [0])],
        [
            new SceneNode("parent", Matrix4x4.Identity, [1]) { Visible = false },
            new SceneNode("child", new SceneTrs(new Vector3(2, 0, 0), Quaternion.Identity, Vector3.One))
        ], [], animations: animations);
    }
}
