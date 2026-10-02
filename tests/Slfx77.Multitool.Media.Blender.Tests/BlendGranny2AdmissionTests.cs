// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Blender.Package;
using Xunit;

namespace Slfx77.Multitool.Media.Blender.Tests;

/// <summary>Separates pending native plans from unprepared raw package refusals without using the GLB writer.</summary>
public sealed class BlendGranny2AdmissionTests
{
    /// <summary>Supported raw sources plan as pending, while direct unprepared packages and unsupported rigid bindings refuse.</summary>
    /// <param name="kind">Typed rest, a present empty track, raw channels or skin, or an ordinary rigid palette binding.</param>
    [Theory]
    [InlineData("rest")]
    [InlineData("empty")]
    [InlineData("channels")]
    [InlineData("skin")]
    [InlineData("rigid")]
    public async Task NativePlansRequireEvidenceAndUnpreparedPackagesRefuse(string kind)
    {
        using var tree = new BlendTestTree();
        var token = TestContext.Current.CancellationToken;
        var source = Document(kind);
        SceneValidation.ValidateStructure(source, token);
        var writer = new ModelBlendWriter(tree.Settings);
        var options = BlendTestDocuments.Options();
        if (kind == "rigid")
        {
            var planError = Assert.Throws<NotSupportedException>(() => writer.Plan(source,
                BlendTestDocuments.UnlocatedEnvironment(), options, token));
            Assert.Contains("rigid", planError.Message, StringComparison.OrdinalIgnoreCase);
        }
        else
        {
            var plan = Assert.IsType<BlendWritePlan>(writer.Plan(source,
                BlendTestDocuments.UnlocatedEnvironment(), options, token));
            Assert.NotNull(plan.NativeLayout);
            Assert.True(plan.Fidelity.PendingCount > 0);
            Assert.Null(plan.Recipe.NativeGeometryResult);
            Assert.Throws<InvalidOperationException>(() => writer.ResolveFidelity(plan, token));
            Assert.True(plan.Fidelity.PendingCount > 0);
            Assert.Same(source, plan.Document);
        }
        var request = new BlenderPackageRequest(source, options, new ModelFidelityReport([], token), []);
        var manifestError = Assert.Throws<NotSupportedException>(() => BlenderPackageWriter.BuildManifest(request, token));
        var path = Path.Combine(tree.OutputDirectory, "unsupported-granny2.zip");
        var writeError = await Assert.ThrowsAsync<NotSupportedException>(() =>
            BlenderPackageWriter.WriteAsync(request, path, cancellationToken: token));
        var identity = kind switch { "rest" => "Node 0", "skin" => "Mesh 0 primitive 0", "rigid" => "Node 1", _ => "Animation 1" };
        Assert.Contains(identity, manifestError.Message, StringComparison.Ordinal);
        Assert.Equal(manifestError.Message, writeError.Message);
        Assert.False(File.Exists(path));
        Assert.Empty(Directory.EnumerateFileSystemEntries(tree.OutputDirectory));
        if (kind is not ("rest" or "skin" or "rigid"))
        {
            Assert.Equal(2, source.Animations.Count);
            Assert.Single(source.Animations[1].TransformTracks);
            Assert.NotNull(Assert.Single(source.Animations[1].MatrixTracks).Granny2Srt);
        }
    }

    /// <summary>Creates a typed source and a separate ordinary node without using any GLB conversion or test fixture.</summary>
    private static ModelDocument Document(string kind)
    {
        if (kind is "skin" or "rigid")
        {
            var primitive = new ScenePrimitive("triangle",
                [new SceneVertex(Vector3.Zero, Vector3.UnitZ, Vector4.One, Vector2.Zero),
                    new SceneVertex(Vector3.UnitX, Vector3.UnitZ, Vector4.One, Vector2.Zero),
                    new SceneVertex(Vector3.UnitY, Vector3.UnitZ, Vector4.One, Vector2.Zero)], [0, 1, 2],
                skinInfluences: kind == "skin" ? SceneSkinInfluences.FromGranny2FourWeightSse(
                    new int[12], [255, 0, 0, 0, 255, 0, 0, 0, 255, 0, 0, 0]) : null);
            if (kind == "rigid")
                return new ModelDocument("fixture", "rigid binding", [new SceneDefinition("scene", [0])],
                    [new SceneNode("joint", Matrix4x4.Identity, [1]),
                        new SceneNode("rigid", Matrix4x4.Identity, meshIndex: 0)
                            { RigidSkinBinding = new SceneRigidSkinBinding(0, 0) }],
                    [new SceneMesh("mesh", [primitive])], skins: [new SceneSkin("skin", [0], [Matrix4x4.Identity], 0)]);
            return new ModelDocument("granny2", "source skin", [new SceneDefinition("scene", [0])],
                [new SceneNode("mesh and joint", Matrix4x4.Identity, meshIndex: 0, skinIndex: 0)],
                [new SceneMesh("mesh", [primitive])], skins: [new SceneSkin("skin", [0], [Matrix4x4.Identity])]);
        }
        var bind = new SceneGrannySrt(new Vector3(2, 3, 5), new Quaternion(.1f, -.2f, .3f, .75f), Matrix4x4.Identity);
        var rest = new SceneGranny2Frame(bind, SceneGranny2TransformComponents.Translation |
            SceneGranny2TransformComponents.Rotation | SceneGranny2TransformComponents.ScaleShear, SceneGranny2Precision.Pc53);
        var ordinary = new SceneTransformTrack(1, SceneTransformProperty.Translation, [0, 1], [0, 0, 0, 1, 0, 0]);
        var clips = new List<SceneAnimation>();
        if (kind != "rest")
        {
            var raw = new SceneGranny2SrtCurve(bind,
                kind == "channels" ? new SceneGrannyCurve(1, 3, [0, 1], [2, 3, 5, 4, 6, 8]) : null,
                kind == "channels" ? new SceneGrannyCurve(0, 4, [0], [0, 0, .5f, .75f]) : null,
                null, SceneGranny2Precision.Pc53, SceneGranny2Precision.Pc24, TestContext.Current.CancellationToken);
            clips.Add(new SceneAnimation("ordinary", [], transformTracks: [ordinary], durationSeconds: 1));
            clips.Add(new SceneAnimation("mixed", [], transformTracks: [ordinary],
                matrixTracks: [new SceneMatrixTrack(0, raw)], durationSeconds: 1));
        }
        return new ModelDocument("granny2", "source admission", [new SceneDefinition("scene", [0, 1])],
            [new SceneNode("raw", rest), new SceneNode("ordinary", new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One))],
            [], animations: clips);
    }
}
