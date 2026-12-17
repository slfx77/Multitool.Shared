using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks authored mesh/instance morph defaults across rest, layered animation and source ownership.</summary>
public sealed class SceneMorphDefaultsTests
{
    /// <summary>Instance defaults override the mesh, survive animation retirement and contribute to underweight mixing.</summary>
    [Fact]
    public void RestAndUnderweightMixingUseCopiedNodeAndMeshDefaults()
    {
        float[] meshWeights = [.2f];
        float[] nodeWeights = [.6f];
        var source = Scene(meshWeights, nodeWeights);
        meshWeights[0] = 50;
        nodeWeights[0] = 60;
        var token = TestContext.Current.CancellationToken;
        var evaluator = new ScenePoseEvaluator(source, token);
        var pose = evaluator.CreateWorkspace(0, token);
        evaluator.EvaluateRest(pose, token);
        Assert.Equal(.6f, pose.GetMorphWeights(0).Span[0]);
        Assert.Equal(.2f, pose.GetMorphWeights(1).Span[0]);
        evaluator.EvaluateLayers(pose, [new SceneAnimationLayer(0, 0, .25f)], 0, token);
        Assert.InRange(pose.GetMorphWeights(0).Span[0], .69999f, .70001f);
        Assert.Equal(.2f, pose.GetMorphWeights(1).Span[0]);
        evaluator.EvaluateClip(pose, 0, 0, token);
        Assert.Equal(1, pose.GetMorphWeights(0).Span[0]);
        evaluator.EvaluateRest(pose, token);
        Assert.Equal(.6f, pose.GetMorphWeights(0).Span[0]);
        evaluator.EvaluateLayers(pose, [], 3, token);
        Assert.Equal(.6f, pose.GetMorphWeights(0).Span[0]);
        Assert.Equal(.2f, pose.GetWorldPositions(1).Span[0].X);
    }

    /// <summary>Default vectors must match their whole target domain and contain only finite values.</summary>
    [Fact]
    public void InvalidDefaultDomainsAreRejectedWithoutClampingExtrapolation()
    {
        var token = TestContext.Current.CancellationToken;
        Assert.Throws<InvalidDataException>(() => SceneValidation.Validate(Scene([.2f, .3f], [.6f]), token));
        Assert.Throws<InvalidDataException>(() => SceneValidation.Validate(Scene([.2f], [float.NaN]), token));
        var valid = Scene([-2], [3]);
        SceneValidation.Validate(valid, token);
        var evaluator = new ScenePoseEvaluator(valid, token);
        var pose = evaluator.CreateWorkspace(0, token);
        evaluator.EvaluateRest(pose, token);
        Assert.Equal(3, pose.GetMorphWeights(0).Span[0]);
    }

    /// <summary>Creates two indexed placements of one morph triangle with independent authored rest sources.</summary>
    private static ModelDocument Scene(float[] meshWeights, float[] nodeWeights)
    {
        return new ModelDocument("fixture", "defaults",
            [new SceneDefinition("scene", [0, 1])],
            [
                new SceneNode("override", Matrix4x4.Identity, meshIndex: 0, morphWeights: nodeWeights),
                new SceneNode("inherited", Matrix4x4.Identity, meshIndex: 0)
            ],
            [
                new SceneMesh("mesh", [
                    new ScenePrimitive("triangle",
                        [
                            new SceneVertex(Vector3.Zero, Vector3.UnitZ, Vector4.One, Vector2.Zero),
                            new SceneVertex(Vector3.UnitX, Vector3.UnitZ, Vector4.One, Vector2.Zero),
                            new SceneVertex(Vector3.UnitY, Vector3.UnitZ, Vector4.One, Vector2.Zero)
                        ], [0, 1, 2],
                        morphTargets: [new SceneMorphTarget("target", [Vector3.UnitX, Vector3.UnitX, Vector3.UnitX])])
                ], morphWeights: meshWeights)
            ],
            animations: [new SceneAnimation("clip", [new SceneMorphTrack(0, 1, [0], [1])])]);
    }
}
