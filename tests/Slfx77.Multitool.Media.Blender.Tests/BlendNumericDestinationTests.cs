// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;

namespace Slfx77.Multitool.Media.Blender.Tests;

/// <summary>Checks shared scalar/vector native envelopes independently of source conversion or affine matrix constraints.</summary>
public sealed class BlendNumericDestinationTests
{
    private static readonly float[] UnitTimes = [0, 1];
    private static readonly float[] ScalarValues = [-1, 1];
    private static readonly float[] StepTimes = [0, 1, 2];
    private static readonly float[] StepValues = [0, 10, 20];
    private static readonly float[] ProbeValues = [0, 10, -20];
    private static readonly float[] DenseTimes = [0, .000001f, .000002f, .000003f, .000004f];
    private static readonly float[] DenseValues = [0, 10, -10, 20, 0];
    private static readonly float[] CubicValues = [0, 0, 100, 100, 1, 0];
    private static readonly float[] RepeatedTimes = [0, 0];
    private static readonly float[] NonfiniteValues = [float.NaN, 1];
    private static readonly float[] OverflowValues = [-float.MaxValue, float.MaxValue];
    private static readonly int[] InvalidWidths = [0, 17];

    /// <summary>Each lane encloses independent product-first and quotient-first Float32 native LINEAR evaluation.</summary>
    /// <param name="components">Scalar, translation, quaternion-shaped and full-width independent numeric controls.</param>
    [Theory]
    [InlineData(1)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(16)]
    public void NumericWindowsCoverIndependentNativeSchedules(int components)
    {
        var token = TestContext.Current.CancellationToken;
        var values = new float[components * 2];
        for (var lane = 0; lane < components; lane++)
        {
            values[lane] = -100000 * (lane + 1);
            values[components + lane] = 200000 * (lane + 1);
        }

        var result = BlendNumericDestinationCertificate.Prepare(UnitTimes, values, components,
            SceneInterpolation.Linear, null, token);
        var window = result.Enclose(.25f, .75f, token);
        Assert.Equal(components, result.Components);
        Assert.Equal(components, window.Count);
        Assert.Equal(components, result.NativeErrors.Count);
        Assert.True(result.EvaluationAbsoluteError > 0);
        Assert.True(result.SnapAbsoluteError > 0);
        for (var lane = 0; lane < components; lane++)
        {
            Assert.True(window[lane].Low > result.RuntimeEnvelope[lane].Low);
            Assert.True(window[lane].High < result.RuntimeEnvelope[lane].High);
            for (var index = 0; index <= 64; index++)
            {
                var frame = (.25f + index / 128f) * 32;
                var change = values[components + lane] - values[lane];
                var productFirst = values[lane] + change * frame / 32;
                var quotientFirst = values[lane] + change * (frame / 32);
                Contains(window[lane], productFirst);
                Contains(window[lane], quotientFirst);
            }
        }

        Assert.Equal(values, result.Values); // No quaternion normalization or matrix-border projection.
    }

    /// <summary>A scalar STEP retains dense fuzzy lookup reach and the full explicitly held playback tail.</summary>
    [Fact]
    public void ScalarStepIncludesFuzzyBoundariesAndHeldTail()
    {
        var token = TestContext.Current.CancellationToken;
        var result = BlendNumericDestinationCertificate.Prepare(StepTimes, StepValues, 1,
            SceneInterpolation.Step, null, token, 4);
        Assert.Equal(4, result.PlaybackDurationSeconds);
        // Blender 5.1.1 returns the stored key for a frame this close to frame 32; the held left value is unreachable.
        var edge = Assert.Single(result.Enclose(MathF.BitDecrement(1), MathF.BitDecrement(1), token));
        Assert.Equal(10, edge.Low);
        Assert.Equal(10, edge.High);
        var band = Assert.Single(result.Enclose(.9999969f, .9999969f, token));
        Contains(band, 0);
        Contains(band, 10);
        var held = Assert.Single(result.Enclose(.999996f, .999996f, token));
        Assert.Equal(0, held.Low);
        Assert.Equal(0, held.High);
        var spanning = Assert.Single(result.Enclose(.999996f, MathF.BitDecrement(1), token));
        Contains(spanning, 0);
        Contains(spanning, 10);
        Assert.True(result.SnapAbsoluteError >= 10);
        Assert.Equal(0, result.EvaluationAbsoluteError);
        var tail = Assert.Single(result.Enclose(3, 4, token));
        Assert.Equal(20, tail.Low);
        Assert.Equal(20, tail.High);
        var dense = BlendNumericDestinationCertificate.Prepare(DenseTimes, DenseValues, 1,
            SceneInterpolation.Step, null, token).Enclose(.000002f, .000002f, token);
        Contains(Assert.Single(dense), -10);
        Contains(Assert.Single(dense), 20);
    }

    /// <summary>
    ///     Instants follow the measured native fuzzy search: certain matches return stored keys and misses interpolate at
    ///     the frame.
    /// </summary>
    /// <remarks>
    ///     Expected values were evaluated by Blender 5.1.1 FCurve.evaluate at frames 32-2^-19 and 31.999889373779297
    ///     on LINEAR keys (0, 0), (32, 10), (64, -20).
    /// </remarks>
    [Fact]
    public void InstantWindowsFollowTheNativeFuzzyKeySearch()
    {
        var token = TestContext.Current.CancellationToken;
        var result =
            BlendNumericDestinationCertificate.Prepare(StepTimes, ProbeValues, 1, SceneInterpolation.Linear, null,
                token);
        var matched = Assert.Single(result.Enclose(MathF.BitDecrement(1), MathF.BitDecrement(1), token));
        Assert.Equal(10, matched.Low);
        Assert.Equal(10, matched.High);
        var missed = Assert.Single(result.Enclose(31.999889373779297f / 32, 31.999889373779297f / 32, token));
        Contains(missed, 9.99996566772461);
        Assert.True(missed.High < 10,
            $"A missed key must not admit the stored value: [{missed.Low:R}, {missed.High:R}].");
        var between = Assert.Single(result.Enclose(.5f, .5f, token));
        Contains(between, 5);
        Assert.True(between.High - between.Low < .0001,
            $"Frame rounding alone must not widen [{between.Low:R}, {between.High:R}].");
        var general = Assert.Single(result.Enclose(.5f, MathF.BitIncrement(.5f), token));
        Assert.True(general.High - general.Low > between.High - between.Low);
        Assert.True(BlendNumericDestinationCertificate.CertainKeySearchSeconds <
                    result.MaximumPlaybackTimeErrorSeconds);
        Assert.True(BlendNumericDestinationCertificate.FrameTimeError(result.PlaybackDurationSeconds) <
                    BlendNumericDestinationCertificate.CertainKeySearchSeconds);
    }

    /// <summary>Cubic loss describes the supplied curve separately; the returned runtime window encloses emitted chords.</summary>
    [Fact]
    public void CubicChordLossDoesNotWidenDestinationOrImplyOrdinaryCurveAcceptance()
    {
        var token = TestContext.Current.CancellationToken;
        var result = BlendNumericDestinationCertificate.Prepare(UnitTimes, CubicValues, 1,
            SceneInterpolation.CubicSpline, null, token);
        Assert.True(result.ChordAbsoluteError > 30);
        Assert.True(result.Magnitude > 30);
        Assert.Equal(SceneInterpolation.Linear, Assert.Single(result.SegmentInterpolations));
        Assert.Equal(0, result.Values[0]);
        Assert.Equal(1, result.Values[1]);
        var chord = Assert.Single(result.Enclose(.25f, .25f, token));
        Contains(chord, .25);
        Assert.True(chord.High - chord.Low < .001);
        Assert.Equal(100, CubicValues[2]);
    }

    /// <summary>Owned controls preserve signed zero, mixed segment policies and subnormal loads after callers mutate inputs.</summary>
    [Fact]
    public void OwnedVectorControlsPreserveBitsAndFlushBounds()
    {
        var token = TestContext.Current.CancellationToken;
        float[] times = [0, 1, 2];
        float[] values = [-0f, float.Epsilon, 1, 2, float.Epsilon, 3, 4, float.Epsilon, 5];
        values[0] = BitConverter.Int32BitsToSingle(int.MinValue);
        SceneInterpolation[] segments = [SceneInterpolation.Step, SceneInterpolation.Linear];
        var result = BlendNumericDestinationCertificate.Prepare(times, values, 3, SceneInterpolation.Linear,
            segments, token);
        times[1] = 9;
        values[0] = 9;
        segments[0] = SceneInterpolation.Linear;
        Assert.Equal(1, result.Times[1]);
        Assert.Equal(int.MinValue, BitConverter.SingleToInt32Bits(result.Values[0]));
        Assert.Equal(SceneInterpolation.Step, result.SegmentInterpolations[0]);
        Assert.True(result.NativeErrors[1] >= BlendGrannySrtDestinationArithmetic.MinimumNormal);
        var stored = result.Enclose(.5f, .5f, token)[1];
        Contains(stored, 0);
        Contains(stored, float.Epsilon);
        var mutable = Assert.IsAssignableFrom<IList<float>>(result.Values);
        Assert.Throws<NotSupportedException>(() => mutable[0] = 7);
    }

    /// <summary>Sixteen numeric lanes have no implicit affine policy; only the wrapper validates and preserves that policy.</summary>
    [Fact]
    public void MatrixWrapperPreservesSharedBoundsAndExactStructuralLanes()
    {
        var token = TestContext.Current.CancellationToken;
        var values = new float[32];
        for (var key = 0; key < 2; key++)
        {
            values[key * 16] = values[key * 16 + 5] = values[key * 16 + 10] = values[key * 16 + 15] = 1;
            values[key * 16 + 12] = key * 10;
        }

        var numeric =
            BlendNumericDestinationCertificate.Prepare(UnitTimes, values, 16, SceneInterpolation.Linear, null, token);
        var matrix =
            BlendMatrixDestinationCertificate.Prepare(UnitTimes, values, SceneInterpolation.Linear, null, token);
        var numericWindow = numeric.Enclose(.25f, .75f, token);
        var matrixWindow = matrix.Enclose(.25f, .75f, token);
        Assert.Equal(numeric.NativeErrors, matrix.NativeErrors);
        Assert.Equal(numeric.SnapAbsoluteError, matrix.SnapAbsoluteError);
        Assert.Equal(numeric.MaximumPlaybackTimeErrorSeconds, matrix.MaximumPlaybackTimeErrorSeconds);
        for (var lane = 0; lane < 16; lane++)
        {
            if ((lane & 3) == 3)
            {
                Assert.Equal(lane == 15 ? 1 : 0, matrix.RuntimeLocalEnvelope.Components[lane].Low);
                Assert.Equal(lane == 15 ? 1 : 0, matrix.RuntimeLocalEnvelope.Components[lane].High);
                Assert.Equal(lane == 15 ? 1 : 0, matrixWindow.Components[lane].Low);
                Assert.Equal(lane == 15 ? 1 : 0, matrixWindow.Components[lane].High);
                continue;
            }

            Assert.Equal(numeric.RuntimeEnvelope[lane].Low, matrix.RuntimeLocalEnvelope.Components[lane].Low);
            Assert.Equal(numeric.RuntimeEnvelope[lane].High, matrix.RuntimeLocalEnvelope.Components[lane].High);
            Assert.Equal(numericWindow[lane].Low, matrixWindow.Components[lane].Low);
            Assert.Equal(numericWindow[lane].High, matrixWindow.Components[lane].High);
        }

        var cubic = new float[96];
        Array.Copy(values, 0, cubic, 16, 16);
        Array.Copy(values, 16, cubic, 64, 16);
        cubic[35] = .125f; // Active outgoing derivative on M14.
        Assert.Throws<NotSupportedException>(() => BlendMatrixDestinationCertificate.Prepare(UnitTimes, cubic,
            SceneInterpolation.CubicSpline, null, token));
        values[3] = .25f;
        var unrestricted = BlendNumericDestinationCertificate.Prepare(UnitTimes, values, 16,
            SceneInterpolation.Linear, null, token);
        Assert.Equal(.25f, unrestricted.Values[3]);
        Assert.Throws<NotSupportedException>(() => BlendMatrixDestinationCertificate.Prepare(UnitTimes, values,
            SceneInterpolation.Linear, null, token));
    }

    /// <summary>Width, shape, finite arithmetic, complete duration and cancellation are checked before publication.</summary>
    [Fact]
    public void InvalidAndCanceledInputsPublishNoNumericResult()
    {
        var token = TestContext.Current.CancellationToken;
        foreach (var components in InvalidWidths)
        {
            Assert.Throws<NotSupportedException>(() => BlendNumericDestinationCertificate.Prepare(UnitTimes,
                ScalarValues, components, SceneInterpolation.Linear, null, token));
        }

        Assert.Throws<NotSupportedException>(() => BlendNumericDestinationCertificate.Prepare(UnitTimes,
            ScalarValues, 3, SceneInterpolation.Linear, null, token));
        Assert.Throws<NotSupportedException>(() => BlendNumericDestinationCertificate.Prepare(RepeatedTimes,
            ScalarValues, 1, SceneInterpolation.Linear, null, token));
        Assert.Throws<NotSupportedException>(() => BlendNumericDestinationCertificate.Prepare(UnitTimes,
            NonfiniteValues, 1, SceneInterpolation.Linear, null, token));
        Assert.Throws<NotSupportedException>(() => BlendNumericDestinationCertificate.Prepare(UnitTimes,
            OverflowValues, 1, SceneInterpolation.Linear, null, token));
        Assert.Throws<NotSupportedException>(() => BlendNumericDestinationCertificate.Prepare(UnitTimes,
            ScalarValues, 1, SceneInterpolation.Linear, null, token, .5f));
        var canceled = new CancellationToken(true);
        Assert.Throws<OperationCanceledException>(() => BlendNumericDestinationCertificate.Prepare(UnitTimes,
            ScalarValues, 1, SceneInterpolation.Linear, null, canceled));
        var result = BlendNumericDestinationCertificate.Prepare(UnitTimes, ScalarValues, 1,
            SceneInterpolation.Linear, null, token);
        Assert.Throws<OperationCanceledException>(() => result.Enclose(0, 1, canceled));
        Assert.Throws<ArgumentOutOfRangeException>(() => result.Enclose(-1, 1, token));
        Assert.Throws<ArgumentOutOfRangeException>(() => result.Enclose(0, 2, token));
    }

    /// <summary>Checks one independently obtained value against both inclusive interval endpoints.</summary>
    private static void Contains(SceneClockInterval interval, double value)
    {
        Assert.InRange(value, interval.Low, interval.High);
    }
}
