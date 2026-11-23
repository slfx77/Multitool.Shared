// SPDX-License-Identifier: 0BSD

using System.Collections;
using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks certified component curves against the actual ordinary source quaternion sampler.</summary>
public sealed class SceneQuaternionComponentConversionTests
{
    /// <summary>Near-half-turn rotations and accepted nonunit amplitudes retain the original source timing.</summary>
    /// <param name="nonunit">Whether the endpoint magnitudes differ by four.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void LinearSubdivisionMatchesActualSlerpWithoutDiscardingAmplitude(bool nonunit)
    {
        float[] times = [.25f, 3.75f];
        float[] values = nonunit ? [0, 0, 0, .5f, 2, 0, 0, 0] : [0, 0, 0, 1, 1, 0, 0, 0];
        var saved = values.ToArray();
        var result = SceneQuaternionComponentConversion.Lower(times, values, SceneInterpolation.Linear,
            TestContext.Current.CancellationToken);
        Assert.Equal(SceneInterpolation.Linear, result.Interpolation);
        Assert.InRange(result.Times.Length, 3, SceneQuaternionComponentConversion.MaximumKeys);
        Assert.Equal(times[0], result.Times[0]);
        Assert.Equal(times[^1], result.Times[^1]);
        Assert.Equal(values[..4], result.Values[..4]);
        Assert.Equal(values[^4..], result.Values[^4..]);
        Assert.Equal(saved, values);
        Assert.NotSame(times, result.Times);
        Assert.NotSame(values, result.Values);
        Compare(times, values, SceneInterpolation.Linear, result);
        if (nonunit)
        {
            var original = Source(times, values, SceneInterpolation.Linear, 2);
            var normalizedFirst = Quaternion.Identity;
            var normalizedLast = new Quaternion(1, 0, 0, 0);
            Assert.True(Angle(original, Quaternion.Slerp(normalizedFirst, normalizedLast, .5f)) > 30,
                "This fixture must distinguish authored-amplitude Slerp from normalized-endpoint Slerp.");
        }
    }

    /// <summary>Original STEP boundaries and signs survive safe normalization, including extreme finite magnitudes.</summary>
    [Fact]
    public void StepPreservesBoundariesSignsAndExtremeFiniteValues()
    {
        float[] times = [0, .125f, 2];
        float[] values = [float.Epsilon, 0, 0, 0, -float.MaxValue, 0, 0, 0, 0, 0, 0, float.MaxValue];
        var result = SceneQuaternionComponentConversion.Lower(times, values, SceneInterpolation.Step,
            TestContext.Current.CancellationToken);
        Assert.Equal(times, result.Times);
        Assert.Equal(new float[] { 1, 0, 0, 0, -1, 0, 0, 0, 0, 0, 0, 1 }, result.Values);
        Assert.Equal(SceneInterpolation.Step, result.Interpolation);
        Compare(times, values, SceneInterpolation.Step, result);
        Assert.True(Angle(Component(result, MathF.BitDecrement(.125f)), Component(result, .125f)) < .0001);
        Assert.True(Angle(Component(result, MathF.BitDecrement(2)), Component(result, 2)) > 179);
    }

    /// <summary>A singleton is held, accepts nonunit components and never invents an interpolation interval.</summary>
    [Fact]
    public void SingletonLinearBecomesNormalizedStep()
    {
        var result = SceneQuaternionComponentConversion.Lower([17], [2, -3, 4, -5], SceneInterpolation.Linear,
            TestContext.Current.CancellationToken);
        Assert.Equal(SceneInterpolation.Step, result.Interpolation);
        Assert.Equal(new float[] { 17 }, result.Times);
        Assert.InRange(Angle(new Quaternion(2, -3, 4, -5), Component(result, 0)), 0, .0001);
        Assert.True(result.Values[0] > 0 && result.Values[1] < 0 && result.Values[2] > 0 && result.Values[3] < 0);
    }

    /// <summary>Antipodal representations never interpolate through zero, and subsequent spans keep their source direction.</summary>
    [Fact]
    public void AntipodalKeysAndSubsequentNegativeDotUseContinuousEquivalentSigns()
    {
        float[] times = [0, .25f, 1, 4];
        var nearHalfTurn = Quaternion.CreateFromAxisAngle(Vector3.Normalize(new Vector3(1, 2, -3)), MathF.PI - .0001f);
        float[] values =
        [
            0, 0, 0, 1, 0, 0, 0, -1,
            nearHalfTurn.X, nearHalfTurn.Y, nearHalfTurn.Z, nearHalfTurn.W, 0, 0, 0, -1
        ];
        var result = SceneQuaternionComponentConversion.Lower(times, values, SceneInterpolation.Linear,
            TestContext.Current.CancellationToken);
        Assert.Equal(new float[] { 0, 0, 0, 1 }, result.Values[..4]);
        var antipodal = Array.IndexOf(result.Times, .25f) * 4;
        Assert.True(antipodal >= 4);
        Assert.Equal(1, result.Values[antipodal + 3]);
        Compare(times, values, SceneInterpolation.Linear, result);
    }

    /// <summary>An exact orthogonal tie after an antipodal sign change retains the authored source arc.</summary>
    [Fact]
    public void ZeroDotTieUsesAuthoredPairBeforeRunningSign()
    {
        float[] times = [0, 1, 2];
        float[] values = [0, 0, 0, -1, 0, 0, 0, 1, 1, 0, 0, 0];
        var result = SceneQuaternionComponentConversion.Lower(times, values, SceneInterpolation.Linear,
            TestContext.Current.CancellationToken);
        Assert.Equal(-1, result.Values[^4]);
        var expected = Source(times, values, SceneInterpolation.Linear, 1.5f);
        Assert.InRange(Angle(expected, Component(result, 1.5f)), 0, .1);
        Compare(times, values, SceneInterpolation.Linear, result);
    }

    /// <summary>Subdivision samples actual Float32 times across tiny, unequal and very large representable intervals.</summary>
    [Fact]
    public void UnequalAndLargeTimeIntervalsPreserveSourceSampling()
    {
        float[] times = [0, 1e-20f, 65536, float.MaxValue];
        float[] values = [0, 0, 0, 1, 1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1, 0];
        var result = SceneQuaternionComponentConversion.Lower(times, values, SceneInterpolation.Linear,
            TestContext.Current.CancellationToken);
        Assert.All(times, time => Assert.Contains(time, result.Times));
        Assert.True(result.Times.Zip(result.Times.Skip(1)).All(pair => pair.First < pair.Second));
        Compare(times, values, SceneInterpolation.Linear, result);
    }

    /// <summary>A large-origin interval with no representable midpoint cannot hide an uncertified angular deviation.</summary>
    [Fact]
    public void InsufficientFloatTimeResolutionIsExplicitlyRefused()
    {
        var start = 1e30f;
        var error = Assert.Throws<NotSupportedException>(() => SceneQuaternionComponentConversion.Lower(
            [start, MathF.BitIncrement(start)], [0, 0, 0, 1, 1, 0, 0, 0], SceneInterpolation.Linear,
            TestContext.Current.CancellationToken));
        Assert.Contains("Float32", error.Message, StringComparison.Ordinal);
    }

    /// <summary>Out-of-domain magnitudes refuse LINEAR rather than silently normalizing its source endpoints.</summary>
    [Fact]
    public void UnsupportedAmplitudeAndMalformedInputsAreRejected()
    {
        Assert.Throws<NotSupportedException>(() => SceneQuaternionComponentConversion.Lower([0, 1],
            [0, 0, 0, 3, 1, 0, 0, 0], SceneInterpolation.Linear, TestContext.Current.CancellationToken));
        Assert.Throws<ArgumentException>(() => SceneQuaternionComponentConversion.Lower([0], [0, 0, 0, 0],
            SceneInterpolation.Step, TestContext.Current.CancellationToken));
        Assert.Throws<ArgumentException>(() => SceneQuaternionComponentConversion.Lower([0], [0, float.NaN, 0, 1],
            SceneInterpolation.Step, TestContext.Current.CancellationToken));
        Assert.Throws<ArgumentException>(() => SceneQuaternionComponentConversion.Lower([float.NaN], [0, 0, 0, 1],
            SceneInterpolation.Step, TestContext.Current.CancellationToken));
        Assert.Throws<ArgumentException>(() => SceneQuaternionComponentConversion.Lower([1, 1],
            [0, 0, 0, 1, 0, 0, 0, 1],
            SceneInterpolation.Linear, TestContext.Current.CancellationToken));
        Assert.Throws<ArgumentOutOfRangeException>(() => SceneQuaternionComponentConversion.Lower([0], [0, 0, 0, 1],
            SceneInterpolation.CubicSpline, TestContext.Current.CancellationToken));
    }

    /// <summary>The emitted-key bound is enforced even when the original key buffers are individually small.</summary>
    [Fact]
    public void ExpandedOutputCannotExceedThePublicKeyBudget()
    {
        var times = new float[1025];
        var values = new float[times.Length * 4];
        for (var key = 0; key < times.Length; key++)
        {
            times[key] = key;
            values[key * 4 + (key % 2 == 0 ? 3 : 0)] = 1;
        }

        var error = Assert.Throws<NotSupportedException>(() => SceneQuaternionComponentConversion.Lower(times,
            values, SceneInterpolation.Linear, TestContext.Current.CancellationToken));
        Assert.Contains("65,536", error.Message, StringComparison.Ordinal);
    }

    /// <summary>Both pre-cancellation and cancellation after validation prevent result publication.</summary>
    [Fact]
    public void CancellationIsObservedDuringConversion()
    {
        using var canceled = new CancellationTokenSource();
        canceled.Cancel();
        Assert.Throws<OperationCanceledException>(() => SceneQuaternionComponentConversion.Lower([0, 1],
            [0, 0, 0, 1, 1, 0, 0, 0], SceneInterpolation.Linear, canceled.Token));
        using var during = new CancellationTokenSource();
        var values = new CancelingValues([0, 0, 0, 1, 1, 0, 0, 0], during);
        Assert.Throws<OperationCanceledException>(() => SceneQuaternionComponentConversion.Lower([0, 1],
            values, SceneInterpolation.Linear, during.Token));
        Assert.True(values.Reads > values.Count);
    }

    /// <summary>Uses many adversarial evaluations as regression evidence, independently of the analytic admission certificate.</summary>
    private static void Compare(float[] times, float[] values, SceneInterpolation interpolation,
        (float[] Times, float[] Values, SceneInterpolation Interpolation) result)
    {
        for (var key = 0; key < times.Length - 1; key++)
        {
            for (var sample = 0; sample <= 257; sample++)
            {
                var time = (float)(times[key] + ((double)times[key + 1] - times[key]) * sample / 257);
                var source = Source(times, values, interpolation, time);
                Assert.InRange(Angle(source, Component(result, time)), 0,
                    SceneQuaternionComponentConversion.MaximumAngularErrorDegrees);
            }
        }

        Assert.InRange(Angle(Source(times, values, interpolation, times[0]), Component(result, 0)), 0, .0001);
        Assert.InRange(Angle(Source(times, values, interpolation, times[^1]), Component(result, float.MaxValue)), 0,
            .0001);
    }

    /// <summary>Calls the actual Core ordinary quaternion sampler, including its authored-amplitude Slerp behavior.</summary>
    private static Quaternion Source(float[] times, float[] values, SceneInterpolation interpolation, float time)
    {
        return ScenePoseChannel.SampleRotation(
            new SceneTransformTrack(0, SceneTransformProperty.Rotation, times, values, interpolation),
            time,
            TestContext.Current.CancellationToken);
    }

    /// <summary>Models a destination's four scalar Float32 curves followed by quaternion normalization.</summary>
    private static Quaternion Component((float[] Times, float[] Values, SceneInterpolation Interpolation) result,
        float time)
    {
        var upper = Array.FindIndex(result.Times, key => key > time);
        var lower = upper < 0 ? result.Times.Length - 1 : Math.Max(0, upper - 1);
        var offset = lower * 4;
        var first = new Quaternion(result.Values[offset], result.Values[offset + 1], result.Values[offset + 2],
            result.Values[offset + 3]);
        if (upper <= 0 || result.Interpolation == SceneInterpolation.Step)
        {
            return first;
        }

        offset = upper * 4;
        var last = new Quaternion(result.Values[offset], result.Values[offset + 1], result.Values[offset + 2],
            result.Values[offset + 3]);
        var amount = (time - result.Times[lower]) / (result.Times[upper] - result.Times[lower]);
        return first * (1 - amount) + last * amount;
    }

    /// <summary>Measures the sign-invariant SO(3) angle in double precision, avoiding a Float32 acos precision floor.</summary>
    private static double Angle(Quaternion first, Quaternion last)
    {
        double[] a = [first.X, first.Y, first.Z, first.W];
        double[] b = [last.X, last.Y, last.Z, last.W];
        var firstNorm = Math.Sqrt(a.Sum(value => value * value));
        var lastNorm = Math.Sqrt(b.Sum(value => value * value));
        for (var component = 0; component < 4; component++)
        {
            a[component] /= firstNorm;
            b[component] /= lastNorm;
        }

        var sign = a.Zip(b).Sum(pair => pair.First * pair.Second) < 0 ? -1 : 1;
        var difference = 0d;
        var sum = 0d;
        for (var component = 0; component < 4; component++)
        {
            difference += Math.Pow(a[component] - sign * b[component], 2);
            sum += Math.Pow(a[component] + sign * b[component], 2);
        }

        return 4 * Math.Atan2(Math.Sqrt(difference), Math.Sqrt(sum)) * 180 / Math.PI;
    }

    /// <summary>Cancels on a source access after validation has completed, without mutating source values.</summary>
    private sealed class CancelingValues(float[] values, CancellationTokenSource cancellation) : IReadOnlyList<float>
    {
        /// <summary>The number of observed accesses.</summary>
        internal int Reads { get; private set; }

        /// <inheritdoc />
        /// <summary>Reports the source component-array length without triggering the cancellation hook.</summary>
        public int Count => values.Length;

        /// <inheritdoc />
        /// <summary>
        ///     Counts an indexed read and requests cancellation on exactly the fifth read beyond the array length before
        ///     returning its original value.
        /// </summary>
        /// <param name="index">The source component index.</param>
        public float this[int index]
        {
            get
            {
                if (++Reads == values.Length + 5)
                {
                    cancellation.Cancel();
                }

                return values[index];
            }
        }

        /// <inheritdoc />
        /// <summary>
        ///     Enumerates the wrapped component array directly without incrementing indexed-read counts or requesting
        ///     cancellation.
        /// </summary>
        /// <returns>The original array enumeration.</returns>
        public IEnumerator<float> GetEnumerator()
        {
            return ((IEnumerable<float>)values).GetEnumerator();
        }

        /// <inheritdoc />
        /// <summary>Routes non-generic enumeration through the direct array enumerator.</summary>
        /// <returns>An enumerator that bypasses the indexed-read cancellation hook.</returns>
        IEnumerator IEnumerable.GetEnumerator()
        {
            return GetEnumerator();
        }
    }
}
