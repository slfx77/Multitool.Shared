// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;

namespace Slfx77.Multitool.Media.Blender.Tests;

/// <summary>Checks reused native samples against independent complete Blender candidate preparation.</summary>
public sealed class BlendGranny2IncrementalPreparationTests
{
    private static readonly float[] ExistingTimes = [.125f, .875f];
    private static readonly float[] AdditionalTimes = [.1875f, .5625f, MathF.BitIncrement(.5625f), .1875f];
    private static readonly float[] Midpoint = [.5f];
    private static readonly float[] Quarter = [.25f];

    /// <summary>Direct and cached refinements reproduce an independent full union, including destination certificates.</summary>
    [Fact]
    public void IncrementalCandidatesMatchFullPreparationWithLessChargedWork()
    {
        var token = TestContext.Current.CancellationToken;
        var curve = Curves(token)[0];
        var previous = BlendGranny2AnimationPreparation.Prepare(curve, ExistingTimes, cancellationToken: token);
        var previousTimes = Bits(previous.Samples.Times);
        var previousValues = Bits(previous.Samples.Values);
        var union = previous.Samples.Times.Concat(AdditionalTimes).ToArray();
        var fullWork = 0;
        var full = BlendGranny2AnimationPreparation.Prepare(curve, union,
            chargeWork: count => fullWork += count, cancellationToken: token);
        var incrementalWork = 0;

        var incremental = BlendGranny2AnimationPreparation.Refine(curve, previous, AdditionalTimes,
            chargeWork: count => incrementalWork += count, cancellationToken: token);

        AssertCandidateEqual(full, incremental);
        Assert.True(incrementalWork < fullWork,
            $"Incremental preparation charged {incrementalWork}; complete union preparation charged {fullWork}.");
        Assert.Equal(previousTimes, Bits(previous.Samples.Times));
        Assert.Equal(previousValues, Bits(previous.Samples.Values));
        Assert.DoesNotContain(.5625f, previous.Samples.Times);
        Assert.Contains(.5625f, incremental.Samples.Times);
        Assert.Contains(MathF.BitIncrement(.5625f), incremental.Samples.Times);

        var owner = new BlendGrannySrtPreparation();
        var retained = owner.RefineGranny2(curve, ExistingTimes, token);
        AssertCandidateEqual(previous, retained);
        var cachedWork = 0;
        var cached = owner.RefineGranny2(curve, AdditionalTimes, token, chargeWork: count => cachedWork += count);
        AssertCandidateEqual(full, cached);
        Assert.True(cachedWork < fullWork,
            $"Cached incremental replacement charged {cachedWork}; complete union preparation charged {fullWork}.");
        Assert.Equal(previousTimes, Bits(retained.Samples.Times));
        Assert.Equal(previousValues, Bits(retained.Samples.Values));
        Assert.Same(cached, owner.GetGranny2(curve, token));
        Assert.Equal(2, owner.NativeRevision);
    }

    /// <summary>The direct reuse API rejects a different clip, another valid retained track and a stale playback view.</summary>
    /// <param name="mismatch">Zero changes clip identity, one selects the other track, and two changes the stored extent.</param>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void PreviousCandidateRequiresTheExactOriginalContext(int mismatch)
    {
        var token = TestContext.Current.CancellationToken;
        var curves = Curves(token);
        var curve = curves[0];
        var previous = BlendGranny2AnimationPreparation.Prepare(curve, ExistingTimes, cancellationToken: token);
        var values = Bits(previous.Samples.Values);
        var clip = curve.SourceAnimation!;
        var otherClip = new SceneAnimation(clip.Name, [], matrixTracks: clip.MatrixTracks,
            durationSeconds: clip.DurationSeconds, clock: clip.Clock);
        var different = mismatch switch
        {
            0 => BlendAnimationCurves.Enumerate(otherClip).First(),
            1 => curves[1],
            _ => curve with { PlaybackDurationSeconds = .5f }
        };
        var charged = 0;
        BlendGranny2AnimationCandidate? published = null;

        Assert.Throws<ArgumentException>(() => published = BlendGranny2AnimationPreparation.Refine(
            different, previous, AdditionalTimes, chargeWork: count => charged += count, cancellationToken: token));

        Assert.Null(published);
        Assert.Equal(0, charged);
        Assert.Same(clip, previous.Samples.Clip);
        Assert.Same(curve.MatrixTrack, previous.Samples.Track);
        Assert.Equal(values, Bits(previous.Samples.Values));
    }

    /// <summary>Failure at destination preparation after native merge leaves the protected cache and prior buffers intact.</summary>
    /// <param name="cancel">Cancels from the final destination work charge instead of throwing a budget refusal.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void DestinationPreparationFailurePreservesThePreviousCache(bool cancel)
    {
        var token = TestContext.Current.CancellationToken;
        var curve = Curves(token)[0];
        var owner = new BlendGrannySrtPreparation();
        var previous = owner.RefineGranny2(curve, ExistingTimes, token);
        var previousTimes = Bits(previous.Samples.Times);
        var previousValues = Bits(previous.Samples.Values);
        var destinationValues = Bits(previous.Destination.Values);
        var retainedBytes = owner.RetainedBytes;
        var expectedCount = previous.Samples.Times.Union(AdditionalTimes).Count();
        Assert.True(expectedCount > curve.SourceAnimation!.MatrixTracks.Count);
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(token);
        var refusal = SceneBoundResourceFailure.Create("Fixture destination preparation allowance exhausted.");
        var reachedDestination = false;
        var charged = 0;
        BlendGranny2AnimationCandidate? published = null;
        var failure = Record.Exception(() => published = owner.RefineGranny2(curve, AdditionalTimes, cancellation.Token,
            chargeWork: count =>
            {
                charged += count;
                // Source admission charges the two tracks; searches and merged keys charge one each.
                // The complete destination owner charges every replacement key together.
                if (count != expectedCount)
                {
                    return;
                }

                reachedDestination = true;
                if (cancel)
                {
                    cancellation.Cancel();
                }
                else
                {
                    throw refusal;
                }
            }));

        Assert.True(reachedDestination);
        Assert.True(charged > expectedCount);
        if (cancel)
        {
            Assert.Equal(cancellation.Token, Assert.IsType<OperationCanceledException>(failure).CancellationToken);
        }
        else
        {
            Assert.Same(refusal, failure);
        }

        Assert.Null(published);
        Assert.Equal(1, owner.NativeRevision);
        Assert.Equal(1, owner.Count);
        Assert.Equal(retainedBytes, owner.RetainedBytes);
        Assert.Same(previous, owner.GetGranny2(curve, token));
        Assert.Equal(previousTimes, Bits(previous.Samples.Times));
        Assert.Equal(previousValues, Bits(previous.Samples.Values));
        Assert.Equal(destinationValues, Bits(previous.Destination.Values));
        var recovered = owner.RefineGranny2(curve, AdditionalTimes, token);
        Assert.NotSame(previous, recovered);
        Assert.Equal(2, owner.NativeRevision);
    }

    /// <summary>Endpoint samples do not conceal an undefined quaternion reached only by a newly requested instant.</summary>
    [Fact]
    public void NewNativeArithmeticFailureDoesNotReplaceTheBlenderCandidate()
    {
        var token = TestContext.Current.CancellationToken;
        var raw = new SceneGranny2SrtCurve(SceneGrannySrt.Identity, null,
            new SceneGrannyCurve(1, 4, [0, 1], [0, 0, 0, 1, 0, 0, 0, -1]), null,
            SceneGranny2Precision.Pc53, SceneGranny2Precision.Pc53, token);
        var clip = new SceneAnimation("undefined interior", [], matrixTracks: [new SceneMatrixTrack(0, raw)],
            durationSeconds: 1);
        var curve = Assert.Single(BlendAnimationCurves.Enumerate(clip));
        var owner = new BlendGrannySrtPreparation();
        var previous = owner.GetGranny2(curve, token);
        var previousValues = Bits(previous.Samples.Values);
        var retainedBytes = owner.RetainedBytes;
        Assert.DoesNotContain(.5f, previous.Samples.Times);
        BlendGranny2AnimationCandidate? published = null;

        Assert.Throws<ArithmeticException>(() => published = owner.RefineGranny2(curve, Midpoint, token));

        Assert.Null(published);
        Assert.Same(previous, owner.GetGranny2(curve, token));
        Assert.Equal(0, owner.NativeRevision);
        Assert.Equal(retainedBytes, owner.RetainedBytes);
        Assert.Equal(previousValues, Bits(previous.Samples.Values));
        var recovered = owner.RefineGranny2(curve, Quarter, token);
        Assert.Contains(.25f, recovered.Samples.Times);
        Assert.DoesNotContain(.5f, recovered.Samples.Times);
        Assert.Equal(1, owner.NativeRevision);
    }

    /// <summary>Creates two retained tracks with nine translation knots, constant rotation/shear and nested clocks.</summary>
    private static BlendAnimationCurve[] Curves(CancellationToken token)
    {
        var times = new float[9];
        var positions = new float[times.Length * 3];
        for (var key = 0; key < times.Length; key++)
        {
            times[key] = key / 8f;
            positions[key * 3] = key * .3125f;
            positions[key * 3 + 1] = -key * .0625f;
            positions[key * 3 + 2] = key % 3 * .1875f;
        }

        var raw = new SceneGranny2SrtCurve(SceneGrannySrt.Identity, new SceneGrannyCurve(1, 3, times, positions),
            new SceneGrannyCurve(0, 4, [0], [.125f, -.25f, .375f, .875f]),
            [
                new SceneGrannyCurve(0, 3, [0], [1.125f, .125f, 0]),
                new SceneGrannyCurve(0, 3, [0], [-.0625f, .875f, .25f]),
                new SceneGrannyCurve(0, 3, [0], [.125f, 0, 1.25f])
            ],
            SceneGranny2Precision.Pc53, SceneGranny2Precision.Pc24, token);
        var trackClock = new SceneAnimationClock(1, .125f, 0, 1, SceneAnimationCycle.Clamp);
        var clip = new SceneAnimation("incremental", [],
            matrixTracks: [new SceneMatrixTrack(0, raw, trackClock), new SceneMatrixTrack(1, raw, trackClock)],
            durationSeconds: 1, clock: new SceneAnimationClock(.5f, .25f, 0, 1, SceneAnimationCycle.Clamp));
        return BlendAnimationCurves.Enumerate(clip).ToArray();
    }

    /// <summary>Compares every stored native/emitted bit and the complete independent destination evidence.</summary>
    private static void AssertCandidateEqual(BlendGranny2AnimationCandidate expected,
        BlendGranny2AnimationCandidate actual)
    {
        Assert.Same(expected.Samples.Clip, actual.Samples.Clip);
        Assert.Same(expected.Samples.Track, actual.Samples.Track);
        Assert.Equal(BitConverter.SingleToInt32Bits(expected.Samples.PlaybackDurationSeconds),
            BitConverter.SingleToInt32Bits(actual.Samples.PlaybackDurationSeconds));
        Assert.Equal(Bits(expected.Samples.Times), Bits(actual.Samples.Times));
        Assert.Equal(Bits(expected.Samples.Values), Bits(actual.Samples.Values));
        var first = expected.Destination;
        var second = actual.Destination;
        Assert.Equal(Bits(first.Times), Bits(second.Times));
        Assert.Equal(Bits(first.Values), Bits(second.Values));
        Assert.Equal(first.SegmentInterpolations, second.SegmentInterpolations);
        Assert.Equal(first.NativeErrors.Select(BitConverter.DoubleToInt64Bits),
            second.NativeErrors.Select(BitConverter.DoubleToInt64Bits));
        double[] firstMetrics =
        [
            first.ChordAbsoluteError, first.EvaluationAbsoluteError, first.SnapAbsoluteError,
            first.MaximumPlaybackTimeErrorSeconds, first.Magnitude, first.PlaybackDurationSeconds
        ];
        double[] secondMetrics =
        [
            second.ChordAbsoluteError, second.EvaluationAbsoluteError, second.SnapAbsoluteError,
            second.MaximumPlaybackTimeErrorSeconds, second.Magnitude, second.PlaybackDurationSeconds
        ];
        Assert.Equal(firstMetrics.Select(BitConverter.DoubleToInt64Bits),
            secondMetrics.Select(BitConverter.DoubleToInt64Bits));
        for (var lane = 0; lane < 16; lane++)
        {
            Assert.Equal(BitConverter.DoubleToInt64Bits(first.RuntimeLocalEnvelope.Components[lane].Low),
                BitConverter.DoubleToInt64Bits(second.RuntimeLocalEnvelope.Components[lane].Low));
            Assert.Equal(BitConverter.DoubleToInt64Bits(first.RuntimeLocalEnvelope.Components[lane].High),
                BitConverter.DoubleToInt64Bits(second.RuntimeLocalEnvelope.Components[lane].High));
        }
    }

    /// <summary>Preserves signed zero and every stored Float32 bit in immutable sample/control comparisons.</summary>
    private static int[] Bits(IReadOnlyList<float> values)
    {
        return values.Select(BitConverter.SingleToInt32Bits).ToArray();
    }
}
