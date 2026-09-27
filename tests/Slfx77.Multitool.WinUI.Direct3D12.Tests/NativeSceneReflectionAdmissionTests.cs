// SPDX-License-Identifier: 0BSD
using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.WinUI.Direct3D12.Scenes;
using Xunit;

namespace Slfx77.Multitool.WinUI.Direct3D12.Tests;

/// <summary>Checks native reflection-culling admission over the actual selected rigid and skinned draw domains.</summary>
public sealed class NativeSceneReflectionAdmissionTests
{
    /// <summary>Both source and prepared-pose entry points reject a selected skinned authored-front claim before pixel decoding.</summary>
    [Fact]
    public void ExplicitAuthoredFrontSkinningRequiresAnImplementedPerFacePolicy()
    {
        var token = TestContext.Current.CancellationToken;
        var document = Document(SceneReflectedFaceRule.AuthoredFront);
        var failure = Assert.Throws<NotSupportedException>(() => NativeSceneMaterialAdmission.Validate(document, 1, token));
        Assert.Contains("node 1", failure.Message, StringComparison.Ordinal);
        Assert.Contains("Per-triangle orientation", failure.Message, StringComparison.Ordinal);
        var pose = new ScenePoseEvaluator(document, token).CreateWorkspace(1, token);
        Assert.Throws<NotSupportedException>(() => NativeSceneMaterialAdmission.Validate(pose, token));
        Assert.False(pose.HasPose);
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
        Assert.Throws<OperationCanceledException>(() => NativeSceneMaterialAdmission.Validate(document, 1, canceled.Token));
        Assert.Equal(SceneReflectedFaceRule.AuthoredFront, document.ReflectedFaces!.Rule);
        NativeSceneMaterialAdmission.Validate(document, 0, TestContext.Current.CancellationToken);
    }

    /// <summary>Creates independent rigid and skinned scenes that share source geometry but retain distinct node/mesh identities.</summary>
    /// <param name="rule">The optional document-wide reflection-culling rule.</param>
    /// <returns>A source fixture whose second scene alone requires skin-deformation culling support.</returns>
    private static ModelDocument Document(SceneReflectedFaceRule? rule)
    {
        SceneVertex[] vertices =
        [
            new(Vector3.Zero, Vector3.UnitZ, Vector4.One, Vector2.Zero),
            new(Vector3.UnitX, Vector3.UnitZ, Vector4.One, Vector2.UnitX),
            new(Vector3.UnitY, Vector3.UnitZ, Vector4.One, Vector2.UnitY)
        ];
        var rigid = new ScenePrimitive("rigid", vertices, [0, 1, 2]);
        var skinned = new ScenePrimitive("skinned", vertices, [0, 1, 2],
            skinInfluences: new SceneSkinInfluences(1, [0, 0, 0], [1, 1, 1]));
        return new ModelDocument("fixture", "native culling", [new SceneDefinition("rigid", [0]), new SceneDefinition("skinned", [1, 2])],
            [new SceneNode("rigid", Matrix4x4.CreateScale(-1, 1, 1), meshIndex: 0),
             new SceneNode("skinned", Matrix4x4.Identity, meshIndex: 1, skinIndex: 0),
             new SceneNode("joint", Matrix4x4.Identity)],
            [new SceneMesh("rigid", [rigid]), new SceneMesh("skinned", [skinned])],
            skins: [new SceneSkin("skin", [2], [Matrix4x4.Identity])])
        {
            ReflectedFaces = rule is { } declared ? new SceneReflectedFaces(declared, SceneValueProvenance.Authored, "fixture rule") : null
        };
    }
}
