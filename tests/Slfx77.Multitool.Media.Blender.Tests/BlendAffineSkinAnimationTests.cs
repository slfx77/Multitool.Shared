// SPDX-License-Identifier: 0BSD

using System.Numerics;
using System.Text.Json;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Blender.Package;
using Xunit;

namespace Slfx77.Multitool.Media.Blender.Tests;

/// <summary>Checks complete affine skin admission and retained source data before native saved-file deformation tests.</summary>
public sealed class BlendAffineSkinAnimationTests
{
    /// <summary>
    ///     Animated affine helpers receive an implemented bind claim without using a static projection or degraded
    ///     rest-only path.
    /// </summary>
    /// <param name="singularBind">Adds a singular inverse bind beside the existing sheared and reflected binds.</param>
    /// <param name="zeroRest">Retains a zero scale component on one rest joint.</param>
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public async Task AffineSkinReceivesAnimatedAdmission(bool singularBind, bool zeroRest)
    {
        using var tree = new BlendTestTree();
        var source = Document(singularBind, zeroRest);
        var plan = await BlendTestWriter.PlanAsync(tree, source);
        var bind = Assert.Single(plan.Fidelity.Rows,
            row => row.Target.Kind == SceneElementKind.Skin && row.FeatureId == "bind");
        Assert.True(bind.Outcome is ModelFidelityOutcome.Exact or ModelFidelityOutcome.Converted, bind.ToString());
        Assert.DoesNotContain(plan.Fidelity.Rows,
            row => row.Target.Kind == SceneElementKind.Animation && row.Outcome == ModelFidelityOutcome.Dropped);
        using var package = await BlendTestPackage.WriteAsync(tree, source);
        Assert.Equal(BlenderPackageManifest.AnimationSourceMetadataPackageVersion,
            package.Root.GetProperty("packageVersion").GetInt32());
        Assert.Equal(BlenderPackageManifest.AnimationPackageVersion,
            package.Root.GetProperty("evaluationVersion").GetInt32());
        var skin = package.Root.GetProperty("skins")[0];
        Assert.True(!skin.TryGetProperty("bindProjection", out var projection) ||
                    projection.ValueKind == JsonValueKind.Null);
        Assert.Equal([1, 2, 3, 4, 5, 6], skin.GetProperty("joints").EnumerateArray().Select(value => value.GetInt32()));
        var inverseBinds = skin.GetProperty("inverseBinds");
        Assert.Equal(6, inverseBinds.GetArrayLength());
        for (var index = 0; index < 6; index++)
        {
            Assert.Equal(Components(source.Skins[0].InverseBindMatrices[index]),
                inverseBinds[index].EnumerateArray().Select(value => value.GetSingle()));
        }

        var clip = Assert.Single(package.Root.GetProperty("animations").EnumerateArray());
        Assert.Equal(5, clip.GetProperty("channels").GetArrayLength());
        var scale = Assert.Single(clip.GetProperty("channels").EnumerateArray(), channel =>
            channel.GetProperty("node").GetInt32() == 1 && channel.GetProperty("property").GetString() == "Scale");
        Assert.Equal(source.Animations[0].TransformTracks[1].Values,
            package.Floats(scale.GetProperty("values").GetProperty("path").GetString()!));
        Assert.Equal(6, source.Meshes[0].Primitives[0].SkinInfluences!.InfluencesPerVertex);
    }

    /// <summary>The double affine oracle agrees with Core for every nonzero and zero scale sample in the source fixture.</summary>
    /// <param name="singularBind">Whether one inverse bind deliberately loses rank.</param>
    /// <param name="zeroRest">Whether one undeformed rest joint also loses rank.</param>
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public void IndependentOracleAgreesWithCore(bool singularBind, bool zeroRest)
    {
        var source = Document(singularBind, zeroRest);
        var evaluator = new ScenePoseEvaluator(source, TestContext.Current.CancellationToken);
        var pose = evaluator.CreateWorkspace(0, TestContext.Current.CancellationToken);
        foreach (var time in new[] { 0f, .25f, .5f, .75f, 1f, 1.5f, 2f })
        {
            evaluator.EvaluateClip(pose, 0, time, TestContext.Current.CancellationToken);
            foreach (var node in new[] { 7, 8 })
            {
                var expected = BlendAffineSkinIntegrationTests.ExpectedVertices(source, node, time);
                var instance = Assert.Single(pose.Instances.Select((value, index) => (value, index)),
                    pair => pair.value.NodeIndex == node);
                var actual = pose.GetWorldPositions(instance.index).Span;
                for (var vertex = 0; vertex < actual.Length; vertex++)
                {
                    Assert.InRange(
                        Vector3.Distance(actual[vertex],
                            new Vector3((float)expected[vertex][0], (float)expected[vertex][1],
                                (float)expected[vertex][2])), 0, .00002f);
                }
            }
        }
    }

    /// <summary>
    ///     Creates six full positive influences, multiple hierarchy levels, affine inverse binds and independent
    ///     duplicate morph placements.
    /// </summary>
    /// <param name="singularBind">Includes a singular inverse bind without trying to invert or repair it.</param>
    /// <param name="zeroRest">Includes a zero rest scale on the final joint.</param>
    /// <returns>The unchanged typed fixture used by portable and actual Blender tests.</returns>
    internal static ModelDocument Document(bool singularBind, bool zeroRest)
    {
        SceneNode[] nodes =
        [
            new("same", new SceneTrs(new Vector3(.25f, -.5f, .125f), Quaternion.Identity, new Vector3(1.25f, .75f, 1)),
                [1, 4]),
            new("same",
                new SceneTrs(new Vector3(.5f, 0, 0), Quaternion.CreateFromAxisAngle(Vector3.UnitY, .5f),
                    new Vector3(-1, 1, 1)), [2]),
            new("same",
                new SceneTrs(new Vector3(0, .75f, 0), Quaternion.CreateFromAxisAngle(Vector3.UnitX, -.35f),
                    new Vector3(1, .75f, 1.25f)), [3]),
            new("same",
                new SceneTrs(new Vector3(0, 0, .5f), Quaternion.CreateFromAxisAngle(Vector3.UnitY, .7f), Vector3.One)),
            new("same",
                new SceneTrs(new Vector3(-.5f, .25f, 0), Quaternion.CreateFromAxisAngle(Vector3.UnitZ, -.2f),
                    new Vector3(.75f, 1.25f, 1)), [5]),
            new("same", new SceneTrs(new Vector3(0, -.5f, .25f), Quaternion.Identity, new Vector3(1, -1, 1)), [6]),
            new("same",
                new SceneTrs(new Vector3(.25f, 0, -.5f), Quaternion.CreateFromAxisAngle(Vector3.UnitX, .4f),
                    new Vector3(zeroRest ? 0 : 1, 1, .75f))),
            new("same", new SceneTrs(new Vector3(8, 9, 10), Quaternion.Identity, new Vector3(2, 3, 4)), meshIndex: 0,
                skinIndex: 0, morphWeights: [.2f]),
            new("same", new SceneTrs(new Vector3(-10, -9, -8), Quaternion.Identity, new Vector3(4, 3, 2)), meshIndex: 0,
                skinIndex: 0, morphWeights: [.6f])
        ];
        var shear = new Matrix4x4(1.25f, .375f, 0, 0, 0, .75f, -.25f, 0, .125f, 0, 1, 0, -.25f, .125f, .5f, 1);
        var reflection = new Matrix4x4(-1, 0, .25f, 0, 0, 1.25f, 0, 0, 0, -.125f, .75f, 0, .5f, -.25f, 0, 1);
        var rank = new Matrix4x4(singularBind ? 0 : .5f, .25f, 0, 0, 0, 1, 0, 0, 0, 0, .75f, 0, .125f, 0, -.25f, 1);
        var skin = new SceneSkin("affine", [1, 2, 3, 4, 5, 6],
        [
            shear, reflection, rank, Matrix4x4.CreateScale(.75f, 1.25f, -.5f),
            Matrix4x4.CreateTranslation(-.25f, .5f, 0), shear
        ], 0);
        var primitive = new ScenePrimitive("triangle", BlendTestDocuments.Triangle(), [0, 1, 2],
            skinInfluences: new SceneSkinInfluences(6, [0, 1, 2, 3, 4, 5, 0, 1, 2, 3, 4, 5, 0, 1, 2, 3, 4, 5],
            [
                .25f, .25f, .125f, .125f, .125f, .125f, .125f, .125f, .25f, .25f, .125f, .125f, .125f, .125f, .125f,
                .125f, .25f, .25f
            ]),
            morphTargets:
            [
                new SceneMorphTarget("shape",
                    [new Vector3(.2f, 0, 0), new Vector3(.5f, .125f, .2f), new Vector3(0, -.3f, .2f)])
            ]);
        var rotation = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, 2);
        var clip = new SceneAnimation("affine motion",
            [
                new SceneMorphTrack(7, 1, [0, .5f, 2], [.2f, .8f, .4f]),
                new SceneMorphTrack(8, 1, [0, .75f, 2], [.6f, .15f, .9f])
            ],
            transformTracks:
            [
                new SceneTransformTrack(0, SceneTransformProperty.Rotation, [0, 2],
                    [0, 0, 0, 1, rotation.X, rotation.Y, rotation.Z, rotation.W]),
                new SceneTransformTrack(1, SceneTransformProperty.Scale, [0, 1, 2],
                    [1, 2, 1, 0, .5f, -1, -1, -1, .75f]),
                new SceneTransformTrack(3, SceneTransformProperty.Scale, [0, 2], [1, 1, 1, .25f, -1, 2])
            ], durationSeconds: 2);
        return new ModelDocument("fixture", "affine skin motion", [new SceneDefinition("scene", [0, 7, 8])], nodes,
            [new SceneMesh("shared", [primitive], morphWeights: [.3f])], animations: [clip], skins: [skin],
            units: new SceneUnits(1, SceneValueProvenance.Authored), sourceBasis: BlendTestScenes.YUp);
    }

    /// <summary>Copies a source matrix in manifest row-major order without applying any bind decomposition.</summary>
    private static float[] Components(Matrix4x4 m)
    {
        return
        [
            m.M11, m.M12, m.M13, m.M14, m.M21, m.M22, m.M23, m.M24, m.M31, m.M32, m.M33, m.M34, m.M41, m.M42, m.M43,
            m.M44
        ];
    }
}
