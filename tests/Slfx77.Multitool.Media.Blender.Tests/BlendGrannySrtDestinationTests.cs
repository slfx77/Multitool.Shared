// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;

namespace Slfx77.Multitool.Media.Blender.Tests;

/// <summary>
///     Checks actual emitted matrix controls and analytic destination certificates without a native sample-fit
///     oracle.
/// </summary>
public sealed class BlendGrannySrtDestinationTests
{
    /// <summary>Production lowering and its certificate expose identical buffers, finite runtime hulls and separate losses.</summary>
    [Fact]
    public void ActualLoweringUsesCertifiedBuffersAndPreservesAffineBorder()
    {
        var token = TestContext.Current.CancellationToken;
        var curve = Curve(new SceneGrannyCurve(1, 3, [0, 1], [0, 0, 0, 2, 0, 0]));
        var result = BlendGrannySrtDestinationCertificate.Analyze(curve, token);
        var emitted = BlendAnimationCurves.LowerNative(curve, token);
        Assert.Equal(result.Times, emitted.Times);
        Assert.Equal(result.Values, emitted.Values);
        Assert.Equal(result.SegmentInterpolations, emitted.SegmentInterpolations);
        Assert.Equal(SceneInterpolation.Linear, emitted.Interpolation);
        Assert.Equal(0, emitted.Ordinates.Count);
        Assert.InRange(result.SnapAbsoluteError, double.Epsilon, .001);
        Assert.True(result.CompleteAbsoluteLocalError >= result.SourceAbsoluteError + result.ClockAbsoluteError +
            result.ChordAbsoluteError + result.EvaluationAbsoluteError + result.SnapAbsoluteError);
        for (var lane = 3; lane < 16; lane += 4)
        {
            var expected = lane == 15 ? 1d : 0d;
            Assert.Equal(expected, result.SourceRuntimeLocalEnvelope.Components[lane].Low);
            Assert.Equal(expected, result.SourceRuntimeLocalEnvelope.Components[lane].High);
            Assert.Equal(expected, result.RuntimeLocalEnvelope.Components[lane].Low);
            Assert.Equal(expected, result.RuntimeLocalEnvelope.Components[lane].High);
        }

        foreach (var time in new[] { 0f, .125f, .5f, .875f, 1f })
        {
            var original = curve.MatrixTrack!.GrannySrt!.Sample(time, token).M41;
            Assert.InRange(original, result.SourceRuntimeLocalEnvelope.Components[12].Low,
                result.SourceRuntimeLocalEnvelope.Components[12].High);
            var value = NativeValue(result, time, 12);
            Assert.InRange(value, result.RuntimeLocalEnvelope.Components[12].Low,
                result.RuntimeLocalEnvelope.Components[12].High);
            Assert.InRange(Math.Abs(original - (double)value), 0, result.CompleteAbsoluteLocalError);
        }
    }

    /// <summary>An affine retimed cubic becomes the exact endpoint chord without invoking Blender's root solver.</summary>
    [Fact]
    public void AffineCubicProducesLinearValuesAndSeparateChordBound()
    {
        var token = TestContext.Current.CancellationToken;
        var values = Cubic(0, 1, 1, 1);
        var before = values.ToArray();
        var result = BlendGrannySrtDestinationCertificate.Prepare(Source(), [0, 1], values,
            SceneInterpolation.CubicSpline, null, 0, token);
        Assert.Equal(before, values);
        Assert.Equal(32, result.Values.Count);
        Assert.Equal(SceneInterpolation.Linear, Assert.Single(result.SegmentInterpolations));
        Assert.InRange(result.ChordAbsoluteError / result.Magnitude, 0, 1e-6);
        Assert.Equal(0, result.Values[12]);
        Assert.Equal(1, result.Values[28]);
        Assert.InRange(Math.Abs(NativeValue(result, .375f, 12) - .375), 0, result.EvaluationAbsoluteError);
    }

    /// <summary>
    ///     A bowed cubic outside the destination allowance refuses without changing source controls or relaxing the
    ///     source budget.
    /// </summary>
    [Fact]
    public void NonlinearCubicOutsideSeparateAllowanceRefusesAtomically()
    {
        var values = Cubic(0, 1, 4, -4);
        var original = values.ToArray();
        var error = Assert.Throws<NotSupportedException>(() => BlendGrannySrtDestinationCertificate.Prepare(Source(),
            [0, 1], values, SceneInterpolation.CubicSpline, null, 0, TestContext.Current.CancellationToken));
        Assert.Contains("destination chord allowance", error.Message, StringComparison.Ordinal);
        Assert.Equal(original, values);
        Assert.Equal(1e-6, SceneGranny1SrtComponentConversion.MaximumNormalizedComponentError);
    }

    /// <summary>Overlapping fuzzy key windows include every possible STEP jump rather than assuming the nearest key wins.</summary>
    [Fact]
    public void DenseStepClusterBoundsFullOverlappingVariation()
    {
        float[] times = [0, .000001f, .000002f, .000003f, .000004f];
        var values = Matrices([0, 10, -10, 20, 0]);
        var result = BlendGrannySrtDestinationCertificate.Prepare(Source(), times, values, SceneInterpolation.Step,
            null, 0, TestContext.Current.CancellationToken);
        Assert.True(result.MaximumPlaybackTimeErrorSeconds > .000003125);
        Assert.InRange(result.SnapAbsoluteError, 30, Math.BitIncrement(Math.BitIncrement(30d)));
        Assert.Equal(0, result.EvaluationAbsoluteError);
        Assert.All(result.SegmentInterpolations, mode => Assert.Equal(SceneInterpolation.Step, mode));
        Assert.True(result.RuntimeLocalEnvelope.Components[12].Low <= -10);
        Assert.True(result.RuntimeLocalEnvelope.Components[12].High >= 20);
    }

    /// <summary>Declared arithmetic bounds cover both allowed Float32 schedules at cancellation-sensitive magnitudes.</summary>
    /// <param name="left">Left stored value.</param>
    /// <param name="right">Right stored value.</param>
    /// <param name="duration">Exactly represented frame duration.</param>
    [Theory]
    [InlineData(-100000000f, 100000000f, 32f)]
    [InlineData(1e-30f, -2e-30f, .03125f)]
    [InlineData(-1e20f, 1e20f, 16384f)]
    public void OperationBoundCoversBothNativeLinearSchedules(float left, float right, float duration)
    {
        var bound = BlendGrannySrtDestinationArithmetic.Linear(left, right, duration);
        foreach (var fraction in new[] { .00001f, .125f, .49999f, .5f, .875f, .99999f })
        {
            var time = fraction * duration;
            var change = right - left;
            var productFirst = left + change * time / duration;
            var quotientFirst = left + change * (time / duration);
            var reference = left + ((double)right - left) * time / duration;
            Assert.InRange(Math.Abs(productFirst - reference), 0, bound);
            Assert.InRange(Math.Abs(quotientFirst - reference), 0, bound);
        }
    }

    /// <summary>A possibly flushed divisor and overflowing intermediate refuse before buffers are returned.</summary>
    [Fact]
    public void UnsafeArithmeticAndCanceledPreparationRefuse()
    {
        Assert.Throws<NotSupportedException>(() =>
            BlendGrannySrtDestinationArithmetic.Linear(0, 1, 32d * float.Epsilon));
        Assert.Throws<NotSupportedException>(() =>
            BlendGrannySrtDestinationArithmetic.Linear(1, 1, 32d * float.Epsilon));
        Assert.Throws<NotSupportedException>(() => BlendGrannySrtDestinationArithmetic.Linear(-float.MaxValue,
            float.MaxValue, 32));
        Assert.Throws<OperationCanceledException>(() => BlendGrannySrtDestinationCertificate.Prepare(Source(),
            [0, 1], Matrices([0, 1]), SceneInterpolation.Linear, null, 0, new CancellationToken(true)));
    }

    /// <summary>A subnormal selector span admits only native key loads and charges their complete value displacement.</summary>
    [Fact]
    public void SubnormalLinearSpanRetainsKeysAndChargesLookupLoss()
    {
        float[] times = [0, float.Epsilon];
        var values = Matrices([0, 1]);
        var result = BlendGrannySrtDestinationCertificate.Prepare(Source(), times, values,
            SceneInterpolation.Linear, null, 0, TestContext.Current.CancellationToken);
        Assert.Equal(times, result.Times);
        Assert.Equal(values, result.Values);
        Assert.Equal(SceneInterpolation.Linear, Assert.Single(result.SegmentInterpolations));
        Assert.True(BlendGrannySrtDestinationArithmetic.UsesOnlyKeyLoads(32d * float.Epsilon));
        Assert.False(BlendGrannySrtDestinationArithmetic.UsesOnlyKeyLoads(1e-4f));
        Assert.False(BlendGrannySrtDestinationArithmetic.UsesOnlyKeyLoads(double.NaN));
        Assert.Equal(0, result.EvaluationAbsoluteError);
        Assert.InRange(result.SnapAbsoluteError, 1, Math.BitIncrement(1d));
        Assert.True(double.IsFinite(result.CompleteAbsoluteLocalError));
        Assert.True(result.CompleteAbsoluteLocalError >= result.SnapAbsoluteError);
        Assert.True(result.RuntimeLocalEnvelope.Components[12].Low <= 0);
        Assert.True(result.RuntimeLocalEnvelope.Components[12].High >= 1);
    }

    /// <summary>Even direct STEP values include possible subnormal flushing while the affine border remains exact.</summary>
    [Fact]
    public void SubnormalStepValueRetainsExplicitFlushBound()
    {
        var result = BlendGrannySrtDestinationCertificate.Prepare(Source(), [0, 1],
            Matrices([float.Epsilon, float.Epsilon]),
            SceneInterpolation.Step, null, 0, TestContext.Current.CancellationToken);
        Assert.Equal(BlendGrannySrtDestinationArithmetic.MinimumNormal, result.EvaluationAbsoluteError);
        Assert.Equal(float.Epsilon, result.Values[12]);
        Assert.InRange(0d, result.RuntimeLocalEnvelope.Components[12].Low,
            result.RuntimeLocalEnvelope.Components[12].High);
        Assert.Equal(1, result.RuntimeLocalEnvelope.Components[15].Low);
        Assert.Equal(1, result.RuntimeLocalEnvelope.Components[15].High);
    }

    /// <summary>The native frame-quantization bound includes a playback tail extending beyond the last emitted key.</summary>
    [Fact]
    public void PlaybackTailRetainsFullFrameTimeBound()
    {
        var token = TestContext.Current.CancellationToken;
        var keysOnly = BlendGrannySrtDestinationCertificate.Prepare(Source(), [0, 1], Matrices([0, 1]),
            SceneInterpolation.Linear, null, 0, token);
        var tail = BlendGrannySrtDestinationCertificate.Prepare(Source(), [0, 1], Matrices([0, 1]),
            SceneInterpolation.Linear, null, 0, token, 1024);
        Assert.True(tail.MaximumPlaybackTimeErrorSeconds > keysOnly.MaximumPlaybackTimeErrorSeconds);
        Assert.True(tail.MaximumPlaybackTimeErrorSeconds >= 1024d / (1 << 24));
        Assert.Equal(keysOnly.Times, tail.Times);
        Assert.Equal(keysOnly.Values, tail.Values);
        Assert.True(tail.CompleteAbsoluteLocalError >= keysOnly.CompleteAbsoluteLocalError);
    }

    /// <summary>Widely separated positive Float32 times use a downward-enclosed slope divisor.</summary>
    [Fact]
    public void WidelySeparatedTimesRetainConservativeSlope()
    {
        var result = BlendGrannySrtDestinationCertificate.Prepare(Source(), [float.Epsilon, 16384], Matrices([0, 1]),
            SceneInterpolation.Linear, null, 0, TestContext.Current.CancellationToken);
        var simpleLowerBound = result.MaximumPlaybackTimeErrorSeconds / 16384;
        Assert.True(result.SnapAbsoluteError >= simpleLowerBound);
        Assert.True(double.IsFinite(result.CompleteAbsoluteLocalError));
    }

    /// <summary>A composed clock over an inclusive repeated selector charges the explicit STEP-to-chord bridge.</summary>
    [Fact]
    public void ClockedSelectorChargesPreparationAndPreservesSourceMetadata()
    {
        var token = TestContext.Current.CancellationToken;
        var inner = new SceneAnimationClock(1, 0, 0, 2, SceneAnimationCycle.Clamp);
        var outer = new SceneAnimationClock(1, 0, 0, 1.5f, SceneAnimationCycle.Clamp);
        var curve = Curve(new SceneGrannyCurve(0, 3, [0, 1, 1, 2],
            [1, 0, 0, 2, 0, 0, 3, 0, 0, 4, 0, 0]), inner, outer, 1.5f);
        var result = BlendGrannySrtDestinationCertificate.Analyze(curve, token);
        var source = result.Source;
        Assert.Contains(source.Segments, segment => segment.Interpolation == SceneInterpolation.Step);
        var preparation = BlendAnimationGrannySrtCurves.ClockBridgeError(source, token);
        Assert.True(preparation >= 2);
        Assert.True(result.ClockAbsoluteError >= preparation);
        Assert.True(result.CompleteAbsoluteLocalError >= result.ClockAbsoluteError + result.SourceAbsoluteError);
        var actual = BlendAnimationCurves.LowerNative(curve, token);
        Assert.Equal(result.Values, actual.Values);
        Assert.Equal(result.Times, actual.Times);
        Assert.Same(inner, curve.TrackClock);
        Assert.Same(outer, curve.ClipClock);
        Assert.Equal(new float[] { 0, 1, 1, 2 }, curve.MatrixTrack!.GrannySrt!.Translation!.Times);
        foreach (var time in new[] { .5f, MathF.BitDecrement(1), 1f, MathF.BitIncrement(1), 1.25f })
        {
            var native = NativeValue(result, time, 12);
            var sourceValue = curve.MatrixTrack.GrannySrt.Sample(inner.Map(outer.Map(time)), token).M41;
            Assert.InRange(Math.Abs(native - (double)sourceValue), 0, result.CompleteAbsoluteLocalError);
        }
    }

    /// <summary>Creates a real typed channel with unchanged source and independent controller identities.</summary>
    private static BlendAnimationCurve Curve(SceneGrannyCurve position, SceneAnimationClock? inner = null,
        SceneAnimationClock? outer = null, float duration = 1)
    {
        var source = new SceneGranny1SrtCurve(SceneGrannySrt.Identity, position, null,
            cancellationToken: TestContext.Current.CancellationToken);
        var clip = new SceneAnimation("source", [], matrixTracks: [new SceneMatrixTrack(0, source, inner)],
            durationSeconds: duration, clock: outer);
        return Assert.Single(BlendAnimationCurves.Enumerate(clip));
    }

    /// <summary>Obtains an independent source certificate for focused post-clock arithmetic fixtures.</summary>
    private static SceneGranny1SrtComponentConversionResult Source()
    {
        return BlendAnimationGrannySrtCurves.Source(Curve(new SceneGrannyCurve(0, 3, [0], [0, 0, 0])),
            TestContext.Current.CancellationToken);
    }

    /// <summary>Builds complete affine keys without relying on the production curve packing routine.</summary>
    private static float[] Matrices(IReadOnlyList<float> translations)
    {
        var result = new float[translations.Count * 16];
        for (var key = 0; key < translations.Count; key++)
        {
            result[key * 16] = result[key * 16 + 5] = result[key * 16 + 10] = result[key * 16 + 15] = 1;
            result[key * 16 + 12] = translations[key];
        }

        return result;
    }

    /// <summary>Builds two cubic matrix keys with one deliberately controlled translation lane.</summary>
    private static float[] Cubic(float left, float right, float outgoing, float incoming)
    {
        var result = new float[96];
        var matrices = Matrices([left, right]);
        Array.Copy(matrices, 0, result, 16, 16);
        Array.Copy(matrices, 16, result, 64, 16);
        result[44] = outgoing;
        result[60] = incoming;
        return result;
    }

    /// <summary>Evaluates stored LINEAR/STEP controls using Float32 native operations, independently of the certificate.</summary>
    private static float NativeValue(BlendGrannySrtDestinationResult result, float seconds, int lane)
    {
        var key = 0;
        while (key + 1 < result.Times.Count && seconds >= result.Times[key + 1])
        {
            key++;
        }

        var left = result.Values[key * 16 + lane];
        if (key + 1 == result.Times.Count || result.SegmentInterpolations[key] == SceneInterpolation.Step)
        {
            return left;
        }

        var frame = seconds * 32;
        var time = frame - result.Times[key] * 32;
        var duration = result.Times[key + 1] * 32 - result.Times[key] * 32;
        var change = result.Values[(key + 1) * 16 + lane] - left;
        return left + change * time / duration;
    }
}
