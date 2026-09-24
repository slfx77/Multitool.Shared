using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Xunit;
using static Slfx77.Multitool.Core.Tests.ScenePoseTestScenes;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Independent weighted point expectations distinguish complete linear skinning from truncation or DQS.</summary>
public sealed class ScenePoseDeformationTests
{
    /// <summary>All source slots, explicit binds and distinct instance skins contribute to the final point.</summary>
    /// <param name="count">Number of retained influences.</param>
    /// <param name="expectedX">Independently summed first-skin world X for the unit-X source vertex.</param>
    /// <param name="expectedY">Independently summed palette-indexed joint Y.</param>
    [Theory]
    [InlineData(4, 5.5f, 3.5f)]
    [InlineData(8, 4.4375f, 5.375f)]
    [InlineData(10, 4.8125f, 5.4375f)]
    public void CompleteInfluencesAndInstanceBindsProduceIndependentPoints(int count, float expectedX, float expectedY)
    {
        int[] palette = [9, 2, 7, 0, 8, 1, 6, 3, 5, 4];
        float[] binds = [11, -7, 3, 9, 0, 5, 2, 4, -2, 8];
        float[] weights = count switch
        {
            4 => [1 / 8f, 1 / 4f, 1 / 8f, 1 / 2f],
            8 => [1 / 16f, 1 / 16f, 2 / 16f, 2 / 16f, 3 / 16f, 3 / 16f, 2 / 16f, 2 / 16f],
            _ => [1 / 16f, 1 / 16f, 1 / 16f, 1 / 16f, 1 / 16f, 1 / 16f, 1 / 16f, 1 / 16f, 3 / 16f, 5 / 16f]
        };
        var influences = Influences(Enumerable.Range(0, count).ToArray(), weights);
        var nodes = Enumerable.Range(0, 10).Select(index => new SceneNode("same", Matrix4x4.CreateTranslation(0, index + 1, 0))).ToList();
        nodes.Add(new SceneNode("same", Matrix4x4.CreateTranslation(0, 0, 10), Enumerable.Range(0, 10)));
        nodes.Add(new SceneNode("same", Matrix4x4.Identity, meshIndex: 0, skinIndex: 0));
        nodes.Add(new SceneNode("same", Matrix4x4.CreateTranslation(20, 0, 0), [13], meshIndex: 0, skinIndex: 1));
        nodes.Add(new SceneNode("same", Matrix4x4.CreateTranslation(0, 6, 0), meshIndex: 0));
        var source = new ModelDocument("fixture", "same", [new SceneDefinition("same", [10, 11, 12])], nodes, [Triangle(influences)],
            skins: [new SceneSkin("same", palette, binds.Select(x => Matrix4x4.CreateTranslation(x, 0, 0)), 10),
                new SceneSkin("same", palette, binds.Select(x => Matrix4x4.CreateTranslation(x + 1, 0, 0)), 10)]);
        var evaluator = new ScenePoseEvaluator(source);
        var pose = evaluator.CreateWorkspace(0, cancellationToken: TestContext.Current.CancellationToken);
        evaluator.EvaluateRest(pose, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(new Vector3(expectedX, expectedY, 10), pose.GetWorldPositions(0).Span[1]);
        Assert.Equal(new Vector3(expectedX + 1, expectedY, 10), pose.GetWorldPositions(1).Span[1]);
        Assert.Equal(new Vector3(21, 6, 0), pose.GetWorldPositions(2).Span[1]);
        Assert.Equal(new Vector3(20, 6, 0), pose.WorldMatrices.Span[13].Translation);
        Assert.Equal(weights, influences.Weights.Take(count));
        Assert.Equal(palette, source.Skins[0].JointNodeIndices);
    }

    /// <summary>Rigid opposite rotations contract the midpoint under LBS; DQS would preserve its unit radius.</summary>
    [Fact]
    public void RigidCompatibleJointsStillUseLinearSkinningAfterMorph()
    {
        var plus = new Matrix4x4(0, 1, 0, 0, -1, 0, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1);
        var minus = new Matrix4x4(0, -1, 0, 0, 1, 0, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1);
        var target = new SceneMorphTarget("Eee", [Vector3.UnitX, Vector3.UnitX, Vector3.UnitX]);
        var source = new ModelDocument("fixture", "same", [new SceneDefinition("same", [2, 3])],
            [new SceneNode("same", plus), new SceneNode("same", minus), new SceneNode("same", Matrix4x4.Identity, [0, 1]),
             new SceneNode("same", Matrix4x4.CreateTranslation(100, 0, 0), meshIndex: 0, skinIndex: 0)],
            [Triangle(Influences([0, 1], [.5f, .5f]), [target])],
            animations: [new SceneAnimation("same", [new SceneMorphTrack(3, 1, [0, 2], [0, 1])])],
            skins: [new SceneSkin("same", [0, 1], [Matrix4x4.Identity, Matrix4x4.Identity], 2)]);
        var evaluator = new ScenePoseEvaluator(source);
        var pose = evaluator.CreateWorkspace(0, cancellationToken: TestContext.Current.CancellationToken);
        evaluator.EvaluateClip(pose, 0, 1, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(.5f, pose.GetMorphWeights(3).Span[0]);
        Assert.Equal(Vector3.Zero, pose.GetWorldPositions(0).Span[1]);
        Assert.Equal("Eee", target.Name);
    }

    /// <summary>Morph deltas are transformed by the skin, rather than incorrectly added in world space afterward.</summary>
    [Fact]
    public void MorphPrecedesSkinAndIndependentInstancesReset()
    {
        var target = new SceneMorphTarget("Ee", [Vector3.UnitX, Vector3.UnitX, Vector3.UnitX]);
        var source = new ModelDocument("fixture", "same", [new SceneDefinition("same", [0, 1, 2])],
            [new SceneNode("same", Matrix4x4.CreateScale(2, 3, 1)),
             new SceneNode("same", Matrix4x4.Identity, meshIndex: 0, skinIndex: 0),
             new SceneNode("same", Matrix4x4.CreateTranslation(10, 0, 0), meshIndex: 0)],
            [Triangle(Influences([0], [1]), [target])],
            animations: [new SceneAnimation("same", [new SceneMorphTrack(1, 1, [0, 2], [0, 1])])],
            skins: [new SceneSkin("same", [0], [Matrix4x4.Identity], 0)]);
        var evaluator = new ScenePoseEvaluator(source);
        var pose = evaluator.CreateWorkspace(0, cancellationToken: TestContext.Current.CancellationToken);
        evaluator.EvaluateRest(pose, cancellationToken: TestContext.Current.CancellationToken);
        var rest = pose.GetWorldPositions(0).ToArray();
        evaluator.EvaluateClip(pose, 0, 1, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(new Vector3(3, 0, 0), pose.GetWorldPositions(0).Span[1]);
        Assert.Equal(new Vector3(11, 0, 0), pose.GetWorldPositions(1).Span[1]);
        Assert.Equal(0, pose.GetMorphWeights(2).Span[0]);
        evaluator.EvaluateRest(pose, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(rest, pose.GetWorldPositions(0).ToArray());
        Assert.Equal(0, pose.GetMorphWeights(1).Span[0]);
        Assert.Equal("Ee", target.Name);
    }

    /// <summary>Accepted small weight-sum tolerance does not authorize runtime renormalization.</summary>
    [Fact]
    public void SourceWeightToleranceIsNotRenormalized()
    {
        var source = new ModelDocument("fixture", "same", [new SceneDefinition("same", [0, 1])],
            [new SceneNode("same", Matrix4x4.Identity), new SceneNode("same", Matrix4x4.Identity, meshIndex: 0, skinIndex: 0)],
            [Triangle(Influences([0], [.99995f]))], skins: [new SceneSkin("same", [0], [Matrix4x4.Identity], 0)]);
        var evaluator = new ScenePoseEvaluator(source);
        var pose = evaluator.CreateWorkspace(0, cancellationToken: TestContext.Current.CancellationToken);
        evaluator.EvaluateRest(pose, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(.99995f, pose.GetWorldPositions(0).Span[1].X);
    }
}
