// SPDX-License-Identifier: 0BSD
using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Separates valid new curve contracts from the existing pose evaluator's supported channel set.</summary>
public sealed class SceneCurveTrackAdmissionTests
{
    /// <summary>Valid curve tracks cannot be silently ignored, including after a supported clip or beside an ordinary channel.</summary>
    /// <param name="collection">The independently unsupported collection.</param>
    /// <param name="mixed">Includes older channels in this clip and an earlier supported clip.</param>
    [Theory]
    [InlineData("euler", false)]
    [InlineData("euler", true)]
    [InlineData("property", false)]
    [InlineData("property", true)]
    [InlineData("morph", false)]
    [InlineData("morph", true)]
    public void PoseAdmissionRefusesValidCurveTracks(string collection, bool mixed)
    {
        var source = Source(collection, mixed);
        var token = TestContext.Current.CancellationToken;
        SceneValidation.ValidateStructure(source, token);

        var error = Assert.Throws<NotSupportedException>(() => new ScenePoseEvaluator(source, token));

        Assert.Contains("Euler rotation, property or per-target morph", error.Message, StringComparison.Ordinal);
        Assert.Equal(mixed ? 2 : 1, source.Animations.Count);
        Assert.Equal(mixed ? 1 : 0, source.Animations[^1].TransformTracks.Count);
        SceneValidation.ValidateStructure(source, token);
    }

    /// <summary>Creates a triangle with one relative target and distinct, nonconflicting animation drivers.</summary>
    /// <param name="collection">Euler rotation, node visibility, or one morph target.</param>
    /// <param name="mixed">Whether to retain old translation channels beside and before the new collection.</param>
    /// <returns>An immutable document valid independently of evaluator capability.</returns>
    private static ModelDocument Source(string collection, bool mixed)
    {
        var scalar = new SceneCurve(1, [0, 1], [0, 1]);
        var translation = new SceneTransformTrack(0, SceneTransformProperty.Translation, [0, 1], [0, 0, 0, 1, 0, 0]);
        var clip = new SceneAnimation("new channels", [], transformTracks: mixed ? [translation] : [],
            eulerRotationTracks: collection == "euler" ? [new(0, SceneEulerOrder.Xyz, scalar, scalar, scalar)] : [],
            propertyTracks: collection == "property"
                ? [new(new(ScenePropertyKind.NodeVisibility, 0), new SceneCurve(1, [0, 1], [1, 0], SceneInterpolation.Step))] : [],
            morphTargetTracks: collection == "morph" ? [new(0, 0, scalar)] : []);
        SceneAnimation[] clips = mixed
            ? [new("ordinary", [], transformTracks: [translation]), clip] : [clip];
        return ScenePoseTestScenes.Single(clips,
            ScenePoseTestScenes.Triangle(targets: [new SceneMorphTarget("shape", [Vector3.UnitZ, Vector3.Zero, Vector3.Zero])]));
    }
}
