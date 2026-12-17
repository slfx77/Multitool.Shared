// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Media.Models;
using Xunit;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>Checks that normal preparation uses the actual published source palette rather than a second composition.</summary>
public sealed class SceneNormalStoredPaletteTests
{
    /// <summary>Native palette reduction retains a small basis term that generic multiplication loses.</summary>
    /// <param name="precision">The explicitly selected source arithmetic precision.</param>
    [Theory]
    [InlineData(SceneGranny2Precision.Pc24)]
    [InlineData(SceneGranny2Precision.Pc53)]
    public void NativePaletteControlsNormalsAndCancellationRetainsPublication(SceneGranny2Precision precision)
    {
        const float large = 16777216;
        var token = TestContext.Current.CancellationToken;
        var parent = new Matrix4x4(large, 0, 0, 0, 1, 1, 0, 0, -large, 0, 1, 0, 0, 0, 0, 1);
        var bind = new Matrix4x4(1, 1, 1, 0, 0, 1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1);
        var frame = new SceneGranny2Frame(SceneGrannySrt.Identity,
            SceneGranny2TransformComponents.ScaleShear, precision);
        var source = new ModelDocument("fixture", "stored-normal-palette", [new SceneDefinition("scene", [0, 2])],
            [
                new SceneNode("parent", parent, [1]), new SceneNode("joint", frame),
                new SceneNode("mesh", Matrix4x4.Identity, meshIndex: 0, skinIndex: 0)
            ],
            [
                new SceneMesh("mesh", [
                    new ScenePrimitive("triangle", SceneNormalTestScenes.Vertices(Vector3.UnitY),
                        [0, 1, 2], 0, skinInfluences: new SceneSkinInfluences(1, [0, 0, 0], [1f, 1f, 1f]))
                ])
            ],
            [new SceneMaterial("lit", Vector4.One, unlit: false)], skins: [new SceneSkin("skin", [1], [bind])]);
        var poseEvaluator = new ScenePoseEvaluator(source, token);
        var pose = poseEvaluator.CreateWorkspace(0, token);
        poseEvaluator.EvaluateRest(pose, token);
        var generic = bind * pose.WorldMatrices.Span[1];
        Assert.Equal(0, generic.M11);
        Assert.Equal(1, pose.GetSkinMatrices(0).Span[0].M11);

        var evaluator = new SceneNormalEvaluator(source, 0, token);
        var normals = evaluator.CreateWorkspace(pose, token);
        evaluator.Evaluate(pose, normals, token);
        Assert.Equal(SceneNormalStatus.Defined, normals.GetStatus(0));
        // Solve the exact stored palette times transformed covector = UnitY.
        // Its unnormalized solution is (-1/L, 1+1/L, -1); the generic map differs.
        var x = -1d / large;
        var y = 1 + 1d / large;
        var length = Math.Sqrt(x * x + y * y + 1);
        var expected = new Vector3((float)(x / length), (float)(y / length), (float)(-1 / length));
        var borrowed = normals.GetWorldNormals(0);
        Assert.All(borrowed.ToArray(), actual => Assert.Equal(expected, actual));
        var wrong = SceneNormalTestScenes.Evaluate(SceneNormalTestScenes.Rigid(generic, Vector3.UnitY), 0);
        Assert.NotEqual(expected, wrong.Normals.GetWorldNormals(0).Span[0]);

        var version = normals.Version;
        using var canceled = new CancellationTokenSource();
        canceled.Cancel();
        Assert.Throws<OperationCanceledException>(() => evaluator.Evaluate(pose, normals, canceled.Token));
        Assert.Equal(version, normals.Version);
        Assert.Equal(borrowed, normals.GetWorldNormals(0));
    }
}
