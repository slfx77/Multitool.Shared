// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;

namespace Slfx77.Multitool.Core.Tests.Models.Export;

/// <summary>Checks incremental native sampling against full preparation without accepting samples as fidelity evidence.</summary>
public sealed class SceneGranny2AnimationRefinementTests
{
    private static readonly float[] SourceTimes = [0, 1, 2, 3, 4];
    private static readonly float[] SourceValues = [0, 0, 0, 1, 0, 0, 2, 0, 0, 3, 0, 0, 4, 0, 0];
    private static readonly float[] Additional = [.25f, 1.5f, .25f];
    private static readonly float[] Later = [.75f, 3.5f];

    /// <summary>Successive refinements retain original matrix bits, nested clock plateaus and every previously admitted key.</summary>
    /// <param name="precision">The unchanged native arithmetic policy.</param>
    [Theory]
    [InlineData(SceneGranny2Precision.Pc24)]
    [InlineData(SceneGranny2Precision.Pc53)]
    public void RefinementMatchesFullSamplingAcrossRoundsAndNestedClocks(SceneGranny2Precision precision)
    {
        var token = TestContext.Current.CancellationToken;
        var raw = new SceneGranny2SrtCurve(SceneGrannySrt.Identity,
            new SceneGrannyCurve(0, 3, SourceTimes, SourceValues), null, null, precision, precision, token);
        var track = new SceneMatrixTrack(0, raw,
            new SceneAnimationClock(1, -16777216, 0, 4, SceneAnimationCycle.Clamp));
        var clip = new SceneAnimation("incremental plateau", [], matrixTracks: [track], durationSeconds: 99,
            clock: new SceneAnimationClock(1, 16777216, 16777216, 16777220, SceneAnimationCycle.Clamp));
        var previous = SceneGranny2AnimationSampling.Prepare(clip, track, 4, cancellationToken: token);
        var beforeTimes = previous.Times.ToArray();
        var beforeBits = previous.Values.Select(BitConverter.SingleToInt32Bits).ToArray();
        var requested = Additional.ToArray();
        var first = SceneGranny2AnimationSampling.Refine(previous, requested, cancellationToken: token);
        requested[0] = float.NaN;
        var result = SceneGranny2AnimationSampling.Refine(first, Later, cancellationToken: token);
        var expected = SceneGranny2AnimationSampling.Prepare(clip, track, 4, Additional.Concat(Later).ToArray(),
            cancellationToken: token);

        Assert.Same(clip, result.Clip);
        Assert.Same(track, result.Track);
        Assert.Same(raw, result.Track.Granny2Srt);
        Assert.Equal(previous.PlaybackDurationSeconds, result.PlaybackDurationSeconds);
        Assert.Equal(expected.Times, result.Times);
        Assert.Equal(expected.Values.Select(BitConverter.SingleToInt32Bits),
            result.Values.Select(BitConverter.SingleToInt32Bits));
        Assert.Equal(beforeTimes, previous.Times);
        Assert.Equal(beforeBits, previous.Values.Select(BitConverter.SingleToInt32Bits));
        Assert.Throws<NotSupportedException>(() => Assert.IsAssignableFrom<IList<float>>(result.Times)[0] = 9);
        Assert.Throws<NotSupportedException>(() => Assert.IsAssignableFrom<IList<float>>(result.Values)[0] = 9);
    }

    /// <summary>
    ///     All requests are validated even when earlier duplicates require no replacement, and exact no-ops reuse
    ///     ownership.
    /// </summary>
    [Fact]
    public void DuplicateAndInvalidRequestsPreserveThePreviousOwner()
    {
        var token = TestContext.Current.CancellationToken;
        var previous = ConstantSamples();
        var charged = 0;
        Assert.Same(previous, SceneGranny2AnimationSampling.Refine(previous, [0, 2, 0],
            chargeWork: count => charged += count, cancellationToken: token));
        var uniqueCharged = 0;
        Assert.Same(previous, SceneGranny2AnimationSampling.Refine(previous, [0, 2],
            chargeWork: count => uniqueCharged += count, cancellationToken: token));
        Assert.True(charged > uniqueCharged);
        Assert.Same(previous, SceneGranny2AnimationSampling.Refine(previous, [], cancellationToken: token));
        foreach (var invalid in new[]
                 {
                     float.NaN, float.PositiveInfinity, float.NegativeInfinity, -1,
                     BitConverter.Int32BitsToSingle(int.MinValue), 3
                 })
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => SceneGranny2AnimationSampling.Refine(previous,
                [0, 0, invalid], cancellationToken: token));
        }

        Assert.Throws<ArgumentNullException>(() =>
            SceneGranny2AnimationSampling.Refine(null!, [], cancellationToken: token));
        Assert.Throws<ArgumentNullException>(() =>
            SceneGranny2AnimationSampling.Refine(previous, null!, cancellationToken: token));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            SceneGranny2AnimationSampling.Refine(previous, [], -1, cancellationToken: token));
        var resourceFailure = Assert.Throws<NotSupportedException>(() => SceneGranny2AnimationSampling.Refine(previous,
            new float[SceneGranny2AnimationSampling.MaximumKeys + 1], cancellationToken: token));
        Assert.True(SceneBoundResourceFailure.IsResourceFailure(resourceFailure));
        Assert.Equal(new float[] { 0, 2 }, previous.Times);
    }

    /// <summary>
    ///     Copying a retained key domain consumes less admitted work than repartitioning and resampling the same full
    ///     union.
    /// </summary>
    [Fact]
    public void RefinementAvoidsRepeatedFullPreparationWork()
    {
        var token = TestContext.Current.CancellationToken;
        var seed = ConstantSamples();
        var original = Enumerable.Range(1, 256).Select(static index => index / 257f).ToArray();
        var previous =
            SceneGranny2AnimationSampling.Prepare(seed.Clip, seed.Track, 2, original, cancellationToken: token);
        var refinedWork = 0;
        var completeWork = 0;
        var actual = SceneGranny2AnimationSampling.Refine(previous, [1.5f],
            chargeWork: count => refinedWork += count, cancellationToken: token);
        var expected = SceneGranny2AnimationSampling.Prepare(seed.Clip, seed.Track, 2,
            previous.Times.Append(1.5f).ToArray(),
            chargeWork: count => completeWork += count, cancellationToken: token);
        Assert.Equal(expected.Times, actual.Times);
        Assert.Equal(expected.Values.Select(BitConverter.SingleToInt32Bits),
            actual.Values.Select(BitConverter.SingleToInt32Bits));
        Assert.True(refinedWork < completeWork,
            $"Incremental work {refinedWork} must be below full preparation work {completeWork}.");
        Assert.True(refinedWork >= actual.Times.Count);
    }

    /// <summary>
    ///     Failures from admission callbacks and cancellation remain unchanged and never publish or modify retained
    ///     samples.
    /// </summary>
    [Fact]
    public void FailureAndCancellationLeavePreviousSamplesUnchanged()
    {
        var token = TestContext.Current.CancellationToken;
        var previous = ConstantSamples();
        var before = previous.Values.Select(BitConverter.SingleToInt32Bits).ToArray();
        var calls = 0;
        var charged = 0;
        var failure = new InvalidDataException("Fixture rejects admitted work.");
        SceneGranny2AnimationSamples? published = null;
        Assert.Same(failure, Assert.Throws<InvalidDataException>(() => published = SceneGranny2AnimationSampling.Refine(
            previous,
            [.25f], chargeWork: count =>
            {
                charged += count;
                if (++calls == 2)
                {
                    throw failure;
                }
            }, cancellationToken: token)));
        Assert.True(charged > 0);
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(token);
        calls = 0;
        var canceled = Assert.Throws<OperationCanceledException>(() => published = SceneGranny2AnimationSampling.Refine(
            previous,
            [.25f], chargeWork: _ =>
            {
                if (++calls == 2)
                {
                    cancellation.Cancel();
                }
            }, cancellationToken: cancellation.Token));
        Assert.Equal(cancellation.Token, canceled.CancellationToken);
        Assert.Throws<OperationCanceledException>(() => published = SceneGranny2AnimationSampling.Refine(previous,
            [.25f], cancellationToken: cancellation.Token));
        Assert.Null(published);
        Assert.Equal(new float[] { 0, 2 }, previous.Times);
        Assert.Equal(before, previous.Values.Select(BitConverter.SingleToInt32Bits));
    }

    /// <summary>
    ///     Previous samples, replacement keys and caller buffers share one unchanged memory allowance even without a work
    ///     callback.
    /// </summary>
    /// <param name="withCallback">Whether the caller requests persistent accounting.</param>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void GrowingRefinementRefusesAtomically(bool withCallback)
    {
        var token = TestContext.Current.CancellationToken;
        var previous = ConstantSamples();
        var requested = Enumerable.Range(1, 2048).Select(static index => index / 2049f).ToArray();
        var charged = 0;
        Action<int>? charge = withCallback ? count => charged += count : null;
        SceneGranny2AnimationSamples? published = null;
        var failure = Assert.Throws<NotSupportedException>(() => published = SceneGranny2AnimationSampling.Refine(
            previous, requested,
            SceneGranny2AnimationSampling.MaximumWorkingBytes - 256L * 1024, charge, token));
        Assert.True(SceneBoundResourceFailure.IsResourceFailure(failure));
        Assert.Null(published);
        Assert.Equal(new float[] { 0, 2 }, previous.Times);
        if (withCallback)
        {
            Assert.True(charged > 0);
        }

        var retainedFailure = Assert.Throws<NotSupportedException>(() => SceneGranny2AnimationSampling.Refine(previous,
            [],
            SceneGranny2AnimationSampling.MaximumWorkingBytes, cancellationToken: token));
        Assert.True(SceneBoundResourceFailure.IsResourceFailure(retainedFailure));
    }

    /// <summary>Standalone refinement reserves its still-live previous sample arrays without relying on caller bookkeeping.</summary>
    [Fact]
    public void PreviousOwnedBuffersRemainInsideTheMemoryAdmission()
    {
        var token = TestContext.Current.CancellationToken;
        var seed = ConstantSamples();
        var keys = Enumerable.Range(1, 1024).Select(static index => index / 1025f).ToArray();
        var previous = SceneGranny2AnimationSampling.Prepare(seed.Clip, seed.Track, 2, keys, cancellationToken: token);
        var failure = Assert.Throws<NotSupportedException>(() => SceneGranny2AnimationSampling.Refine(previous, [],
            SceneGranny2AnimationSampling.MaximumWorkingBytes - 128L * 1024, cancellationToken: token));
        Assert.True(SceneBoundResourceFailure.IsResourceFailure(failure));
        Assert.Equal(keys.Length + seed.Times.Count, previous.Times.Count);
    }

    /// <summary>A native execution error reached only by a new key still refuses the complete replacement.</summary>
    [Fact]
    public void NewNativeExecutionFailuresPropagateWithoutPublication()
    {
        var token = TestContext.Current.CancellationToken;
        var raw = new SceneGranny2SrtCurve(SceneGrannySrt.Identity, null,
            new SceneGrannyCurve(1, 4, [0, 1], [0, 0, 0, 1, 0, 0, 0, -1]), null,
            SceneGranny2Precision.Pc53, SceneGranny2Precision.Pc53, token);
        var track = new SceneMatrixTrack(0, raw);
        var clip = new SceneAnimation("undefined interior", [], matrixTracks: [track]);
        var previous = SceneGranny2AnimationSampling.Prepare(clip, track, 1, cancellationToken: token);
        SceneGranny2AnimationSamples? published = null;
        Assert.Throws<ArithmeticException>(() => published = SceneGranny2AnimationSampling.Refine(previous,
            [.5f], cancellationToken: token));
        Assert.Null(published);
        Assert.Equal(new float[] { 0, 1 }, previous.Times);
    }

    /// <summary>Creates a tiny complete admitted native domain with endpoint samples only.</summary>
    /// <returns>Immutable samples suitable for independent refinement admission checks.</returns>
    private static SceneGranny2AnimationSamples ConstantSamples()
    {
        var token = TestContext.Current.CancellationToken;
        var raw = new SceneGranny2SrtCurve(SceneGrannySrt.Identity, null, null, null,
            SceneGranny2Precision.Pc53, SceneGranny2Precision.Pc53, token);
        var track = new SceneMatrixTrack(0, raw);
        var clip = new SceneAnimation("incremental constant", [], matrixTracks: [track]);
        return SceneGranny2AnimationSampling.Prepare(clip, track, 2, cancellationToken: token);
    }
}
