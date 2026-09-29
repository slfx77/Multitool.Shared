// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Xunit;
using static Slfx77.Multitool.Core.Tests.ScenePoseTestScenes;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks malformed channel-state declarations before a sampler or writer can reinterpret their payloads.</summary>
public sealed class SceneTransformChannelValidationTests
{
    private static readonly float[] SingleTime = [0];
    private static readonly float[] ZeroVector = [0, 0, 0];
    private static readonly float[] IdentityQuaternion = [0, 0, 0, 1];
    private static readonly float[] UnitWeight = [1];
    private static readonly SceneBSplineCurve VectorCurve = new(0, 3, 0, 1, ZeroVector);
    private static readonly SceneBSplineCurve RotationCurve = new(0, 4, 0, 1, IdentityQuaternion);

    /// <summary>
    ///     Undriven components cannot smuggle ordinary keys, static values or source curves into a supposedly absent
    ///     channel.
    /// </summary>
    [Fact]
    public void NotDrivenRejectsEveryPayloadForm()
    {
        Reject(new SceneTransformTrack(0, SceneTransformProperty.Translation, SingleTime, [],
            state: SceneAnimationChannelState.NotDriven));
        Reject(new SceneTransformTrack(0, SceneTransformProperty.Translation, [], ZeroVector,
            state: SceneAnimationChannelState.NotDriven));
        Reject(new SceneTransformTrack(0, SceneTransformProperty.Translation, [], [],
            state: SceneAnimationChannelState.NotDriven,
            staticValue: ZeroVector));
        Reject(new SceneTransformTrack(0, SceneTransformProperty.Translation, [], [], SceneInterpolation.BSpline,
            state: SceneAnimationChannelState.NotDriven, spline: VectorCurve));
    }

    /// <summary>Constants require complete finite vectors and cannot also carry a key or curve source.</summary>
    [Fact]
    public void ConstantRejectsMissingMalformedOrCompetingPayloads()
    {
        Reject(new SceneTransformTrack(0, SceneTransformProperty.Translation, [], [],
            state: SceneAnimationChannelState.Constant));
        Reject(new SceneTransformTrack(0, SceneTransformProperty.Translation, [], [],
            state: SceneAnimationChannelState.Constant, staticValue: []));
        Reject(new SceneTransformTrack(0, SceneTransformProperty.Translation, [], [],
            state: SceneAnimationChannelState.Constant, staticValue: [1, 2]));
        Reject(new SceneTransformTrack(0, SceneTransformProperty.Scale, [], [],
            state: SceneAnimationChannelState.Constant, staticValue: [1, 2, 3, 4]));
        Reject(new SceneTransformTrack(0, SceneTransformProperty.Scale, [], [],
            state: SceneAnimationChannelState.Constant, staticValue: [1, float.NaN, 1]));
        Reject(new SceneTransformTrack(0, SceneTransformProperty.Translation, [], [],
            state: SceneAnimationChannelState.Constant,
            staticValue: [float.PositiveInfinity, 0, 0]));
        Reject(new SceneTransformTrack(0, SceneTransformProperty.Translation, SingleTime, [],
            state: SceneAnimationChannelState.Constant,
            staticValue: ZeroVector));
        Reject(new SceneTransformTrack(0, SceneTransformProperty.Translation, [], ZeroVector,
            state: SceneAnimationChannelState.Constant,
            staticValue: ZeroVector));
        Reject(new SceneTransformTrack(0, SceneTransformProperty.Translation, [], [], SceneInterpolation.BSpline,
            state: SceneAnimationChannelState.Constant, staticValue: ZeroVector, spline: VectorCurve));
    }

    /// <summary>Static rotations require four finite nonzero components but retain a valid nonunit source quaternion.</summary>
    [Fact]
    public void StaticRotationAdmitsNonunitValuesButRejectsZeroAndNonfiniteValues()
    {
        Reject(new SceneTransformTrack(0, SceneTransformProperty.Rotation, [], [],
            state: SceneAnimationChannelState.Constant, staticValue: ZeroVector));
        Reject(new SceneTransformTrack(0, SceneTransformProperty.Rotation, [], [],
            state: SceneAnimationChannelState.Constant, staticValue: [0, 0, 0, 0]));
        Reject(new SceneTransformTrack(0, SceneTransformProperty.Rotation, [], [],
            state: SceneAnimationChannelState.Constant,
            staticValue: [0, 0, 0, float.NegativeInfinity]));
        Validate(new SceneTransformTrack(0, SceneTransformProperty.Rotation, [], [],
            state: SceneAnimationChannelState.Constant,
            staticValue: [0, 0, 0, 2]));
        Validate(new SceneTransformTrack(0, SceneTransformProperty.Rotation, SingleTime, IdentityQuaternion,
            staticValue: [0, 0, 0, float.Epsilon]));
    }

    /// <summary>
    ///     A keyed fallback remains independent metadata; it cannot repair absent keys or escape its own width and finite
    ///     checks.
    /// </summary>
    [Fact]
    public void KeyedFallbackCannotReplaceMissingKeysOrBypassValidation()
    {
        Reject(new SceneTransformTrack(0, SceneTransformProperty.Translation, [], [], staticValue: ZeroVector));
        Reject(new SceneTransformTrack(0, SceneTransformProperty.Translation, SingleTime, ZeroVector,
            staticValue: [1, 2]));
        Reject(new SceneTransformTrack(0, SceneTransformProperty.Scale, SingleTime, ZeroVector,
            staticValue: [0, float.NaN, 0]));
        Reject(new SceneTransformTrack(0, SceneTransformProperty.Rotation, SingleTime, IdentityQuaternion,
            staticValue: [0, 0, 0, 0]));
        Validate(new SceneTransformTrack(0, SceneTransformProperty.Translation, SingleTime, ZeroVector,
            staticValue: [4, 5, 6]));
    }

    /// <summary>Only exact-width B-spline channels carry source controls, with no competing expanded ordinary key arrays.</summary>
    [Fact]
    public void SplineRequiresMatchingInterpolationComponentsAndExclusivePayload()
    {
        Reject(new SceneTransformTrack(0, SceneTransformProperty.Translation, [], [], SceneInterpolation.BSpline));
        Reject(new SceneTransformTrack(0, SceneTransformProperty.Translation, SingleTime, ZeroVector,
            spline: VectorCurve));
        Reject(new SceneTransformTrack(0, SceneTransformProperty.Translation, [], [], SceneInterpolation.BSpline,
            spline: RotationCurve));
        Reject(new SceneTransformTrack(0, SceneTransformProperty.Rotation, [], [], SceneInterpolation.BSpline,
            spline: VectorCurve));
        Reject(new SceneTransformTrack(0, SceneTransformProperty.Translation, SingleTime, [],
            SceneInterpolation.BSpline, spline: VectorCurve));
        Reject(new SceneTransformTrack(0, SceneTransformProperty.Translation, [], ZeroVector,
            SceneInterpolation.BSpline, spline: VectorCurve));
        Validate(new SceneTransformTrack(0, SceneTransformProperty.Translation, [], [], SceneInterpolation.BSpline,
            spline: VectorCurve));
        Validate(new SceneTransformTrack(0, SceneTransformProperty.Rotation, [], [], SceneInterpolation.BSpline,
            spline: RotationCurve));
    }

    /// <summary>The new transform curve enum cannot accidentally enter the ordinary morph sampler as linear interpolation.</summary>
    [Fact]
    public void MorphTrackExplicitlyRejectsBSplineInterpolation()
    {
        var mesh = Triangle(targets: [new SceneMorphTarget("target", [Vector3.Zero, Vector3.Zero, Vector3.Zero])]);
        var ordinary = Single([new SceneAnimation("morph", [new SceneMorphTrack(0, 1, SingleTime, UnitWeight)])], mesh);
        SceneValidation.ValidateStructure(ordinary, TestContext.Current.CancellationToken);
        var unsupported = Single([
            new SceneAnimation("morph",
                [new SceneMorphTrack(0, 1, SingleTime, UnitWeight, SceneInterpolation.BSpline)])
        ], mesh);
        Assert.Throws<InvalidDataException>(() =>
            SceneValidation.ValidateStructure(unsupported, TestContext.Current.CancellationToken));
    }

    /// <summary>Unknown enum values and repeated component identities remain invalid even for channels without key data.</summary>
    [Fact]
    public void UndefinedDeclarationsAndDuplicateComponentsAreRejected()
    {
        Reject(new SceneTransformTrack(0, SceneTransformProperty.Translation, SingleTime, ZeroVector,
            state: (SceneAnimationChannelState)99));
        Reject(new SceneTransformTrack(0, SceneTransformProperty.Translation, SingleTime, ZeroVector,
            (SceneInterpolation)99));
        Reject(new SceneTransformTrack(0, (SceneTransformProperty)99, SingleTime, ZeroVector));
        var absent = new SceneTransformTrack(0, SceneTransformProperty.Translation, [], [],
            state: SceneAnimationChannelState.NotDriven);
        var constant = new SceneTransformTrack(0, SceneTransformProperty.Translation, [], [],
            state: SceneAnimationChannelState.Constant, staticValue: ZeroVector);
        var duplicate = Single([new SceneAnimation("duplicate", [], transformTracks: [absent, constant])]);
        Assert.Throws<InvalidDataException>(() =>
            SceneValidation.ValidateStructure(duplicate, TestContext.Current.CancellationToken));
    }

    /// <summary>Uses an otherwise valid exact-node scene to isolate the supplied malformed channel declaration.</summary>
    /// <param name="track">The invalid channel whose payload must be refused before presentation.</param>
    private static void Reject(SceneTransformTrack track)
    {
        Assert.Throws<InvalidDataException>(() => Validate(track));
    }

    /// <summary>Runs the actual public structural validation over the existing one-node scene fixture.</summary>
    /// <param name="track">The source transform channel, without any synthetic repair or derived samples.</param>
    private static void Validate(SceneTransformTrack track)
    {
        SceneValidation.ValidateStructure(
            Single([new SceneAnimation("channel", [], transformTracks: [track])]),
            TestContext.Current.CancellationToken);
    }
}
