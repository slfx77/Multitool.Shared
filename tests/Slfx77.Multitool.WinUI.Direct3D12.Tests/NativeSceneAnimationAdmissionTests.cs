// SPDX-License-Identifier: 0BSD
using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.WinUI.Direct3D12.Scenes;
using Xunit;

namespace Slfx77.Multitool.WinUI.Direct3D12.Tests;

/// <summary>Keeps sampled property values separate from unimplemented native update paths.</summary>
public sealed class NativeSceneAnimationAdmissionTests
{
    /// <summary>A mixed clip must be rejected even though Core publishes the property correctly.</summary>
    [Fact]
    public void PropertySamplingDoesNotImplyNativeSupport()
    {
        var token = TestContext.Current.CancellationToken;
        var document = new ModelDocument("fixture", "properties", [new SceneDefinition("scene", [0])],
            [new SceneNode("node", new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One))], [],
            animations: [new SceneAnimation("clip", [],
                transformTracks: [new SceneTransformTrack(0, SceneTransformProperty.Translation, [0], [1, 0, 0])],
                propertyTracks: [new ScenePropertyTrack(new(ScenePropertyKind.NodeVisibility, 0),
                    new SceneCurve(1, [0], [0], SceneInterpolation.Step))])]);
        var evaluator = new ScenePoseEvaluator(document, token);
        var pose = evaluator.CreateWorkspace(0, token);
        evaluator.EvaluateClip(pose, 0, 0, token);
        Assert.False(pose.IsNodeVisible(0));
        var error = Assert.Throws<NotSupportedException>(() => NativeSceneAnimationAdmission.Validate(document, token));
        Assert.Contains("property animation", error.Message, StringComparison.Ordinal);
    }
}
