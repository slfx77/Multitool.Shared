// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Xunit;

namespace Slfx77.Multitool.Media.Blender.Tests;

/// <summary>Checks direct-action candidate construction without treating a numeric fixture as native fidelity qualification.</summary>
public sealed class BlendDirectRigChannelsTests
{
    private static readonly Matrix4x4[] IdentityRest = [Matrix4x4.Identity];

    /// <summary>Original source knots, raw quaternion amplitude, exact clip identities and actual-rest ownership survive conversion.</summary>
    [Fact]
    public void SourceChannelsRetainKnotsRawAmplitudeAndSparseClipIdentity()
    {
        var translation = new SceneGrannyCurve(2, 3, [0, .25f, 1], [0, 0, 0, 1, 0, 0, 2, 0, 0], 1);
        var rotation = new SceneGrannyCurve(1, 4, [0], [0, 0, 0, 2]);
        var track = Native(translation, rotation);
        var source = Document([Clip(track), Clip(Native(null, null))]);
        var actual = new[] { Matrix4x4.Identity };
        Assert.True(BlendDirectRigChannels.TryCreate(source, 0, IdentityRest, actual, out var result, out var refusal,
            token: TestContext.Current.CancellationToken), refusal);
        Assert.NotNull(result);
        Assert.Same(source, result.Source);
        actual[0] = Matrix4x4.CreateTranslation(100, 0, 0);
        Assert.Equal(Matrix4x4.Identity, result.ActualRest[0]);
        Assert.Equal(2, result.Actions.Count);
        Assert.Equal(0, result.Actions[0].SourceClip);
        Assert.Equal(1, result.Actions[1].SourceClip);
        Assert.Empty(result.Actions[1].Channels);
        Assert.Single(result.Actions[0].SourceMatrixTracks);
        var position = Assert.Single(result.Actions[0].Channels, static channel => channel.Property == "location");
        Assert.Equal(translation.Times, position.Times);
        Assert.All(position.SegmentInterpolations, static value => Assert.Equal("BEZIER", value));
        Assert.Equal(.25f / 3, position.HandleRightTimes[0]);
        var orientation = Assert.Single(result.Actions[0].Channels, static channel => channel.Property == "rotation_quaternion");
        Assert.Single(orientation.Times);
        Assert.Equal(2f, orientation.Values[0]);
        Assert.Equal(0f, orientation.Values[1]);
        Assert.Equal(2f, rotation.ControlPoints[3]);
        Assert.Equal(1f, result.RestLocal[0].RotationQuaternion[0]);
    }

    /// <summary>A constant reflected source scale stays represented by an editable signed scale, not a mirrored quaternion.</summary>
    [Fact]
    public void ConstantReflectionUsesSignedScale()
    {
        SceneGrannyCurve[] rows =
        [new(0, 3, [0], [1, 0, 0]), new(0, 3, [0], [0, 1, 0]), new(0, 3, [0], [0, 0, -1])];
        var native = new SceneGranny2SrtCurve(SceneGrannySrt.Identity, null, null, rows,
            SceneGranny2Precision.Pc24, SceneGranny2Precision.Pc24);
        var source = Document([Clip(native)]);
        Assert.True(BlendDirectRigChannels.TryCreate(source, 0, IdentityRest, IdentityRest, out var result,
            out var refusal, token: TestContext.Current.CancellationToken), refusal);
        Assert.NotNull(result);
        var scale = Assert.Single(result.Actions[0].Channels);
        Assert.Equal("scale", scale.Property);
        Assert.Equal(1f, scale.Values[0]);
        Assert.Equal(1f, scale.Values[1]);
        Assert.Equal(-1f, scale.Values[2]);
    }

    /// <summary>A changed Blender edit-bone roll changes native channel coordinates while preserving the represented pose basis.</summary>
    [Fact]
    public void ActualBoneRestIsUsedForTheQuaternionBasisChange()
    {
        var original = Quaternion.CreateFromAxisAngle(Vector3.UnitX, .4f);
        var native = Native(null, new SceneGrannyCurve(0, 4, [0], [original.X, original.Y, original.Z, original.W]));
        var source = Document([Clip(native)]);
        var actual = new[] { Matrix4x4.CreateRotationY(.65f) };
        Assert.True(BlendDirectRigChannels.TryCreate(source, 0, IdentityRest, actual, out var result,
            out var refusal, token: TestContext.Current.CancellationToken), refusal);
        Assert.NotNull(result);
        var channel = Assert.Single(result.Actions[0].Channels, static item => item.Property == "rotation_quaternion");
        var q = Quaternion.Normalize(new Quaternion(channel.Values[1], channel.Values[2], channel.Values[3], channel.Values[0]));
        var actualBasis = Matrix4x4.CreateFromQuaternion(q);
        Assert.True(Matrix4x4.Invert(actual[0], out var inverse));
        var expected = actual[0] * Matrix4x4.CreateFromQuaternion(original) * inverse;
        Assert.InRange(Math.Abs(actualBasis.M12 - expected.M12), 0, .000001);
        Assert.InRange(Math.Abs(actualBasis.M13 - expected.M13), 0, .000001);
        Assert.InRange(Math.Abs(actualBasis.M32 - expected.M32), 0, .000001);
    }

    /// <summary>Pruning records the actual dropped scalar discrepancy and retains a separate true-rest seed.</summary>
    [Fact]
    public void OptionalStaticPruningDisclosesActualOmission()
    {
        var source = Document([Clip(Native(new SceneGrannyCurve(0, 3, [0], [.00001f, 0, 0]), null))]);
        Assert.True(BlendDirectRigChannels.TryCreate(source, 0, IdentityRest, IdentityRest, out var result,
            out var refusal, staticDifferenceThreshold: .00002, token: TestContext.Current.CancellationToken), refusal);
        Assert.NotNull(result);
        Assert.Empty(result.Actions[0].Channels);
        Assert.Equal((double).00001f, result.MaximumOmittedStaticDifference);
        Assert.Equal(0f, result.RestLocal[0].Location[0]);
    }

    /// <summary>Discontinuous upper-held values cannot be silently reinterpreted as ordinary destination STEP keys.</summary>
    [Fact]
    public void SourceDiscontinuityRefusesTheDirectRoute()
    {
        var source = Document([Clip(Native(new SceneGrannyCurve(0, 3, [0, .5f, 1],
            [0, 0, 0, 1, 0, 0, 2, 0, 0]), null))]);
        Assert.False(BlendDirectRigChannels.TryCreate(source, 0, IdentityRest, IdentityRest, out var result,
            out var refusal, token: TestContext.Current.CancellationToken));
        Assert.Null(result);
        Assert.Contains("right-hand", refusal, StringComparison.Ordinal);
    }

    /// <summary>A source clock refuses honestly and cancellation propagates instead of becoming a structural fallback.</summary>
    [Fact]
    public void ClockRefusalAndCancellationRemainDistinct()
    {
        var native = Native(new SceneGrannyCurve(1, 3, [0, 1], [0, 0, 0, 1, 0, 0]), null);
        var clip = new SceneAnimation("clock", [], matrixTracks: [new SceneMatrixTrack(0, native)], durationSeconds: 1,
            clock: new SceneAnimationClock(1, 0, 0, 1, SceneAnimationCycle.Clamp));
        var source = Document([clip]);
        Assert.False(BlendDirectRigChannels.TryCreate(source, 0, IdentityRest, IdentityRest, out _, out var refusal,
            token: TestContext.Current.CancellationToken));
        Assert.Contains("unclocked", refusal, StringComparison.Ordinal);
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        var exception = Assert.Throws<OperationCanceledException>(() => BlendDirectRigChannels.TryCreate(source, 0,
            IdentityRest, IdentityRest, out _, out _, token: cancellation.Token));
        Assert.Equal(cancellation.Token, exception.CancellationToken);
    }

    /// <summary>Creates one original typed native source without changing its control policy.</summary>
    private static SceneGranny2SrtCurve Native(SceneGrannyCurve? position, SceneGrannyCurve? rotation) =>
        new(SceneGrannySrt.Identity, position, rotation, null, SceneGranny2Precision.Pc24, SceneGranny2Precision.Pc24);

    /// <summary>Retains an original matrix-track identity and finite complete playback window.</summary>
    private static SceneAnimation Clip(SceneGranny2SrtCurve native) =>
        new("same", [], matrixTracks: [new SceneMatrixTrack(0, native)], durationSeconds: 1);

    /// <summary>Creates a structurally complete original one-joint scene; geometry qualification is a different layer.</summary>
    private static ModelDocument Document(IReadOnlyList<SceneAnimation> clips) =>
        new("granny2", "direct candidate", [new SceneDefinition("scene", [0])],
            [new SceneNode("joint", new SceneGranny2Frame(SceneGrannySrt.Identity,
                SceneGranny2TransformComponents.None, SceneGranny2Precision.Pc24))], [],
            animations: clips, skins: [new SceneSkin("skin", [0], [Matrix4x4.Identity], 0)]);
}
