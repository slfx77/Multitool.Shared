// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.WinUI.Direct3D12.Scenes;
using Xunit;

namespace Slfx77.Multitool.WinUI.Direct3D12.Tests;

/// <summary>Distinguishes consumed native properties from unsupported shader semantics.</summary>
public sealed class NativeSceneAnimationAdmissionTests
{
    /// <summary>A mixed clip's visibility is admitted after the native presentation path consumes it.</summary>
    [Fact]
    public void VisibilitySamplingIsAdmittedForNativePresentation()
    {
        var token = TestContext.Current.CancellationToken;
        var document = new ModelDocument("fixture", "properties", [new SceneDefinition("scene", [0])],
            [new SceneNode("node", new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One))], [],
            animations:
            [
                new SceneAnimation("clip", [],
                    transformTracks: [new SceneTransformTrack(0, SceneTransformProperty.Translation, [0], [1, 0, 0])],
                    propertyTracks:
                    [
                        new ScenePropertyTrack(new ScenePropertyTarget(ScenePropertyKind.NodeVisibility, 0),
                            new SceneCurve(1, [0], [0], SceneInterpolation.Step))
                    ])
            ]);
        var evaluator = new ScenePoseEvaluator(document, token);
        var pose = evaluator.CreateWorkspace(0, token);
        evaluator.EvaluateClip(pose, 0, 0, token);
        Assert.False(pose.IsNodeVisible(0));
        NativeSceneAnimationAdmission.Validate(document, token);
    }

    /// <summary>Unsupported lighting properties cannot disappear inside otherwise supported clips.</summary>
    /// <param name="kind">The material property requiring an absent shader path.</param>
    /// <param name="unlit">Whether the fixture uses the unlit profile.</param>
    [Theory]
    [InlineData(ScenePropertyKind.MaterialAmbientColor, false)]
    [InlineData(ScenePropertyKind.MaterialSpecularColor, false)]
    [InlineData(ScenePropertyKind.MaterialSpecularColor, true)]
    [InlineData(ScenePropertyKind.MaterialEmissiveColor, true)]
    [InlineData(ScenePropertyKind.MaterialEmissiveStrength, true)]
    public void UnsupportedLightingStillRefuses(ScenePropertyKind kind, bool unlit)
    {
        var curve = kind == ScenePropertyKind.MaterialEmissiveStrength
            ? new SceneCurve(1, [0], [1])
            : new SceneCurve(3, [0], [1, 1, 1]);
        var document = new ModelDocument("fixture", "properties", [new SceneDefinition("scene", [0])],
            [new SceneNode("node", Matrix4x4.Identity)], [],
            [new SceneMaterial("material", Vector4.One, unlit: unlit)],
            animations:
            [
                new SceneAnimation("clip", [], propertyTracks:
                [
                    new ScenePropertyTrack(new ScenePropertyTarget(kind, 0), curve),
                    new ScenePropertyTrack(new ScenePropertyTarget(ScenePropertyKind.MaterialAlpha, 0),
                        new SceneCurve(1, [0], [.5f]))
                ])
            ]);
        Assert.Throws<NotSupportedException>(() =>
            NativeSceneAnimationAdmission.Validate(document, TestContext.Current.CancellationToken));
    }
}
