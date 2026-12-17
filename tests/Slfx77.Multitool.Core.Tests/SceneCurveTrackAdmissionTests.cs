// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks numeric property sampling independently from renderer and writer adoption.</summary>
public sealed class SceneCurveTrackAdmissionTests
{
    /// <summary>Property tracks publish values, including after a supported clip or beside an ordinary channel.</summary>
    /// <param name="mixed">Includes older channels in this clip and an earlier supported clip.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void PosePublishesValidPropertyTracks(bool mixed)
    {
        var source = Source(mixed);
        var token = TestContext.Current.CancellationToken;
        SceneValidation.ValidateStructure(source, token);

        var evaluator = new ScenePoseEvaluator(source, token);
        var pose = evaluator.CreateWorkspace(0, token);
        evaluator.EvaluateClip(pose, mixed ? 1 : 0, 1, token);
        Assert.False(pose.IsNodeVisible(0));
        Assert.Equal(mixed ? 2 : 1, source.Animations.Count);
        Assert.Equal(mixed ? 1 : 0, source.Animations[^1].TransformTracks.Count);
        SceneValidation.ValidateStructure(source, token);
    }

    /// <summary>Creates a triangle with one relative target and distinct, nonconflicting animation drivers.</summary>
    /// <param name="mixed">Whether to retain old translation channels beside and before the new collection.</param>
    /// <returns>An immutable document valid independently of evaluator capability.</returns>
    private static ModelDocument Source(bool mixed)
    {
        var translation = new SceneTransformTrack(0, SceneTransformProperty.Translation, [0, 1], [0, 0, 0, 1, 0, 0]);
        var clip = new SceneAnimation("new channels", [], transformTracks: mixed ? [translation] : [],
            propertyTracks:
            [
                new ScenePropertyTrack(new ScenePropertyTarget(ScenePropertyKind.NodeVisibility, 0),
                    new SceneCurve(1, [0, 1], [1, 0], SceneInterpolation.Step))
            ]);
        SceneAnimation[] clips = mixed
            ? [new SceneAnimation("ordinary", [], transformTracks: [translation]), clip]
            : [clip];
        return ScenePoseTestScenes.Single(clips,
            ScenePoseTestScenes.Triangle(targets:
                [new SceneMorphTarget("shape", [Vector3.UnitZ, Vector3.Zero, Vector3.Zero])]));
    }
}
