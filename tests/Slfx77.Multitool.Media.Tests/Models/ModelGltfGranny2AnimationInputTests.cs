// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Media.Models;
using Xunit;

namespace Slfx77.Multitool.Media.Tests.Models;

/// <summary>Checks candidate key admission and exact native samples without claiming a source-conversion certificate.</summary>
public sealed class ModelGltfGranny2AnimationInputTests
{
    private static readonly float[] ZeroToOneWindow = [0, 1];
    private static readonly float[] ZeroToTwoWindow = [0, 2];
    private static readonly float[] TwoSecondRefinement = [2];
    private static readonly float[] HalfSecondRefinement = [.5f];
    private static readonly float[] DuplicateZeroRefinements = [0, 0];

    /// <summary>Repeated selectors keep both Float32 sides, and native nonunit rotation survives sample ownership.</summary>
    /// <param name="precision">The retained native sampling and matrix precision.</param>
    [Theory]
    [InlineData(SceneGranny2Precision.Pc24)]
    [InlineData(SceneGranny2Precision.Pc53)]
    public void RepeatedSelectorsAndRefinementsRetainExactNativeSamples(SceneGranny2Precision precision)
    {
        var token = TestContext.Current.CancellationToken;
        var translation = new SceneGrannyCurve(0, 3, [0, 1, 1, 2, 3],
            [0, 0, 0, 1, 0, 0, 3, 0, 0, 4, 0, 0, 5, 0, 0]);
        var rotation = new SceneGrannyCurve(0, 4, [0], [0, 0, .95f, 0]);
        var raw = Source(translation, rotation, precision);
        var track = new SceneMatrixTrack(0, raw);
        var clip = new SceneAnimation("repeated", [], matrixTracks: [track], durationSeconds: 3);
        float[] refinements = [2.5f, .5f, .5f, 0, 3];
        var input = ModelGltfGranny2AnimationInput.Prepare(clip, track, refinements, token);
        float[] expected = [0, .5f, 1, MathF.BitIncrement(1), 2, MathF.BitIncrement(2), 2.5f, 3];
        Assert.Equal(expected, input.Times);
        refinements[0] = -100;
        Assert.Equal(expected, input.Times);
        Assert.Same(translation, raw.Translation);
        Assert.Same(rotation, raw.Rotation);
        Assert.Equal(.95f, rotation.ControlPoints[2]);
        // Native pose normalization captures Z bits 1065352874 for a sole .95f lane in either mode.
        Assert.Equal(1065352874, BitConverter.SingleToInt32Bits(raw.SampleFrame(.5, token).Transform.Rotation.Z));
        Assert.NotEqual(-1f, input.Values[0]);
        AssertSamples(input, clip, track);
    }

    /// <summary>Refining native candidates preserves old key bits and matches a fresh pass over repeated selectors.</summary>
    [Theory]
    [InlineData(SceneGranny2Precision.Pc24)]
    [InlineData(SceneGranny2Precision.Pc53)]
    public void IncrementalNativeChordsMatchFreshSampling(SceneGranny2Precision precision)
    {
        var token = TestContext.Current.CancellationToken;
        var translation = new SceneGrannyCurve(0, 3, [0, 1, 1, 2],
            [0, 0, 0, 1, 0, 0, 3, 0, 0, 4, 0, 0]);
        var track = new SceneMatrixTrack(0, Source(translation, null, precision));
        var clip = new SceneAnimation("idle", [], matrixTracks: [track], durationSeconds: 2);
        var initial = ModelGltfGranny2AnimationInput.Prepare(clip, track, null, token);
        var owner = Assert.IsType<Slfx77.Multitool.Core.Models.Export.SceneGranny2AnimationSamples>(initial.NativeSamples);
        Assert.Same(owner.Times, initial.Times);
        Assert.Same(owner.Values, initial.Values);
        var union = initial.Times.Append(.25f).Append(1.5f).Distinct().Order().ToArray();
        var fresh = ModelGltfGranny2AnimationInput.Prepare(clip, track, union, token);
        var refined = ModelGltfGranny2AnimationInput.Refine(clip, track, initial, union, owner.RetainedBytes, null, token);

        Assert.Equal(fresh.Times, refined.Times);
        Assert.Equal(fresh.Values.Select(BitConverter.SingleToInt32Bits), refined.Values.Select(BitConverter.SingleToInt32Bits));
        Assert.DoesNotContain(.25f, initial.Times);
        Assert.Same(clip, refined.NativeSamples!.Clip);
    }

    /// <summary>Missing channels supply identity defaults and retained presence bits, independent of nonidentity bind values.</summary>
    /// <param name="components">The authored native dispatch components.</param>
    [Theory]
    [InlineData(SceneGranny2TransformComponents.None)]
    [InlineData(SceneGranny2TransformComponents.Translation)]
    [InlineData(SceneGranny2TransformComponents.ScaleShear)]
    public void PartialAndEmptyTracksUseNativeFlags(SceneGranny2TransformComponents components)
    {
        var bind = new SceneGrannySrt(new Vector3(9, 8, 7), new Quaternion(.1f, 0, 0, .9f),
            Matrix4x4.CreateScale(4));
        var translation = components == SceneGranny2TransformComponents.Translation
            ? new SceneGrannyCurve(0, 3, [-9], [0, 2, 3])
            : null;
        SceneGrannyCurve[]? rows = components == SceneGranny2TransformComponents.ScaleShear
            ?
            [
                new SceneGrannyCurve(0, 3, [-9], [2, .25f, 0]), new SceneGrannyCurve(0, 3, [-9], [0, 3, 0]),
                new SceneGrannyCurve(0, 3, [-9], [0, 0, -1])
            ]
            : null;
        var raw = new SceneGranny2SrtCurve(bind, translation, null, rows,
            SceneGranny2Precision.Pc53, SceneGranny2Precision.Pc24, TestContext.Current.CancellationToken);
        var track = new SceneMatrixTrack(0, raw);
        var clip = new SceneAnimation("partial", [], matrixTracks: [track], durationSeconds: 2);
        var input = ModelGltfGranny2AnimationInput.Prepare(clip, track, null, TestContext.Current.CancellationToken);
        Assert.Equal(ZeroToTwoWindow, input.Times);
        Assert.Equal(components, raw.Components);
        Assert.Equal(0, input.Values[12]);
        Assert.Equal(components == SceneGranny2TransformComponents.Translation ? 2 : 0, input.Values[13]);
        Assert.Equal(components == SceneGranny2TransformComponents.ScaleShear ? 2 : 1, input.Values[0]);
        AssertSamples(input, clip, track);
    }

    /// <summary>The track consumes the rounded clip-clock value, preserving plateaus lost by algebraically folded clocks.</summary>
    [Fact]
    public void NestedRoundedClocksPreservePlateauBoundaries()
    {
        var raw = Source(new SceneGrannyCurve(0, 3, [0, 1, 2, 3, 4],
            [0, 0, 0, 1, 0, 0, 2, 0, 0, 3, 0, 0, 4, 0, 0]));
        var clipClock = new SceneAnimationClock(1, 16777216, 16777216, 16777220, SceneAnimationCycle.Clamp);
        var trackClock = new SceneAnimationClock(1, -16777216, 0, 4, SceneAnimationCycle.Clamp);
        var track = new SceneMatrixTrack(0, raw, trackClock);
        var clip = new SceneAnimation("rounded", [], matrixTracks: [track], clock: clipClock);
        var input = ModelGltfGranny2AnimationInput.Prepare(clip, track, TwoSecondRefinement,
            TestContext.Current.CancellationToken);
        float[] expected = [0, 1, MathF.BitIncrement(1), 2, MathF.BitDecrement(3), 3, 4];
        Assert.Equal(expected, input.Times);
        Assert.Equal(0, trackClock.Map(clipClock.Map(1)));
        Assert.Equal(2, trackClock.Map(clipClock.Map(MathF.BitIncrement(1))));
        Assert.Equal(4, trackClock.Map(clipClock.Map(3)));
        AssertSamples(input, clip, track);
    }

    /// <summary>Wrapped and reversed track clocks retain their complete existing playback window and terminal instant.</summary>
    /// <param name="cycle">The authored repeating policy.</param>
    /// <param name="frequency">The playback direction.</param>
    /// <param name="stop">The complete shared window for this clock.</param>
    [Theory]
    [InlineData(SceneAnimationCycle.Loop, -1, 2)]
    [InlineData(SceneAnimationCycle.Reverse, 1, 4)]
    [InlineData(SceneAnimationCycle.Reverse, -1, 4)]
    public void TrackCyclesKeepTerminalSamples(SceneAnimationCycle cycle, float frequency, float stop)
    {
        var raw = Source(new SceneGrannyCurve(1, 3, [0, 1, 2], [0, 0, 0, 1, .5f, 0, 2, 0, 0]));
        var clock = new SceneAnimationClock(frequency, 0, 0, 2, cycle);
        var track = new SceneMatrixTrack(0, raw, clock);
        var clip = new SceneAnimation("cycle", [], matrixTracks: [track]);
        var input = ModelGltfGranny2AnimationInput.Prepare(clip, track, HalfSecondRefinement,
            TestContext.Current.CancellationToken);
        Assert.Equal(0, input.Times[0]);
        Assert.Equal(stop, input.Times[^1]);
        Assert.Equal(0, clock.Map(stop));
        Assert.True(input.Times.Count > 3);
        AssertSamples(input, clip, track);
    }

    /// <summary>Authored shorter windows remain explicit; incompatible full inferred domains cannot silently shorten or hold.</summary>
    [Fact]
    public void IncompatibleChannelDomainsRequireAnExplicitAdmissibleWindow()
    {
        var token = TestContext.Current.CancellationToken;
        var raw = Source(new SceneGrannyCurve(1, 3, [0, 1, 2], [0, 0, 0, 1, 0, 0, 2, 0, 0]),
            new SceneGrannyCurve(0, 4, [0, 1], [0, 0, 0, 1, 0, 0, 0, 1]));
        var track = new SceneMatrixTrack(0, raw);
        var inferred = new SceneAnimation("inferred", [], matrixTracks: [track]);
        var error = Assert.Throws<NotSupportedException>(() =>
            ModelGltfGranny2AnimationInput.Prepare(inferred, track, null, token));
        Assert.IsType<ArgumentOutOfRangeException>(error.InnerException);
        var authored = new SceneAnimation("authored", [], matrixTracks: [track], durationSeconds: 1);
        var input = ModelGltfGranny2AnimationInput.Prepare(authored, track, null, token);
        Assert.Equal(ZeroToOneWindow, input.Times);
        AssertSamples(input, authored, track);
        var longer = new SceneAnimation("longer", [], matrixTracks: [track], durationSeconds: 3);
        Assert.Throws<NotSupportedException>(() => ModelGltfGranny2AnimationInput.Prepare(longer, track, null, token));
        var clockedTrack = new SceneMatrixTrack(0, raw, new SceneAnimationClock(1, 0, 0, 1, SceneAnimationCycle.Clamp));
        var conflicting = new SceneAnimation("conflicting", [], matrixTracks: [clockedTrack], durationSeconds: 1);
        Assert.Throws<NotSupportedException>(() =>
            ModelGltfGranny2AnimationInput.Prepare(conflicting, clockedTrack, null, token));
    }

    /// <summary>Absent and signed-knot singleton channels have an exact zero inferred window without invented duration.</summary>
    /// <param name="singleton">Whether a source singleton is present instead of all channels being absent.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ConstantSourcesRetainTheZeroLengthInferredWindow(bool singleton)
    {
        var raw = Source(singleton ? new SceneGrannyCurve(0, 3, [-9], [1, 2, 3]) : null);
        var track = new SceneMatrixTrack(0, raw);
        var clip = new SceneAnimation("constant", [], matrixTracks: [track]);
        var input = ModelGltfGranny2AnimationInput.Prepare(clip, track, DuplicateZeroRefinements,
            TestContext.Current.CancellationToken);
        Assert.Equal(0, Assert.Single(input.Times));
        Assert.Empty(input.Segments);
        AssertSamples(input, clip, track);
    }

    /// <summary>
    ///     Every caller refinement is checked even when duplicates would coalesce; sign-bit-set output zero stays
    ///     unsupported.
    /// </summary>
    [Fact]
    public void InvalidRefinementsAndUnreachableStartsRefuseTheWholeCandidate()
    {
        var token = TestContext.Current.CancellationToken;
        var track = new SceneMatrixTrack(0, Source());
        var clip = new SceneAnimation("refinements", [], matrixTracks: [track], durationSeconds: 2);
        var negativeZero = BitConverter.Int32BitsToSingle(int.MinValue);
        foreach (var invalid in new[]
                     { float.NaN, float.PositiveInfinity, float.NegativeInfinity, -1, negativeZero, 3 })
        {
            Assert.Throws<ArgumentOutOfRangeException>(() =>
                ModelGltfGranny2AnimationInput.Prepare(clip, track, [0, invalid, 0], token));
        }

        var negativeWindow =
            new SceneAnimation("negative zero", [], matrixTracks: [track], durationSeconds: negativeZero);
        Assert.Throws<NotSupportedException>(() =>
            ModelGltfGranny2AnimationInput.Prepare(negativeWindow, track, null, token));
        var lateTrack = new SceneMatrixTrack(0, Source(new SceneGrannyCurve(1, 3, [1, 2], [1, 0, 0, 2, 0, 0])));
        var late = new SceneAnimation("late", [], matrixTracks: [lateTrack]);
        Assert.Throws<NotSupportedException>(() =>
            ModelGltfGranny2AnimationInput.Prepare(late, lateTrack, null, token));
    }

    /// <summary>Source identity, visit limits, native arithmetic failure and cancellation all precede candidate publication.</summary>
    [Fact]
    public void InvalidSourcesBudgetsAndCancellationDoNotPublish()
    {
        var token = TestContext.Current.CancellationToken;
        var track = new SceneMatrixTrack(0, Source());
        var clip = new SceneAnimation("validation", [], matrixTracks: [track], durationSeconds: 2);
        var ordinary = new SceneMatrixTrack(0, [0], [Matrix4x4.Identity], SceneMatrixInterpolation.LinearClamped);
        Assert.Throws<ArgumentException>(() => ModelGltfGranny2AnimationInput.Prepare(clip, ordinary, null, token));
        Assert.Throws<ArgumentException>(() =>
            ModelGltfGranny2AnimationInput.Prepare(clip, new SceneMatrixTrack(0, track.Granny2Srt!), null, token));
        Assert.Throws<ArgumentNullException>(() => ModelGltfGranny2AnimationInput.Prepare(null!, track, null, token));
        Assert.Throws<ArgumentNullException>(() => ModelGltfGranny2AnimationInput.Prepare(clip, null!, null, token));
        var excessive = new float[ModelGltfAnimatedAffineConversion.MaximumKeys + 1];
        Assert.Throws<NotSupportedException>(() =>
            ModelGltfGranny2AnimationInput.Prepare(clip, track, excessive, token));
        var fullUnion = new float[ModelGltfAnimatedAffineConversion.MaximumKeys];
        for (var index = 0; index < fullUnion.Length; index++)
        {
            fullUnion[index] = (index + 1) / 32769f;
        }

        Assert.Throws<NotSupportedException>(() =>
            ModelGltfGranny2AnimationInput.Prepare(clip, track, fullUnion, token));
        var zeroTrack = new SceneMatrixTrack(0, Source(rotation: new SceneGrannyCurve(0, 4, [0], [0, 0, 0, 0])));
        var zero = new SceneAnimation("zero norm", [], matrixTracks: [zeroTrack], durationSeconds: 1);
        Assert.Throws<ArithmeticException>(() => ModelGltfGranny2AnimationInput.Prepare(zero, zeroTrack, null, token));
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        var canceled = Assert.Throws<OperationCanceledException>(() =>
            ModelGltfGranny2AnimationInput.Prepare(clip, track, null, cancellation.Token));
        Assert.Equal(cancellation.Token, canceled.CancellationToken);
    }

    /// <summary>Builds immutable native channels with the same explicit binding and sampling precision.</summary>
    /// <param name="translation">Optional unchanged numeric source controls.</param>
    /// <param name="rotation">Optional unchanged raw quaternion source controls.</param>
    /// <param name="precision">Native binding, sampling and matrix arithmetic policy.</param>
    /// <returns>A qualified native SRT source; no conversion is performed.</returns>
    private static SceneGranny2SrtCurve Source(SceneGrannyCurve? translation = null, SceneGrannyCurve? rotation = null,
        SceneGranny2Precision precision = SceneGranny2Precision.Pc53)
    {
        return new SceneGranny2SrtCurve(SceneGrannySrt.Identity,
            translation, rotation, null, precision, precision, TestContext.Current.CancellationToken);
    }

    /// <summary>Compares stored candidate bits against explicitly nested native clocks and native world dispatch at identity.</summary>
    /// <param name="input">The prepared output chord candidate.</param>
    /// <param name="clip">The unchanged original clip supplying the outer clock.</param>
    /// <param name="track">The unchanged raw source and its inner clock.</param>
    private static void AssertSamples(ModelGltfAnimatedAffineInput input, SceneAnimation clip, SceneMatrixTrack track)
    {
        Assert.Same(track, input.CandidateSource);
        Assert.Equal(ModelGltfAnimatedAffineOrigin.Granny2Candidate, input.Origin);
        Assert.False(input.HasSourceEvidence);
        Assert.Null(input.GrannySource);
        Assert.Null(input.OrdinaryMatrix);
        Assert.Equal(input.Times.Count * 16, input.Values.Count);
        for (var key = 0; key < input.Times.Count; key++)
        {
            var seconds = input.Times[key];
            var clipSeconds = clip.Clock?.Map(seconds) ?? seconds;
            var mapped = track.Clock?.Map(clipSeconds) ?? clipSeconds;
            var expected = track.Granny2Srt!.SampleFrame(mapped, TestContext.Current.CancellationToken)
                .ComposeWorld(Matrix4x4.Identity, TestContext.Current.CancellationToken);
            for (var lane = 0; lane < 16; lane++)
            {
                Assert.Equal(BitConverter.SingleToInt32Bits(expected[lane / 4, lane % 4]),
                    BitConverter.SingleToInt32Bits(input.Values[key * 16 + lane]));
            }

            if (key > 0)
            {
                Assert.True(seconds > input.Times[key - 1]);
            }
        }

        foreach (var segment in input.Segments)
        {
            Assert.Equal(SceneInterpolation.Linear, segment.Interpolation);
            Assert.False(segment.HasSourceEvidence);
            Assert.Equal(-1, segment.SourceSegmentIndex);
        }
    }
}
