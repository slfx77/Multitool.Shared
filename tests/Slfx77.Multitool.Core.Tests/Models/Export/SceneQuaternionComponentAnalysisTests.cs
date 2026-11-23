// SPDX-License-Identifier: 0BSD

using System.Collections;
using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks publication of the actual existing leaf certificate without changing component conversion output.</summary>
public sealed class SceneQuaternionComponentAnalysisTests
{
    private static readonly float[] UnitTimes = [0, 1];
    private static readonly float[] OrthogonalValues = [0, 0, 0, 1, 1, 0, 0, 0];

    /// <summary>The returned allowance reflects the admitted curvature and leaves rather than always spending 0.1 degrees.</summary>
    [Fact]
    public void AnalysisReturnsActualLeafBoundBelowTheFixedAllowance()
    {
        var heldLinear = Analyze(UnitTimes, [0, 0, 0, 1, 0, 0, 0, 1], SceneInterpolation.Linear);
        var moving = Analyze(UnitTimes, OrthogonalValues, SceneInterpolation.Linear);
        Assert.InRange(heldLinear, .0001, .02);
        Assert.True(moving > heldLinear);
        Assert.InRange(moving, .02, .06);
        Assert.True(moving < SceneQuaternionComponentConversion.MaximumAngularErrorDegrees);
    }

    /// <summary>STEP and singleton curves spend no approximation budget while preserving their safely normalized output.</summary>
    [Fact]
    public void StepAndSingletonAnalysisReturnZero()
    {
        Assert.Equal(0, Analyze([-3, 2], [float.Epsilon, 0, 0, 0, 0, 0, 0, -float.MaxValue], SceneInterpolation.Step));
        Assert.Equal(0, Analyze([-17], [2, -3, 4, -5], SceneInterpolation.Linear));
        var lowered = SceneQuaternionComponentConversion.Lower([-17], [2, -3, 4, -5], SceneInterpolation.Linear,
            TestContext.Current.CancellationToken);
        Assert.Equal(SceneInterpolation.Step, lowered.Interpolation);
        Assert.Equal(-17, lowered.Times[0]);
        Assert.True(lowered.Values[0] > 0 && lowered.Values[1] < 0 && lowered.Values[2] > 0 && lowered.Values[3] < 0);
    }

    /// <summary>Signed numeric times retain the same difference-based proof, original boundaries and subdivision output.</summary>
    [Fact]
    public void SignedTimesPreserveTranslatedCurveAndCertificate()
    {
        float[] signed = [-2, 0];
        float[] positive = [0, 2];
        var signedError = Analyze(signed, OrthogonalValues, SceneInterpolation.Linear);
        var positiveError = Analyze(positive, OrthogonalValues, SceneInterpolation.Linear);
        var signedOutput = SceneQuaternionComponentConversion.Lower(signed, OrthogonalValues, SceneInterpolation.Linear,
            TestContext.Current.CancellationToken);
        var positiveOutput = SceneQuaternionComponentConversion.Lower(positive, OrthogonalValues,
            SceneInterpolation.Linear,
            TestContext.Current.CancellationToken);
        Assert.Equal(positiveError, signedError);
        Assert.Equal(positiveOutput.Values, signedOutput.Values);
        Assert.Equal(positiveOutput.Times, signedOutput.Times.Select(time => time + 2));
        Assert.Equal(-2, signedOutput.Times[0]);
        Assert.Equal(0, signedOutput.Times[^1]);
    }

    /// <summary>Actual source sampling remains inside the reported certificate for accepted unequal quaternion amplitudes.</summary>
    [Fact]
    public void PublishedCertificateBoundsActualSourceSamplerRegression()
    {
        float[] times = [.25f, 3.75f];
        float[] values = [0, 0, 0, .5f, 2, 0, 0, 0];
        var track = new SceneTransformTrack(0, SceneTransformProperty.Rotation, times, values);
        var error = Analyze(times, values, SceneInterpolation.Linear);
        var output = SceneQuaternionComponentConversion.Lower(times, values, SceneInterpolation.Linear,
            TestContext.Current.CancellationToken);
        Assert.True(output.Times.Length > times.Length);
        for (var index = 0; index <= 257; index++)
        {
            var seconds = (float)(times[0] + ((double)times[1] - times[0]) * index / 257);
            var source = ScenePoseChannel.SampleRotation(track, seconds, TestContext.Current.CancellationToken);
            Assert.InRange(Angle(source, Component(output, seconds)), 0, error);
        }
    }

    /// <summary>Analysis and emission reject the same intervals that cannot be split on the Float32 lattice.</summary>
    [Fact]
    public void AnalysisRetainsFloatTimeResolutionRefusal()
    {
        var start = -1e30f;
        float[] times = [start, MathF.BitIncrement(start)];
        Assert.Throws<NotSupportedException>(() => Analyze(times, OrthogonalValues, SceneInterpolation.Linear));
        Assert.Throws<NotSupportedException>(() => SceneQuaternionComponentConversion.Lower(times, OrthogonalValues,
            SceneInterpolation.Linear, TestContext.Current.CancellationToken));
    }

    /// <summary>Malformed source fields and cancellation cannot publish a partial or optimistic analysis.</summary>
    [Fact]
    public void ValidationAndCancellationApplyToAnalysis()
    {
        Assert.Throws<ArgumentNullException>(() => Analyze(null!, OrthogonalValues, SceneInterpolation.Linear));
        Assert.Throws<ArgumentException>(() => Analyze([float.NaN], [0, 0, 0, 1], SceneInterpolation.Step));
        Assert.Throws<ArgumentException>(() => Analyze([-1, -1], OrthogonalValues, SceneInterpolation.Linear));
        Assert.Throws<ArgumentException>(() => Analyze([-1], [0, 0, 0, 0], SceneInterpolation.Step));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            Analyze(UnitTimes, OrthogonalValues, SceneInterpolation.Hermite));
        Assert.Throws<OperationCanceledException>(() => SceneQuaternionComponentConversion.Analyze(UnitTimes,
            OrthogonalValues,
            SceneInterpolation.Linear, new CancellationToken(true)));
        using var during = new CancellationTokenSource();
        var values = new CancelingValues(OrthogonalValues, during);
        Assert.Throws<OperationCanceledException>(() => SceneQuaternionComponentConversion.Analyze(UnitTimes, values,
            SceneInterpolation.Linear, during.Token));
        Assert.True(values.Reads > values.Count);
    }

    /// <summary>The count-only analysis enforces the same expanded output-key cap without creating the output arrays.</summary>
    [Fact]
    public void AnalysisRetainsTheExpandedKeyBudget()
    {
        var times = new float[1025];
        var values = new float[times.Length * 4];
        for (var key = 0; key < times.Length; key++)
        {
            times[key] = key - 512;
            values[key * 4 + (key % 2 == 0 ? 3 : 0)] = 1;
        }

        Assert.Throws<NotSupportedException>(() => Analyze(times, values, SceneInterpolation.Linear));
    }

    /// <summary>
    ///     Repeated analysis and conversion preserve all original input fields and deterministically return the same
    ///     proof.
    /// </summary>
    [Fact]
    public void AnalysisDoesNotChangeSourceOrLoweredOutput()
    {
        float[] times = [-4, -.25f, 3];
        float[] values = [0, 0, 0, -1, 0, 0, 0, 1, 1, 0, 0, 0];
        var originalTimes = times.ToArray();
        var originalValues = values.ToArray();
        var first = SceneQuaternionComponentConversion.Lower(times, values, SceneInterpolation.Linear,
            TestContext.Current.CancellationToken);
        var error = Analyze(times, values, SceneInterpolation.Linear);
        var second = SceneQuaternionComponentConversion.Lower(times, values, SceneInterpolation.Linear,
            TestContext.Current.CancellationToken);
        Assert.Equal(error, Analyze(times, values, SceneInterpolation.Linear));
        Assert.Equal(first.Times, second.Times);
        Assert.Equal(first.Values, second.Values);
        Assert.Equal(originalTimes, times);
        Assert.Equal(originalValues, values);
    }

    /// <summary>Runs the production quaternion component analysis with the current test cancellation token.</summary>
    /// <param name="times">The source key times.</param>
    /// <param name="values">The key-major quaternion components.</param>
    /// <param name="interpolation">The source quaternion interpolation policy.</param>
    /// <returns>The reported conservative angular error bound in degrees.</returns>
    private static double Analyze(IReadOnlyList<float> times, IReadOnlyList<float> values,
        SceneInterpolation interpolation)
    {
        return SceneQuaternionComponentConversion.Analyze(times, values, interpolation,
            TestContext.Current.CancellationToken);
    }

    /// <summary>Evaluates the emitted raw component line independently and normalizes only for orientation comparison.</summary>
    private static Quaternion Component((float[] Times, float[] Values, SceneInterpolation Interpolation) curve,
        float seconds)
    {
        var upper = Array.FindIndex(curve.Times, time => time > seconds);
        var lower = upper < 0 ? curve.Times.Length - 1 : Math.Max(0, upper - 1);
        var at = lower * 4;
        var first = new Quaternion(curve.Values[at], curve.Values[at + 1], curve.Values[at + 2], curve.Values[at + 3]);
        if (upper <= 0)
        {
            return first;
        }

        var last = upper * 4;
        var amount = (float)(((double)seconds - curve.Times[lower]) /
                             ((double)curve.Times[upper] - curve.Times[lower]));
        return new Quaternion(first.X + amount * (curve.Values[last] - first.X),
            first.Y + amount * (curve.Values[last + 1] - first.Y),
            first.Z + amount * (curve.Values[last + 2] - first.Z),
            first.W + amount * (curve.Values[last + 3] - first.W));
    }

    /// <summary>Measures a small SO(3) difference through the shorter normalized quaternion chord.</summary>
    private static double Angle(Quaternion first, Quaternion last)
    {
        double[] a = [first.X, first.Y, first.Z, first.W];
        double[] b = [last.X, last.Y, last.Z, last.W];
        var firstLength = Math.Sqrt(a.Sum(value => value * value));
        var lastLength = Math.Sqrt(b.Sum(value => value * value));
        var difference = 0d;
        var sum = 0d;
        for (var component = 0; component < 4; component++)
        {
            var x = a[component] / firstLength;
            var y = b[component] / lastLength;
            difference += (x - y) * (x - y);
            sum += (x + y) * (x + y);
        }

        return 4 * Math.Asin(Math.Min(1, Math.Sqrt(Math.Min(difference, sum)) / 2)) * 180 / Math.PI;
    }

    /// <summary>Cancels the count-only traversal immediately after complete source validation.</summary>
    private sealed class CancelingValues(float[] values, CancellationTokenSource cancellation) : IReadOnlyList<float>
    {
        internal int Reads { get; private set; }

        /// <summary>Reports the wrapped component-array length without counting or triggering an indexed read.</summary>
        public int Count => values.Length;

        /// <summary>
        ///     Counts an indexed access, requests cancellation once reads exceed the array length, then returns the unchanged
        ///     source value.
        /// </summary>
        /// <param name="index">The component index to read.</param>
        public float this[int index]
        {
            get
            {
                if (++Reads > Count)
                {
                    cancellation.Cancel();
                }

                return values[index];
            }
        }

        /// <summary>Enumerates the wrapped array directly, bypassing the indexer read counter and cancellation hook.</summary>
        /// <returns>The array enumerator over the original component values.</returns>
        public IEnumerator<float> GetEnumerator()
        {
            return ((IEnumerable<float>)values).GetEnumerator();
        }

        /// <summary>Delegates non-generic enumeration to the direct array enumerator.</summary>
        /// <returns>The same enumeration behavior without indexer side effects.</returns>
        IEnumerator IEnumerable.GetEnumerator()
        {
            return GetEnumerator();
        }
    }
}
