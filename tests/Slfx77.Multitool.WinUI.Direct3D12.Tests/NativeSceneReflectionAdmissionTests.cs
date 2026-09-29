// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.WinUI.Direct3D12.Scenes;
using Xunit;

namespace Slfx77.Multitool.WinUI.Direct3D12.Tests;

/// <summary>Checks native reflection-culling admission over the actual selected rigid and skinned draw domains.</summary>
public sealed class NativeSceneReflectionAdmissionTests
{
    /// <summary>Source and prepared-pose entry points still reject single-sided authored-front skins before pixel decoding.</summary>
    /// <param name="explicitMaterial">
    ///     Whether the primitive selects a single-sided material or uses the missing-material
    ///     default.
    /// </param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ExplicitAuthoredFrontSkinningRequiresAnImplementedPerFacePolicy(bool explicitMaterial)
    {
        var token = TestContext.Current.CancellationToken;
        var document = explicitMaterial
            ? Document(SceneReflectedFaceRule.AuthoredFront, [new SceneMaterial("single-sided", Vector4.One)], [0])
            : Document(SceneReflectedFaceRule.AuthoredFront);
        var failure =
            Assert.Throws<NotSupportedException>(() => NativeSceneMaterialAdmission.Validate(document, 1, token));
        Assert.Contains("node 1", failure.Message, StringComparison.Ordinal);
        Assert.Contains("Per-triangle orientation", failure.Message, StringComparison.Ordinal);
        var pose = new ScenePoseEvaluator(document, token).CreateWorkspace(1, token);
        Assert.Throws<NotSupportedException>(() => NativeSceneMaterialAdmission.Validate(pose, token));
        Assert.False(pose.HasPose);
    }

    /// <summary>
    ///     Both native admission paths accept two-sided authored-front skins without changing shading or normal
    ///     interpretation.
    /// </summary>
    /// <param name="unlit">Whether the source material has baked lighting.</param>
    /// <param name="lighting">The supported native surface-lighting profile.</param>
    /// <param name="normals">Whether authored vertex normals or final triangle normals drive shading.</param>
    [Theory]
    [InlineData(true, SceneLightingModel.Lambert, SceneNormalMode.Vertex)]
    [InlineData(true, SceneLightingModel.Lambert, SceneNormalMode.Flat)]
    [InlineData(false, SceneLightingModel.Lambert, SceneNormalMode.Vertex)]
    [InlineData(false, SceneLightingModel.Lambert, SceneNormalMode.Flat)]
    [InlineData(false, SceneLightingModel.MetallicRoughness, SceneNormalMode.Vertex)]
    [InlineData(false, SceneLightingModel.MetallicRoughness, SceneNormalMode.Flat)]
    public void TwoSidedAuthoredFrontSkinningRetainsItsSupportedShading(bool unlit,
        SceneLightingModel lighting, SceneNormalMode normals)
    {
        var token = TestContext.Current.CancellationToken;
        var material = new SceneMaterial("two-sided", Vector4.One, doubleSided: true, unlit: unlit)
        {
            LightingModel = lighting,
            MetallicFactor = lighting == SceneLightingModel.MetallicRoughness ? .7f : 0,
            RoughnessFactor = lighting == SceneLightingModel.MetallicRoughness ? .3f : 1
        };
        var document = Document(SceneReflectedFaceRule.AuthoredFront, [material], [0], normals);
        var primitive = document.Meshes[1].Primitives[0];
        var vertices = primitive.Vertices;

        NativeSceneMaterialAdmission.Validate(document, 1, token);
        var pose = new ScenePoseEvaluator(document, token).CreateWorkspace(1, token);
        NativeSceneMaterialAdmission.Validate(pose, token);

        Assert.False(pose.HasPose);
        Assert.Equal(1, Assert.Single(pose.Instances).NodeIndex);
        Assert.Same(material, pose.Document.Materials[0]);
        Assert.Same(vertices, primitive.Vertices);
        Assert.Equal(normals, primitive.NormalMode);
        Assert.All(vertices, vertex => Assert.Equal(Vector3.UnitZ, vertex.Normal));
        Assert.Equal(SceneReflectedFaceRule.AuthoredFront, document.ReflectedFaces!.Rule);
    }

    /// <summary>
    ///     A two-sided neighbor cannot hide a selected primitive whose authored-front skin still requires per-face
    ///     analysis.
    /// </summary>
    /// <param name="missingMaterial">
    ///     Whether the unsupported draw uses the implicit default instead of an explicit
    ///     single-sided material.
    /// </param>
    /// <param name="unsupportedFirst">Whether the rejected primitive appears before its supported neighbor.</param>
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void MixedSelectedSkinPrimitivesRetainTheSingleSidedBoundary(bool missingMaterial, bool unsupportedFirst)
    {
        var token = TestContext.Current.CancellationToken;
        SceneMaterial[] materials =
            [new("two-sided", Vector4.One, doubleSided: true), new("single-sided", Vector4.One)];
        int? unsupported = missingMaterial ? null : 1;
        int?[] selected = unsupportedFirst ? [unsupported, 0] : [0, unsupported];
        var document = Document(SceneReflectedFaceRule.AuthoredFront, materials, selected);

        var sourceFailure =
            Assert.Throws<NotSupportedException>(() => NativeSceneMaterialAdmission.Validate(document, 1, token));
        var pose = new ScenePoseEvaluator(document, token).CreateWorkspace(1, token);
        var poseFailure =
            Assert.Throws<NotSupportedException>(() => NativeSceneMaterialAdmission.Validate(pose, token));

        Assert.Equal(2, pose.Instances.Count);
        Assert.Equal(sourceFailure.Message, poseFailure.Message);
        Assert.Contains("node 1", sourceFailure.Message, StringComparison.Ordinal);
        Assert.Contains("Per-triangle orientation", sourceFailure.Message, StringComparison.Ordinal);
        Assert.False(pose.HasPose);
    }

    /// <summary>An unused single-sided material does not turn an actually two-sided selected skin into an unsupported draw.</summary>
    [Fact]
    public void UnreferencedSingleSidedMaterialDoesNotBlockTwoSidedSkinning()
    {
        var token = TestContext.Current.CancellationToken;
        var document = Document(SceneReflectedFaceRule.AuthoredFront,
            [new SceneMaterial("selected", Vector4.One, doubleSided: true), new SceneMaterial("unused", Vector4.One)],
            [0]);

        NativeSceneMaterialAdmission.Validate(document, 1, token);
        var pose = new ScenePoseEvaluator(document, token).CreateWorkspace(1, token);
        NativeSceneMaterialAdmission.Validate(pose, token);

        Assert.Equal(0, document.Meshes[Assert.Single(pose.Instances).MeshIndex].Primitives[0].MaterialIndex);
        Assert.False(document.Materials[1].DoubleSided);
    }

    /// <summary>Unsupported skinning outside the selected scene does not block a rigid authored-front draw.</summary>
    [Fact]
    public void AnUnselectedSkinnedSceneDoesNotBlockRigidReflectionCulling()
    {
        var token = TestContext.Current.CancellationToken;
        var document = Document(SceneReflectedFaceRule.AuthoredFront);
        NativeSceneMaterialAdmission.Validate(document, 0, token);
        var pose = new ScenePoseEvaluator(document, token).CreateWorkspace(0, token);
        NativeSceneMaterialAdmission.Validate(pose, token);
        Assert.Equal(0, Assert.Single(pose.Instances).NodeIndex);
    }

    /// <summary>Drawn-winding declarations and undeclared existing behavior retain supported rigid and skinned paths.</summary>
    /// <param name="rule">The source renderer declaration or existing default.</param>
    [Theory]
    [InlineData(null)]
    [InlineData(SceneReflectedFaceRule.DrawnWinding)]
    public void DrawnWindingAndLegacySkinningRemainAdmitted(SceneReflectedFaceRule? rule)
    {
        var token = TestContext.Current.CancellationToken;
        var document = Document(rule);
        foreach (var scene in new[] { 0, 1 })
        {
            NativeSceneMaterialAdmission.Validate(document, scene, token);
            var pose = new ScenePoseEvaluator(document, token).CreateWorkspace(scene, token);
            NativeSceneMaterialAdmission.Validate(pose, token);
        }
    }

    /// <summary>Cancellation keeps source declarations intact and does not become an unsupported-capability result.</summary>
    [Fact]
    public void CancellationPrecedesCapabilityInspection()
    {
        var document = Document(SceneReflectedFaceRule.AuthoredFront);
        using var canceled = new CancellationTokenSource();
        canceled.Cancel();
        Assert.Throws<OperationCanceledException>(() =>
            NativeSceneMaterialAdmission.Validate(document, 1, canceled.Token));
        Assert.Equal(SceneReflectedFaceRule.AuthoredFront, document.ReflectedFaces!.Rule);
        NativeSceneMaterialAdmission.Validate(document, 0, TestContext.Current.CancellationToken);
    }

    /// <summary>
    ///     Creates independent rigid and skinned scenes that share source geometry but retain distinct node/mesh
    ///     identities.
    /// </summary>
    /// <param name="rule">The optional document-wide reflection-culling rule.</param>
    /// <param name="materials">Optional surfaces; absent material references retain the native single-sided default.</param>
    /// <param name="skinnedMaterials">
    ///     One exact material index per selected skinned primitive, or null for one default
    ///     primitive.
    /// </param>
    /// <param name="normalMode">The existing vertex or flat shading interpretation, retained without mutation.</param>
    /// <returns>A source fixture whose second scene alone contains skin-deformed geometry.</returns>
    private static ModelDocument Document(SceneReflectedFaceRule? rule, SceneMaterial[]? materials = null,
        int?[]? skinnedMaterials = null, SceneNormalMode normalMode = SceneNormalMode.Vertex)
    {
        SceneVertex[] vertices =
        [
            new(Vector3.Zero, Vector3.UnitZ, Vector4.One, Vector2.Zero),
            new(Vector3.UnitX, Vector3.UnitZ, Vector4.One, Vector2.UnitX),
            new(Vector3.UnitY, Vector3.UnitZ, Vector4.One, Vector2.UnitY)
        ];
        var rigid = new ScenePrimitive("rigid", vertices, [0, 1, 2]);
        var skinned = (skinnedMaterials ?? [null]).Select((material, index) =>
            new ScenePrimitive($"skinned {index}", vertices, [0, 1, 2], material,
                skinInfluences: new SceneSkinInfluences(1, [0, 0, 0], [1, 1, 1]), normalMode: normalMode));
        return new ModelDocument("fixture", "native culling",
            [new SceneDefinition("rigid", [0]), new SceneDefinition("skinned", [1, 2])],
            [
                new SceneNode("rigid", Matrix4x4.CreateScale(-1, 1, 1), meshIndex: 0),
                new SceneNode("skinned", Matrix4x4.Identity, meshIndex: 1, skinIndex: 0),
                new SceneNode("joint", Matrix4x4.Identity)
            ],
            [new SceneMesh("rigid", [rigid]), new SceneMesh("skinned", skinned)], materials,
            skins: [new SceneSkin("skin", [2], [Matrix4x4.Identity])])
        {
            ReflectedFaces = rule is { } declared
                ? new SceneReflectedFaces(declared, SceneValueProvenance.Authored, "fixture rule")
                : null
        };
    }
}
