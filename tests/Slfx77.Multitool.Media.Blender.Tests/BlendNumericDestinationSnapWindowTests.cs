// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;

namespace Slfx77.Multitool.Media.Blender.Tests;

/// <summary>Checks complete narrow-domain fuzzy key loads independently of interpolation error or source qualification.</summary>
public sealed class BlendNumericDestinationSnapWindowTests
{
    private static readonly float[] Times = [0, 1, 2];
    private static readonly float[] Values = [1234567, 7654321, -3456789];

    /// <summary>
    ///     A universally matching key removes unreachable interpolation error for interior, endpoint and subnormal-time
    ///     ranges.
    /// </summary>
    /// <param name="location">Selects the start, interior, end or smallest positive stored-time interval.</param>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void NarrowRangesReturnOnlyTheExactMatchedStoredValue(int location)
    {
        var token = TestContext.Current.CancellationToken;
        var result =
            BlendNumericDestinationCertificate.Prepare(Times, Values, 1, SceneInterpolation.Linear, null, token);
        var first = location switch { 1 => MathF.BitDecrement(1), 2 => MathF.BitDecrement(2), _ => 0 };
        var last = location switch { 0 => 2.910383e-11f, 1 => MathF.BitIncrement(1), 2 => 2, _ => float.Epsilon };
        var key = location switch { 1 => 1, 2 => 2, _ => 0 };
        var window = Assert.Single(result.Enclose(first, last, token));
        Assert.True(result.NativeErrors[0] > 0);
        Assert.Equal(Values[key], window.Low);
        Assert.Equal(Values[key], window.High);
        Assert.Equal(Assert.Single(result.Enclose(first, first, token)), window);
        Assert.Equal(Assert.Single(result.Enclose(last, last, token)), window);
        AssertNativeSchedules(result, first, last, [window]);
    }

    /// <summary>Every scalar lane keeps its own exact stored-key value with the original component stride.</summary>
    /// <param name="components">The scalar, vector or full matrix-shaped numeric width.</param>
    [Theory]
    [InlineData(1)]
    [InlineData(3)]
    [InlineData(16)]
    public void NarrowKeyLoadsPreserveEveryNumericLane(int components)
    {
        var token = TestContext.Current.CancellationToken;
        var values = new float[Times.Length * components];
        for (var key = 0; key < Times.Length; key++)
        for (var lane = 0; lane < components; lane++)
        {
            values[key * components + lane] = Values[key] / (lane + 1);
        }

        var result =
            BlendNumericDestinationCertificate.Prepare(Times, values, components, SceneInterpolation.Linear, null,
                token);
        var first = MathF.BitDecrement(1);
        var last = MathF.BitIncrement(1);
        var window = result.Enclose(first, last, token);
        for (var lane = 0; lane < components; lane++)
        {
            Assert.Equal(values[components + lane], window[lane].Low);
            Assert.Equal(values[components + lane], window[lane].High);
        }

        AssertNativeSchedules(result, first, last, window);
    }

    /// <summary>
    ///     Overlapping fuzzy keys retain every possible stored load, including mixed STEP controls and non-nearest
    ///     values.
    /// </summary>
    /// <param name="mixedStep">Enables alternating native STEP segments inside the dense key group.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void DenseOverlapsHullAllReachableStoredValues(bool mixedStep)
    {
        var token = TestContext.Current.CancellationToken;
        float[] times = [0, .999997f, .999998f, 1, 1.000002f, 1.000003f, 2];
        float[] values = [10000000, -30, 11, 9, 20, -10, -10000000];
        SceneInterpolation[]? segments = mixedStep
            ?
            [
                SceneInterpolation.Linear, SceneInterpolation.Step, SceneInterpolation.Linear,
                SceneInterpolation.Step, SceneInterpolation.Linear, SceneInterpolation.Step
            ]
            : null;
        var result =
            BlendNumericDestinationCertificate.Prepare(times, values, 1, SceneInterpolation.Linear, segments, token);
        const float first = .9999995f;
        const float last = 1.0000005f;
        var window = Assert.Single(result.Enclose(first, last, token));
        Assert.True(result.NativeErrors[0] > 0);
        Assert.Equal(-30, window.Low);
        Assert.Equal(20, window.High);
        foreach (var key in Enumerable.Range(1, 5))
        {
            Assert.InRange(values[key], window.Low, window.High);
        }

        AssertNativeSchedules(result, first, last, [window]);
    }

    /// <summary>
    ///     A certainly matched STEP key never returns the preceding held value; a partial match keeps the original
    ///     fallback.
    /// </summary>
    /// <param name="interpolation">Native STEP or LINEAR interpolation outside the guaranteed key-load range.</param>
    [Theory]
    [InlineData(SceneInterpolation.Step)]
    [InlineData(SceneInterpolation.Linear)]
    public void PartialMatchesRetainChordAndStepFallback(SceneInterpolation interpolation)
    {
        var token = TestContext.Current.CancellationToken;
        var result = BlendNumericDestinationCertificate.Prepare(Times, [0, 10, -20], 1, interpolation, null, token);
        var certain = Assert.Single(result.Enclose(MathF.BitDecrement(1), MathF.BitIncrement(1), token));
        Assert.Equal(10, certain.Low);
        Assert.Equal(10, certain.High);
        const float first = .999996f;
        var last = MathF.BitDecrement(1);
        var partial = Assert.Single(result.Enclose(first, last, token));
        Assert.True(partial.Low < 10);
        Assert.True(partial.High >= 10);
        if (interpolation == SceneInterpolation.Step)
        {
            Assert.Equal(0, partial.Low);
            Assert.Equal(10, partial.High);
        }

        AssertNativeSchedules(result, first, last, [partial]);
    }

    /// <summary>Direct loads retain both signed subnormal values and possible zero flushing without a global arithmetic floor.</summary>
    [Fact]
    public void NarrowStoredLoadsKeepSubnormalFlushBoundsAndSignedZeroControls()
    {
        var token = TestContext.Current.CancellationToken;
        var negativeZero = BitConverter.Int32BitsToSingle(int.MinValue);
        float[] values = [10, 20, 30, float.Epsilon, -float.Epsilon, negativeZero, -10, -20, -30];
        var result =
            BlendNumericDestinationCertificate.Prepare(Times, values, 3, SceneInterpolation.Linear, null, token);
        var window = result.Enclose(MathF.BitDecrement(1), MathF.BitIncrement(1), token);
        Assert.Equal(0, window[0].Low);
        Assert.Equal(float.Epsilon, window[0].High);
        Assert.Equal(-(double)float.Epsilon, window[1].Low);
        Assert.Equal(0, window[1].High);
        Assert.Equal(0, window[2].Low);
        Assert.Equal(0, window[2].High);
        Assert.Equal(int.MinValue, BitConverter.SingleToInt32Bits(result.Values[5]));
        AssertNativeSchedules(result, MathF.BitDecrement(1), MathF.BitIncrement(1), window);
    }

    /// <summary>
    ///     Admission failures and cancellation on the final key-search visit prevent publication without replacing
    ///     exceptions.
    /// </summary>
    /// <param name="cancel">Cancels through the work callback instead of throwing its exact refusal.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void NarrowKeySearchPreservesChargedFailureAndCancellation(bool cancel)
    {
        var token = TestContext.Current.CancellationToken;
        var result =
            BlendNumericDestinationCertificate.Prepare(Times, Values, 1, SceneInterpolation.Linear, null, token);
        var first = MathF.BitDecrement(1);
        var last = MathF.BitIncrement(1);
        var completeWork = 0;
        var expected = result.Enclose(first, last, token, count => completeWork += count);
        Assert.True(completeWork > 0);
        var refusal = SceneBoundResourceFailure.Create("Fixture query work exhausted.");
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(token);
        IReadOnlyList<SceneClockInterval>? published = null;
        var admitted = 0;
        var failure = Record.Exception(() => published = result.Enclose(first, last, cancellation.Token, count =>
        {
            if (admitted + count == completeWork)
            {
                if (cancel)
                {
                    cancellation.Cancel();
                }
                else
                {
                    throw refusal;
                }
            }

            admitted += count;
        }));
        Assert.Null(published);
        if (cancel)
        {
            Assert.Equal(cancellation.Token, Assert.IsType<OperationCanceledException>(failure).CancellationToken);
        }
        else
        {
            Assert.Same(refusal, failure);
            Assert.True(SceneBoundResourceFailure.IsResourceFailure(failure));
        }

        Assert.Equal(cancel ? completeWork : completeWork - 1, admitted);
        Assert.Equal(expected, result.Enclose(first, last, token));
        Assert.Equal(result.Enclose(first, first, token), expected);
    }

    /// <summary>Wide domains retain their original general range and contain independent native schedules across all spans.</summary>
    [Fact]
    public void WideDomainRetainsCompleteKeyAndInterpolationCoverage()
    {
        var token = TestContext.Current.CancellationToken;
        var result =
            BlendNumericDestinationCertificate.Prepare(Times, Values, 1, SceneInterpolation.Linear, null, token);
        var window = result.Enclose(0, 2, token);
        Assert.True(window[0].Low < Values.Min());
        Assert.True(window[0].High > Values.Max());
        AssertNativeSchedules(result, 0, 2, window);
    }

    /// <summary>Complete cached bounds retain mixed STEP jumps, dense fuzzy key choices and both constant extrapolation holds.</summary>
    [Fact]
    public void FullPlaybackBoundsRetainMixedDenseKeysAndHeldTails()
    {
        var token = TestContext.Current.CancellationToken;
        float[] times = [.25f, .999997f, .999998f, 1, 1.000002f, 1.000003f, 2];
        float[] values = [1234567, -30, 11, 9, 20, -10, -3456789];
        SceneInterpolation[] segments =
        [
            SceneInterpolation.Linear, SceneInterpolation.Step, SceneInterpolation.Linear,
            SceneInterpolation.Step, SceneInterpolation.Linear, SceneInterpolation.Step
        ];
        var result =
            BlendNumericDestinationCertificate.Prepare(times, values, 1, SceneInterpolation.Linear, segments, token, 4);
        var window = result.Enclose(0, 4, token);
        foreach (var value in values)
        {
            Assert.InRange(value, window[0].Low, window[0].High);
        }

        AssertNativeSchedules(result, 0, 4, window);
        AssertNativeSchedules(result, .999996f, 1.000004f, window);
        foreach (var boundary in times)
        {
            AssertNativeSchedules(result, MathF.BitDecrement(boundary), MathF.BitIncrement(boundary), window);
        }

        var prefix = Assert.Single(result.Enclose(0, .125f, token));
        var tail = Assert.Single(result.Enclose(3, 4, token));
        Assert.InRange(values[0], prefix.Low, prefix.High);
        Assert.InRange(values[^1], tail.Low, tail.High);
        Assert.True(prefix.Low > window[0].Low);
        Assert.True(tail.High < window[0].High);

        // Each completed candidate owns its controls and envelope. A replacement cannot alter this result.
        values[3] = 7654321;
        var replacement =
            BlendNumericDestinationCertificate.Prepare(times, values, 1, SceneInterpolation.Linear, segments, token, 4);
        Assert.True(replacement.Enclose(0, 4, token)[0].High > window[0].High);
        Assert.Equal(window, result.Enclose(0, 4, token));
    }

    /// <summary>
    ///     Checks independent Float32 fuzzy lookup and both native LINEAR operation orders across the complete test
    ///     range.
    /// </summary>
    /// <param name="result">Immutable numeric keys and segment policies.</param>
    /// <param name="first">Inclusive test-domain start.</param>
    /// <param name="last">Inclusive test-domain stop.</param>
    /// <param name="window">The complete range being checked.</param>
    private static void AssertNativeSchedules(BlendNumericDestinationResult result, float first, float last,
        IReadOnlyList<SceneClockInterval> window)
    {
        for (var sample = 0; sample <= 128; sample++)
        {
            var seconds = (float)(first + ((double)last - first) * sample / 128);
            for (var lane = 0; lane < result.Components; lane++)
            {
                var productFirst = NativeValue(result, seconds, lane, false);
                var quotientFirst = NativeValue(result, seconds, lane, true);
                Assert.InRange(productFirst, window[lane].Low, window[lane].High);
                Assert.InRange(quotientFirst, window[lane].Low, window[lane].High);
                if (Math.Abs((double)productFirst) < BlendGrannySrtDestinationArithmetic.MinimumNormal)
                {
                    Assert.InRange(0d, window[lane].Low, window[lane].High);
                }
            }
        }
    }

    /// <summary>Simulates stored Float32 frame search and interpolation without using destination enclosure arithmetic.</summary>
    /// <param name="result">Original prepared stored keys and outgoing policies.</param>
    /// <param name="seconds">A sampled domain time.</param>
    /// <param name="lane">One component lane.</param>
    /// <param name="quotientFirst">Selects the independent LINEAR arithmetic order.</param>
    /// <returns>One native Float32 stored load, held value or interpolated value.</returns>
    private static float NativeValue(BlendNumericDestinationResult result, float seconds, int lane, bool quotientFirst)
    {
        const float framesPerSecond = 32;
        const float tolerance = 1e-4f;
        var frame = seconds * framesPerSecond;
        var firstFrame = result.Times[0] * framesPerSecond;
        var lastFrame = result.Times[^1] * framesPerSecond;
        if (frame <= firstFrame || MathF.Abs(frame - firstFrame) <= tolerance)
        {
            return result.Values[lane];
        }

        if (frame >= lastFrame || MathF.Abs(frame - lastFrame) <= tolerance)
        {
            return result.Values[(result.Times.Count - 1) * result.Components + lane];
        }

        var low = 0;
        var high = result.Times.Count - 1;
        while (low <= high)
        {
            var middle = low + (high - low) / 2;
            var keyFrame = result.Times[middle] * framesPerSecond;
            if (MathF.Abs(frame - keyFrame) <= tolerance)
            {
                return result.Values[middle * result.Components + lane];
            }

            if (frame > keyFrame)
            {
                low = middle + 1;
            }
            else
            {
                high = middle - 1;
            }
        }

        var leftKey = low - 1;
        var left = result.Values[leftKey * result.Components + lane];
        if (result.SegmentInterpolations[leftKey] == SceneInterpolation.Step)
        {
            return left;
        }

        var change = result.Values[(leftKey + 1) * result.Components + lane] - left;
        var elapsed = frame - result.Times[leftKey] * framesPerSecond;
        var duration = result.Times[leftKey + 1] * framesPerSecond - result.Times[leftKey] * framesPerSecond;
        return left + (quotientFirst ? change * (elapsed / duration) : change * elapsed / duration);
    }
}
