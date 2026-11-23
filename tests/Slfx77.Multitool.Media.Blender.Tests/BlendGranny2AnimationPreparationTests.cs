// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;

namespace Slfx77.Multitool.Media.Blender.Tests;

/// <summary>Checks independent Blender candidate channels without opening raw native export admission.</summary>
public sealed class BlendGranny2AnimationPreparationTests
{
    private static readonly float[] SourceTimes = [0, 2];
    private static readonly float[] SourceValues = [0, 0, 0, 2, 0, 0];
    private static readonly float[] Refinements = [1.5f, .25f, .25f];

    /// <summary>Actual lowerer buffers retain native matrix samples and source identity, with independent destination bounds.</summary>
    [Fact]
    public void NativeLoweringAndRefinementRetainOriginalFrames()
    {
        var token = TestContext.Current.CancellationToken;
        var clip = Clip(2, null, token);
        var curve = Assert.Single(BlendAnimationCurves.Enumerate(clip));
        var source = curve.MatrixTrack!.Granny2Srt!;
        var candidate = BlendGranny2AnimationPreparation.Prepare(curve, Refinements, cancellationToken: token);
        Assert.Same(clip, candidate.Samples.Clip);
        Assert.Same(curve.MatrixTrack, candidate.Samples.Track);
        Assert.Contains(.25f, candidate.Samples.Times);
        Assert.Contains(1.5f, candidate.Samples.Times);
        Assert.Equal(candidate.Samples.Times, candidate.Destination.Times);
        Assert.Equal(candidate.Samples.Values, candidate.Destination.Values);
        for (var key = 0; key < candidate.Samples.Times.Count; key++)
        {
            var matrix = source.SampleFrame(candidate.Samples.Times[key], token)
                .ComposeWorld(Matrix4x4.Identity, token);
            for (var lane = 0; lane < 16; lane++)
            {
                Assert.Equal(BitConverter.SingleToInt32Bits(matrix[lane / 4, lane % 4]),
                    BitConverter.SingleToInt32Bits(candidate.Samples.Values[key * 16 + lane]));
            }
        }

        var native = BlendAnimationCurves.LowerNative(curve, token);
        var first = BlendGranny2AnimationPreparation.Prepare(curve, cancellationToken: token);
        Assert.Equal(first.Destination.Times, native.Times);
        Assert.Equal(first.Destination.Values, native.Values);
        Assert.Equal(SceneInterpolation.Linear, native.Interpolation);
        Assert.Equal(SourceTimes, source.Translation!.Times);
        Assert.Equal(SourceValues, source.Translation.ControlPoints);
        Assert.Empty(curve.MatrixTrack.Times);
    }

    /// <summary>Shared tracks with distinct clip clocks prepare distinct values; forged source contexts are refused.</summary>
    [Fact]
    public void ClipClockAndPlaybackIdentityRemainExact()
    {
        var token = TestContext.Current.CancellationToken;
        var original = Clip(1, null, token);
        var second = new SceneAnimation("same", [], matrixTracks: original.MatrixTracks, durationSeconds: 1,
            clock: new SceneAnimationClock(1, 1, 0, 2, SceneAnimationCycle.Clamp));
        var firstCurve = Assert.Single(BlendAnimationCurves.Enumerate(original));
        var secondCurve = Assert.Single(BlendAnimationCurves.Enumerate(second));
        var first = BlendGranny2AnimationPreparation.Prepare(firstCurve, cancellationToken: token);
        var changed = BlendGranny2AnimationPreparation.Prepare(secondCurve, cancellationToken: token);
        Assert.Equal(0, first.Samples.Values[12]);
        Assert.Equal(1, changed.Samples.Values[12]);
        Assert.Throws<ArgumentException>(() => BlendGranny2AnimationPreparation.Prepare(
            firstCurve with { SourceAnimation = second }, cancellationToken: token));
        Assert.Throws<ArgumentException>(() => BlendGranny2AnimationPreparation.Prepare(
            firstCurve with { SourceAnimation = null }, cancellationToken: token));
        Assert.Throws<ArgumentException>(() => BlendGranny2AnimationPreparation.Prepare(
            firstCurve with { PlaybackDurationSeconds = .5f }, cancellationToken: token));
    }

    /// <summary>
    ///     Private working storage and persistent charges remain bounded; callback failure or cancellation returns no
    ///     result.
    /// </summary>
    [Fact]
    public void WorkAndMemoryAdmissionPreserveFailureAndCancellation()
    {
        var token = TestContext.Current.CancellationToken;
        var curve = Assert.Single(BlendAnimationCurves.Enumerate(Clip(2, null, token)));
        Assert.Throws<ArgumentOutOfRangeException>(() => BlendGranny2AnimationPreparation.Prepare(
            curve, retainedBytes: -1, cancellationToken: token));
        Assert.Throws<NotSupportedException>(() => BlendGranny2AnimationPreparation.Prepare(
            curve, retainedBytes: SceneGranny2AnimationSampling.MaximumWorkingBytes, cancellationToken: token));
        var charged = 0;
        var error = new InvalidDataException("Fixture visit budget exhausted.");
        Assert.Same(error, Assert.Throws<InvalidDataException>(() => BlendGranny2AnimationPreparation.Prepare(curve,
            chargeWork: count =>
            {
                charged += count;
                throw error;
            }, cancellationToken: token)));
        Assert.True(charged > 0);
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(token);
        Assert.Throws<OperationCanceledException>(() => BlendGranny2AnimationPreparation.Prepare(curve,
            chargeWork: _ => cancellation.Cancel(), cancellationToken: cancellation.Token));
        Assert.Equal(SourceValues, curve.MatrixTrack!.Granny2Srt!.Translation!.ControlPoints);
    }

    /// <summary>The authored interval is retained, including zero, without inventing holds or exceeding Blender's timeline.</summary>
    [Fact]
    public void CompleteWindowIsRequiredBeforeDestinationPreparation()
    {
        var token = TestContext.Current.CancellationToken;
        var outside = Assert.Single(BlendAnimationCurves.Enumerate(Clip(3, null, token)));
        Assert.Throws<NotSupportedException>(() =>
            BlendGranny2AnimationPreparation.Prepare(outside, cancellationToken: token));
        var tooLong = Assert.Single(BlendAnimationCurves.Enumerate(Clip(32768, null, token)));
        Assert.Throws<NotSupportedException>(() =>
            BlendGranny2AnimationPreparation.Prepare(tooLong, cancellationToken: token));
        var zero = Assert.Single(BlendAnimationCurves.Enumerate(Clip(0, null, token)));
        var candidate = BlendGranny2AnimationPreparation.Prepare(zero, cancellationToken: token);
        Assert.Equal(0, Assert.Single(candidate.Samples.Times));
        Assert.Empty(candidate.Destination.SegmentInterpolations);
    }

    /// <summary>Creates a raw translation with an explicit output duration and optional clip clock.</summary>
    /// <param name="duration">Original complete output endpoint.</param>
    /// <param name="clock">Optional original clip clock.</param>
    /// <param name="token">Cancels immutable native source construction.</param>
    /// <returns>A source-only clip without writer preparation.</returns>
    private static SceneAnimation Clip(float duration, SceneAnimationClock? clock, CancellationToken token)
    {
        var raw = new SceneGranny2SrtCurve(SceneGrannySrt.Identity,
            new SceneGrannyCurve(1, 3, SourceTimes, SourceValues), null, null,
            SceneGranny2Precision.Pc53, SceneGranny2Precision.Pc24, token);
        return new SceneAnimation("same", [], matrixTracks: [new SceneMatrixTrack(0, raw)],
            durationSeconds: duration, clock: clock);
    }
}
