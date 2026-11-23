// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;

namespace Slfx77.Multitool.Core.Tests.Models.Export;

/// <summary>
///     Checks shared native candidate samples without treating sampled keys as interpolation or source-domain
///     evidence.
/// </summary>
public sealed class SceneGranny2AnimationSamplingTests
{
    private static readonly float[] SourceTimes = [0, 1, 2];
    private static readonly float[] SourceTranslations = [1, 2, 3, 3, 4, 5, 5, 8, 9];
    private static readonly float[] PointTime = [0];
    private static readonly float[] RawRotation = [.25f, -.5f, .75f, 1.25f];
    private static readonly float[] Refinements = [1.5f, .25f, .25f];
    private static readonly float[] SingleRefinement = [.25f];
    private static readonly float[] Midpoint = [2];
    private static readonly float[] PlateauTimes = [0, 1, 2, 3, 4];
    private static readonly float[] PlateauTranslations = [0, 0, 0, 1, 0, 0, 2, 0, 0, 3, 0, 0, 4, 0, 0];
    private static readonly float[] ExpectedPlateauKeys = [0, 1, MathF.BitIncrement(1), 2, MathF.BitDecrement(3), 3, 4];

    private static readonly float[] InvalidExtents =
        [float.NaN, float.PositiveInfinity, float.NegativeInfinity, -1, BitConverter.Int32BitsToSingle(int.MinValue)];

    private static readonly float[][] InvalidRefinements =
        [[float.NaN], [float.PositiveInfinity], [-1], [BitConverter.Int32BitsToSingle(int.MinValue)], [3]];

    private static readonly float[] ShortTimes = [0, 1];
    private static readonly float[] ShortRotations = [0, 0, 0, 1, 0, 0, 0, 1];
    private static readonly float[] ZeroRotation = [0, 0, 0, 0];
    private static readonly Matrix4x4[] IdentityMatrix = [Matrix4x4.Identity];

    /// <summary>
    ///     Explicit extent and refinement retain exact native matrix bits, original owners and immutable copied output
    ///     arrays.
    /// </summary>
    /// <param name="precision">The retained native arithmetic precision.</param>
    [Theory]
    [InlineData(SceneGranny2Precision.Pc24)]
    [InlineData(SceneGranny2Precision.Pc53)]
    public void RefinedSamplesRetainNativeBitsAndOriginalOwners(SceneGranny2Precision precision)
    {
        var token = TestContext.Current.CancellationToken;
        var raw = Source(new SceneGrannyCurve(1, 3, SourceTimes, SourceTranslations),
            new SceneGrannyCurve(0, 4, PointTime, RawRotation), precision);
        var track = new SceneMatrixTrack(0, raw);
        var clip = new SceneAnimation("explicit extent", [], matrixTracks: [track], durationSeconds: 17);
        var requested = Refinements.ToArray();
        var result = SceneGranny2AnimationSampling.Prepare(clip, track, 2, requested, cancellationToken: token);
        requested[0] = float.NaN;
        Assert.Same(clip, result.Clip);
        Assert.Same(track, result.Track);
        Assert.Same(raw, result.Track.Granny2Srt);
        Assert.Equal(2, result.PlaybackDurationSeconds);
        Assert.Equal(0, result.Times[0]);
        Assert.Equal(2, result.Times[^1]);
        Assert.All(Refinements, seconds => Assert.Contains(seconds, result.Times));
        AssertNativeSamples(result, token);
        Assert.Throws<NotSupportedException>(() => Assert.IsAssignableFrom<IList<float>>(result.Times)[0] = 9);
        Assert.Throws<NotSupportedException>(() => Assert.IsAssignableFrom<IList<float>>(result.Values)[0] = 9);
    }

    /// <summary>Clock stores retain rounded plateaus while the caller alone selects the output extent.</summary>
    [Fact]
    public void NestedClocksPreservePlateausWithoutAdoptingWriterExtentPolicy()
    {
        var token = TestContext.Current.CancellationToken;
        var raw = Source(new SceneGrannyCurve(0, 3, PlateauTimes, PlateauTranslations));
        var clipClock = new SceneAnimationClock(1, 16777216, 16777216, 16777220, SceneAnimationCycle.Clamp);
        var trackClock = new SceneAnimationClock(1, -16777216, 0, 4, SceneAnimationCycle.Clamp);
        var track = new SceneMatrixTrack(0, raw, trackClock);
        var clip = new SceneAnimation("rounded", [], matrixTracks: [track], durationSeconds: 99, clock: clipClock);
        var result = SceneGranny2AnimationSampling.Prepare(clip, track, 4, Midpoint, cancellationToken: token);
        Assert.Equal(ExpectedPlateauKeys, result.Times);
        Assert.Equal(4, result.PlaybackDurationSeconds);
        AssertNativeSamples(result, token);
    }

    /// <summary>Invalid extents, refinement keys, exact source identity and native source domains refuse complete sampling.</summary>
    [Fact]
    public void InvalidInputsAndUnreachableNativeDomainsRefuseTheWholeResult()
    {
        var token = TestContext.Current.CancellationToken;
        var track = new SceneMatrixTrack(0, Source());
        var clip = new SceneAnimation("validation", [], matrixTracks: [track]);
        foreach (var duration in InvalidExtents)
        {
            Assert.Throws<NotSupportedException>(() =>
                SceneGranny2AnimationSampling.Prepare(clip, track, duration, cancellationToken: token));
        }

        foreach (var times in InvalidRefinements)
        {
            Assert.Throws<ArgumentOutOfRangeException>(() =>
                SceneGranny2AnimationSampling.Prepare(clip, track, 2, times, cancellationToken: token));
        }

        Assert.Throws<ArgumentNullException>(() =>
            SceneGranny2AnimationSampling.Prepare(null!, track, 2, cancellationToken: token));
        Assert.Throws<ArgumentNullException>(() =>
            SceneGranny2AnimationSampling.Prepare(clip, null!, 2, cancellationToken: token));
        Assert.Throws<ArgumentNullException>(() =>
            SceneGranny2AnimationSampling.Prepare(clip, track, null!, cancellationToken: token));
        var ordinary = new SceneMatrixTrack(0, PointTime, IdentityMatrix, SceneMatrixInterpolation.LinearClamped);
        Assert.Throws<ArgumentException>(() =>
            SceneGranny2AnimationSampling.Prepare(clip, ordinary, 2, cancellationToken: token));
        Assert.Throws<ArgumentException>(() => SceneGranny2AnimationSampling.Prepare(clip,
            new SceneMatrixTrack(0, track.Granny2Srt!), 2, cancellationToken: token));
        var shortTrack = new SceneMatrixTrack(0, Source(new SceneGrannyCurve(1, 3, SourceTimes, SourceTranslations),
            new SceneGrannyCurve(0, 4, ShortTimes, ShortRotations)));
        var shortClip = new SceneAnimation("domain", [], matrixTracks: [shortTrack]);
        var failure = Assert.Throws<NotSupportedException>(() =>
            SceneGranny2AnimationSampling.Prepare(shortClip, shortTrack, 2, cancellationToken: token));
        Assert.IsType<ArgumentOutOfRangeException>(failure.InnerException);
        AssertNativeSamples(SceneGranny2AnimationSampling.Prepare(shortClip, shortTrack, 1, cancellationToken: token),
            token);
        var zeroTrack = new SceneMatrixTrack(0, Source(rotation: new SceneGrannyCurve(0, 4, PointTime, ZeroRotation)));
        var zeroClip = new SceneAnimation("zero norm", [], matrixTracks: [zeroTrack]);
        Assert.Throws<ArithmeticException>(() =>
            SceneGranny2AnimationSampling.Prepare(zeroClip, zeroTrack, 1, cancellationToken: token));
        var point = SceneGranny2AnimationSampling.Prepare(clip, track, 0, cancellationToken: token);
        Assert.Equal(0, Assert.Single(point.Times));
        AssertNativeSamples(point, token);
    }

    /// <summary>Over-budget, invalid-owner and canceled preflight never invoke writer extent selection or publish samples.</summary>
    [Fact]
    public void DeferredExtentRunsOnlyAfterSuccessfulBoundedPreflight()
    {
        var token = TestContext.Current.CancellationToken;
        var track = new SceneMatrixTrack(0, Source());
        var clip = new SceneAnimation("preflight", [], matrixTracks: [track]);
        var calls = 0;
        Func<float> duration = () =>
        {
            calls++;
            return 2;
        };
        Assert.Throws<NotSupportedException>(() => SceneGranny2AnimationSampling.Prepare(clip, track, duration,
            retainedBytes: SceneGranny2AnimationSampling.MaximumWorkingBytes, cancellationToken: token));
        Assert.Throws<ArgumentOutOfRangeException>(() => SceneGranny2AnimationSampling.Prepare(clip, track, duration,
            retainedBytes: -1, cancellationToken: token));
        var excessive = new float[SceneGranny2AnimationSampling.MaximumKeys + 1];
        Assert.Throws<NotSupportedException>(() => SceneGranny2AnimationSampling.Prepare(clip, track, duration,
            excessive,
            cancellationToken: token));
        Assert.Throws<ArgumentException>(() => SceneGranny2AnimationSampling.Prepare(clip,
            new SceneMatrixTrack(0, track.Granny2Srt!), duration, cancellationToken: token));
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(token);
        var charged = 0;
        var error = Assert.Throws<OperationCanceledException>(() => SceneGranny2AnimationSampling.Prepare(clip, track,
            duration,
            chargeWork: count =>
            {
                charged += count;
                cancellation.Cancel();
            }, cancellationToken: cancellation.Token));
        Assert.Equal(cancellation.Token, error.CancellationToken);
        Assert.True(charged > 0);
        Assert.Equal(0, calls);
        Assert.Throws<OperationCanceledException>(() => SceneGranny2AnimationSampling.Prepare(clip, track, duration,
            cancellationToken: cancellation.Token));
        Assert.Equal(0, calls);
        var accepted = SceneGranny2AnimationSampling.Prepare(clip, track, duration, cancellationToken: token);
        Assert.Equal(1, calls);
        Assert.Equal(2, accepted.PlaybackDurationSeconds);
    }

    /// <summary>Duration and work callback exceptions remain unchanged, with delivered work retained across failed attempts.</summary>
    [Fact]
    public void CallbackFailuresAndCancellationRetainChargesWithoutPublishingSamples()
    {
        var token = TestContext.Current.CancellationToken;
        var track = new SceneMatrixTrack(0, Source());
        var clip = new SceneAnimation("callbacks", [], matrixTracks: [track]);
        var charged = 0;
        var durationCalls = 0;
        var durationFailure = new InvalidDataException("Fixture writer refuses its extent.");
        SceneGranny2AnimationSamples? published = null;
        Assert.Same(durationFailure, Assert.Throws<InvalidDataException>(() => published =
            SceneGranny2AnimationSampling.Prepare(
                clip, track, () =>
                {
                    durationCalls++;
                    throw durationFailure;
                },
                chargeWork: count => charged += count, cancellationToken: token)));
        Assert.Equal(1, durationCalls);
        Assert.True(charged > 0);
        var previousCharge = charged;
        var visits = 0;
        var workFailure = new ArgumentOutOfRangeException("fixtureBudget");
        Assert.Same(workFailure, Assert.Throws<ArgumentOutOfRangeException>(() => published =
            SceneGranny2AnimationSampling.Prepare(
                clip, track, 2, chargeWork: count =>
                {
                    charged += count;
                    if (++visits == 2)
                    {
                        throw workFailure;
                    }
                }, cancellationToken: token)));
        Assert.Equal(2, visits);
        Assert.True(charged > previousCharge);
        previousCharge = charged;
        visits = 0;
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(token);
        var canceled = Assert.Throws<OperationCanceledException>(() => published =
            SceneGranny2AnimationSampling.Prepare(
                clip, track, 2, chargeWork: count =>
                {
                    charged += count;
                    if (++visits == 2)
                    {
                        cancellation.Cancel();
                    }
                }, cancellationToken: cancellation.Token));
        Assert.Equal(cancellation.Token, canceled.CancellationToken);
        Assert.True(charged > previousCharge);
        Assert.Null(published);
    }

    /// <summary>A small native partition shares the existing allowance with large retained buffers without changing samples.</summary>
    [Fact]
    public void TinySamplingBesideLargeRetainedBuffersPreservesEveryNativeBit()
    {
        var token = TestContext.Current.CancellationToken;
        var raw = Source(new SceneGrannyCurve(1, 3, SourceTimes, SourceTranslations),
            new SceneGrannyCurve(0, 4, PointTime, RawRotation), SceneGranny2Precision.Pc24);
        var track = new SceneMatrixTrack(0, raw);
        var clip = new SceneAnimation("retained buffers", [], matrixTracks: [track]);
        var expected = SceneGranny2AnimationSampling.Prepare(clip, track, 2, Refinements, cancellationToken: token);
        var actual = SceneGranny2AnimationSampling.Prepare(clip, track, 2, Refinements,
            120L * 1024 * 1024, cancellationToken: token);
        Assert.Same(clip, actual.Clip);
        Assert.Same(track, actual.Track);
        Assert.Equal(expected.Times, actual.Times);
        Assert.Equal(expected.Values.Select(BitConverter.SingleToInt32Bits),
            actual.Values.Select(BitConverter.SingleToInt32Bits));
        AssertNativeSamples(actual, token);
    }

    /// <summary>Actual key or selector-cell growth can exhaust retained headroom without publishing partial samples.</summary>
    /// <param name="requestedKeys">Whether caller keys or original native selectors supply the growing domain.</param>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void GrowingSamplingRefusesAtomicallyWithOrWithoutAWorkCallback(bool requestedKeys)
    {
        var token = TestContext.Current.CancellationToken;
        var times = Enumerable.Range(0, 2048).Select(static index => (float)index).ToArray();
        var raw = requestedKeys ? Source() : Source(new SceneGrannyCurve(0, 3, times, new float[times.Length * 3]));
        var track = new SceneMatrixTrack(0, raw);
        var clip = new SceneAnimation("growing buffers", [], matrixTracks: [track]);
        IReadOnlyList<float>? refinements = requestedKeys ? times : null;
        var retainedBytes = SceneGranny2AnimationSampling.MaximumWorkingBytes - 256L * 1024;
        var calls = 0;
        var charged = 0;
        var duration = () =>
        {
            calls++;
            return times[^1];
        };
        SceneGranny2AnimationSamples? published = null;
        var failure = Assert.Throws<NotSupportedException>(() => published = SceneGranny2AnimationSampling.Prepare(
            clip, track, duration, refinements, retainedBytes, count => charged += count, token));
        Assert.Contains("128 MiB working allowance", failure.Message, StringComparison.Ordinal);
        Assert.Equal(1, calls);
        Assert.InRange(charged, 2, times.Length);
        Assert.Null(published);
        var withoutCallback = Assert.Throws<NotSupportedException>(() => published =
            SceneGranny2AnimationSampling.Prepare(
                clip, track, duration, refinements, retainedBytes, cancellationToken: token));
        Assert.Equal(failure.Message, withoutCallback.Message);
        Assert.Equal(2, calls);
        Assert.Null(published);
    }

    /// <summary>Duplicate requests consume their original visit work while sharing one retained sample key.</summary>
    [Fact]
    public void DuplicateRequestsShareStorageButRetainEveryWorkCharge()
    {
        var token = TestContext.Current.CancellationToken;
        var track = new SceneMatrixTrack(0, Source());
        var clip = new SceneAnimation("duplicate requests", [], matrixTracks: [track]);
        var requested = Enumerable.Repeat(SingleRefinement[0], 2048).ToArray();
        var retainedBytes = SceneGranny2AnimationSampling.MaximumWorkingBytes - 256L * 1024;
        var singleWork = 0;
        var repeatedWork = 0;
        var expected = SceneGranny2AnimationSampling.Prepare(clip, track, 2, SingleRefinement, retainedBytes,
            count => singleWork += count, token);
        var actual = SceneGranny2AnimationSampling.Prepare(clip, track, 2, requested, retainedBytes,
            count => repeatedWork += count, token);
        Assert.Equal(expected.Times, actual.Times);
        Assert.Equal(expected.Values.Select(BitConverter.SingleToInt32Bits),
            actual.Values.Select(BitConverter.SingleToInt32Bits));
        Assert.Equal(requested.Length - SingleRefinement.Length, repeatedWork - singleWork);
        AssertNativeSamples(actual, token);
    }

    /// <summary>Creates immutable native controls with explicit source arithmetic policy.</summary>
    /// <param name="translation">Optional original translation.</param>
    /// <param name="rotation">Optional original raw quaternion controls.</param>
    /// <param name="precision">Native sampling and binding precision.</param>
    /// <returns>The exact native source owner.</returns>
    private static SceneGranny2SrtCurve Source(SceneGrannyCurve? translation = null, SceneGrannyCurve? rotation = null,
        SceneGranny2Precision precision = SceneGranny2Precision.Pc53)
    {
        return new SceneGranny2SrtCurve(SceneGrannySrt.Identity,
            translation, rotation, null, precision, precision, TestContext.Current.CancellationToken);
    }

    /// <summary>Checks every stored matrix bit against nested clock stores followed by native frame dispatch at identity.</summary>
    /// <param name="samples">The completed shared candidate samples.</param>
    /// <param name="token">Cancels direct native evaluation.</param>
    private static void AssertNativeSamples(SceneGranny2AnimationSamples samples, CancellationToken token)
    {
        Assert.Equal(samples.Times.Count * 16, samples.Values.Count);
        for (var key = 0; key < samples.Times.Count; key++)
        {
            var clipSeconds = samples.Clip.Clock?.Map(samples.Times[key]) ?? samples.Times[key];
            var sourceSeconds = samples.Track.Clock?.Map(clipSeconds) ?? clipSeconds;
            var expected = samples.Track.Granny2Srt!.SampleFrame(sourceSeconds, token)
                .ComposeWorld(Matrix4x4.Identity, token);
            for (var lane = 0; lane < 16; lane++)
            {
                Assert.Equal(BitConverter.SingleToInt32Bits(expected[lane / 4, lane % 4]),
                    BitConverter.SingleToInt32Bits(samples.Values[key * 16 + lane]));
            }

            if (key > 0)
            {
                Assert.True(samples.Times[key] > samples.Times[key - 1]);
            }
        }
    }
}
