// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;
using Bound = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks discrete native selector windows against actual nested clock maps and existing source samplers.</summary>
public sealed class SceneGranny2SourceWindowsTests
{
    private static readonly int[] SameJoint = [0, 0, 0, 0];
    private static readonly byte[] FullFirstWeight = [255, 0, 0, 0];
    private static readonly float[] OrdinaryKnots = [0, 1, 2, 3];
    private static readonly float[] RepeatedKnots = [0, 1, 1, 2, 3];
    private static readonly float[] InvalidEndpoints = [float.NaN, float.PositiveInfinity, float.NegativeInfinity, -1];

    /// <summary>Exact knots belong to their original inclusive selector, and a repeated run is skipped at its successor.</summary>
    /// <param name="repeated">Whether the interior knot has two original controls.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void OriginalKnotAndSuccessorOwnershipIsExact(bool repeated)
    {
        var source = Create(Numeric(repeated ? RepeatedKnots : OrdinaryKnots));
        var windows = CheckPartition(source, null, null, 0, 3);
        Assert.Equal(3, windows.Count);
        AssertWindow(windows[0], 0, 1, 0, 1);
        AssertWindow(windows[1], MathF.BitIncrement(1), 2, MathF.BitIncrement(1), 2);
        AssertWindow(windows[2], MathF.BitIncrement(2), 3, MathF.BitIncrement(2), 3);
        var sample = new float[3];
        SceneGranny2NumericSampler.Sample(source.Translation!, 1, source.SamplingPrecision, sample,
            TestContext.Current.CancellationToken);
        Assert.Equal(1, sample[0]);
        SceneGranny2NumericSampler.Sample(source.Translation!, MathF.BitIncrement(1), source.SamplingPrecision, sample,
            TestContext.Current.CancellationToken);
        Assert.Equal(repeated ? 3 : 2, sample[0]);
    }

    /// <summary>Translation, rotation and scale domains contribute their own selector changes without inventing shared knots.</summary>
    [Fact]
    public void IndependentlyKnottedChannelsAllContributeBoundaries()
    {
        var translation = Numeric([0, 1, 3]);
        var rotation = new SceneGrannyCurve(0, 4, [.5f, 1.5f, 2.5f], [0, 0, 0, 1, 0, 0, .25f, 1, 0, 0, .5f, 1]);
        SceneGrannyCurve[] rows =
        [
            new(0, 3, [.25f, 1.25f, 2.75f], [1, 0, 0, 2, 0, 0, 3, 0, 0]),
            new(0, 3, [.25f, 1.25f, 2.75f], [0, 1, 0, 0, 2, 0, 0, 3, 0]),
            new(0, 3, [.25f, 1.25f, 2.75f], [0, 0, 1, 0, 0, 2, 0, 0, 3])
        ];
        var source = Create(translation, rotation, rows);
        var windows = CheckPartition(source, null, null, .5f, 2.5f);
        Assert.Equal(4, windows.Count);
        AssertWindow(windows[0], .5f, 1, .5f, 1);
        AssertWindow(windows[1], MathF.BitIncrement(1), 1.25f, MathF.BitIncrement(1), 1.25f);
        AssertWindow(windows[2], MathF.BitIncrement(1.25f), 1.5f, MathF.BitIncrement(1.25f), 1.5f);
        AssertWindow(windows[3], MathF.BitIncrement(1.5f), 2.5f, MathF.BitIncrement(1.5f), 2.5f);
        Assert.Throws<ArgumentOutOfRangeException>(() => SceneGranny2SourceWindows.Partition(source, null, null,
            .25f, 2.5f, 16, TestContext.Current.CancellationToken));
        Assert.Throws<ArgumentOutOfRangeException>(() => SceneGranny2SourceWindows.Partition(source, null, null,
            .5f, 2.75f, 16, TestContext.Current.CancellationToken));
    }

    /// <summary>Descending wraps and reverse turnarounds preserve direction, selector cells and the exact terminal instant.</summary>
    /// <param name="cycle">The authored looping or reversing policy.</param>
    /// <param name="frequency">The original playback direction.</param>
    [Theory]
    [InlineData(SceneAnimationCycle.Loop, -1)]
    [InlineData(SceneAnimationCycle.Reverse, 1)]
    [InlineData(SceneAnimationCycle.Reverse, -1)]
    public void DescendingAndReversingClocksRetainTerminalInstant(SceneAnimationCycle cycle, float frequency)
    {
        var source = Create(Numeric(OrdinaryKnots));
        var clock = new SceneAnimationClock(frequency, 0, 0, 3, cycle);
        var windows = CheckPartition(source, clock, null, 0, 6);
        Assert.True(windows.Count > 2);
        Assert.Contains(windows, static window => window.SourceStartSeconds > window.SourceStopSeconds);
        Assert.Equal(0, windows[0].SourceStartSeconds);
        Assert.Equal(6, windows[^1].OutputStopSeconds);
        Assert.Equal(0, windows[^1].SourceStopSeconds);
        var atTurn = Find(windows, 3);
        var mapped = clock.Map(3);
        Assert.InRange(mapped, atTurn.SourceMinimumSeconds, atTurn.SourceMaximumSeconds);
        Assert.Equal(cycle == SceneAnimationCycle.Reverse ? 3 : 0, mapped);
    }

    /// <summary>
    ///     The track consumes rounded clip-clock outputs, retaining tie-to-even plateaus that algebraic clock folding
    ///     loses.
    /// </summary>
    [Fact]
    public void NestedRoundedClockPlateausRemainDistinct()
    {
        var source = Create(Numeric([0, 1, 2, 3, 4]));
        var clip = new SceneAnimationClock(1, 16777216, 16777216, 16777220, SceneAnimationCycle.Clamp);
        var track = new SceneAnimationClock(1, -16777216, 0, 4, SceneAnimationCycle.Clamp);
        var windows = CheckPartition(source, clip, track, 0, 4);
        Assert.Equal(3, windows.Count);
        AssertWindow(windows[0], 0, 1, 0, 0);
        AssertWindow(windows[1], MathF.BitIncrement(1), MathF.BitDecrement(3), 2, 2);
        AssertWindow(windows[2], 3, 4, 4, 4);
        Assert.Equal(0, SceneClockSampling.Map(clip, track, 1));
        Assert.Equal(2, SceneClockSampling.Map(clip, track, MathF.BitIncrement(1)));
        Assert.Equal(4, SceneClockSampling.Map(clip, track, 3));
    }

    /// <summary>Mapped negative source times and authored negative-zero holds retain their original signed domain.</summary>
    [Fact]
    public void SignedSourceTimesAreRetainedWithoutChangingOutputOrder()
    {
        var source = Create(Numeric([-2, -1, 0]));
        var clock = new SceneAnimationClock(1, -2, -4, 4, SceneAnimationCycle.Clamp);
        var windows = CheckPartition(source, clock, null, 0, 2);
        Assert.Equal(2, windows.Count);
        Assert.Equal(-2, windows[0].SourceStartSeconds);
        Assert.Equal(-1, windows[0].SourceStopSeconds);
        Assert.Equal(0, windows[^1].SourceStopSeconds);
        var negativeZero = BitConverter.Int32BitsToSingle(int.MinValue);
        var held = new SceneAnimationClock(1, 0, negativeZero, negativeZero, SceneAnimationCycle.Clamp);
        var zero = Assert.Single(CheckPartition(source, null, held, 0, 2));
        Assert.Equal(int.MinValue, BitConverter.SingleToInt32Bits(zero.SourceStartSeconds));
        Assert.Equal(int.MinValue, BitConverter.SingleToInt32Bits(zero.SourceStopSeconds));
        Assert.Equal(0, BitConverter.SingleToInt32Bits(zero.OutputStartSeconds));
    }

    /// <summary>Absent and singleton channels impose no source-knot interval on otherwise finite mapped times.</summary>
    /// <param name="singleton">Whether a single signed source knot is retained instead of complete channel absence.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void SingletonAndAbsentChannelsAdmitAllFiniteSourceTimes(bool singleton)
    {
        var source = Create(singleton ? Numeric([-9]) : null);
        var windows = SceneGranny2SourceWindows.Partition(source, null, null, 0, float.MaxValue, 1,
            TestContext.Current.CancellationToken);
        AssertWindow(Assert.Single(windows), 0, float.MaxValue, 0, float.MaxValue);
        var held = new SceneAnimationClock(0, -100, -100, -100, SceneAnimationCycle.Reverse);
        AssertWindow(Assert.Single(CheckPartition(source, held, null, 0, 100)), 0, 100, -100, -100);
    }

    /// <summary>All nine subnormal output clocks and an adjacent ordinary knot crossing receive exactly one window.</summary>
    [Fact]
    public void AdjacentAndSubnormalOutputInstantsAreNeverLost()
    {
        var source = Create(Numeric([0, 2 * float.Epsilon, 4 * float.Epsilon, 8 * float.Epsilon]));
        var windows = CheckPartition(source, null, null, 0, 8 * float.Epsilon);
        Assert.Equal(3, windows.Count);
        AssertWindow(windows[0], 0, 2 * float.Epsilon, 0, 2 * float.Epsilon);
        AssertWindow(windows[1], 3 * float.Epsilon, 4 * float.Epsilon, 3 * float.Epsilon, 4 * float.Epsilon);
        AssertWindow(windows[2], 5 * float.Epsilon, 8 * float.Epsilon, 5 * float.Epsilon, 8 * float.Epsilon);
        var count = 0;
        for (var seconds = 0f; seconds <= 8 * float.Epsilon; seconds = MathF.BitIncrement(seconds))
        {
            var window = Find(windows, seconds);
            Assert.InRange(seconds, window.SourceMinimumSeconds, window.SourceMaximumSeconds);
            count++;
        }

        Assert.Equal(9, count);
        var ordinary = CheckPartition(Create(Numeric(OrdinaryKnots)), null, null, 1, MathF.BitIncrement(1));
        Assert.Equal(2, ordinary.Count);
        AssertWindow(ordinary[0], 1, 1, 1, 1);
        AssertWindow(ordinary[1], MathF.BitIncrement(1), MathF.BitIncrement(1), MathF.BitIncrement(1),
            MathF.BitIncrement(1));
    }

    /// <summary>Stable mapped windows feed real SRT, matrix and point bounds on a separately chosen finite source fixture.</summary>
    /// <param name="precision">The source sampling and matrix precision.</param>
    [Theory]
    [InlineData(SceneGranny2Precision.Pc24)]
    [InlineData(SceneGranny2Precision.Pc53)]
    public void SuitableWindowsContainActualSampledFramesAndPoints(SceneGranny2Precision precision)
    {
        var token = TestContext.Current.CancellationToken;
        var source = Create(new SceneGrannyCurve(1, 3, [0, 1, 2], [0, 0, 0, 1, -.5f, .25f, 2, .5f, -.25f]),
            new SceneGrannyCurve(0, 4, [0], [.1f, -.2f, .15f, .95f]), precision: precision);
        var clock = new SceneAnimationClock(1, 0, 0, 2, SceneAnimationCycle.Reverse);
        var windows = CheckPartition(source, clock, null, 0, 4);
        var point = new Vector3(.5f, -.25f, 1);
        foreach (var window in windows)
        {
            var frameRange = SceneGranny2SrtBounds.Enclose(source, window.SourceMinimumSeconds,
                window.SourceMaximumSeconds, token);
            var worldRange = SceneGranny2TransformBounds.ComposeWorld(frameRange,
                SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.Identity), token);
            var pointRange = new Bound[3];
            SceneGranny2SkinBounds.TransformPosition(point, SameJoint, FullFirstWeight, [worldRange], pointRange,
                token);
            foreach (var seconds in SampleTimes(window))
            {
                var mapped = clock.Map(seconds);
                var frame = source.SampleFrame(mapped, token);
                AssertFrameContained(frame, frameRange);
                var world = frame.ComposeWorld(Matrix4x4.Identity, token);
                var actual = SceneGranny2SkinMath.TransformPosition(point, SameJoint, FullFirstWeight, [world], token);
                Assert.InRange(actual.X, pointRange[0].Low, pointRange[0].High);
                Assert.InRange(actual.Y, pointRange[1].Low, pointRange[1].High);
                Assert.InRange(actual.Z, pointRange[2].Low, pointRange[2].High);
            }
        }
    }

    /// <summary>A selector-stable quadratic can contain a rejected PC24 operation despite two successful endpoint evaluations.</summary>
    [Fact]
    public void PartitionDoesNotCertifyInteriorArithmeticDefinedness()
    {
        var token = TestContext.Current.CancellationToken;
        var stop = MathF.ScaleB(1, -100);
        var duration = MathF.ScaleB(1, 73);
        var rotation = new SceneGrannyCurve(2, 4, [0, 1, duration],
            [1, 0, 0, 0, 1, 0, 0, float.Epsilon, 1, 0, 0, 0], duration);
        var source = Create(rotation: rotation, precision: SceneGranny2Precision.Pc24);
        AssertWindow(Assert.Single(CheckPartition(source, null, null, 0, stop)), 0, stop, 0, stop);
        var expected = new Quaternion(1, 0, 0, 0);
        Assert.Equal(expected, SceneGranny2QuaternionSampler.Sample(rotation, 0, SceneGranny2Precision.Pc24, token));
        Assert.Equal(expected, SceneGranny2QuaternionSampler.Sample(rotation, stop, SceneGranny2Precision.Pc24, token));
        // The actual sampler retains w=2^-520 until the norm; its square is a rejected binary64 subnormal.
        Assert.Throws<ArithmeticException>(() => SceneGranny2QuaternionSampler.Sample(rotation, float.Epsilon,
            SceneGranny2Precision.Pc24, token));
    }

    /// <summary>
    ///     Output ordering, signed zero, actual source domains and bounded traversal remain explicit admission
    ///     requirements.
    /// </summary>
    [Fact]
    public void InvalidBoundsDomainsAndBudgetsAreRejected()
    {
        var token = TestContext.Current.CancellationToken;
        var source = Create(Numeric(OrdinaryKnots));
        Assert.Throws<ArgumentNullException>(() =>
            SceneGranny2SourceWindows.Partition(null!, null, null, 0, 1, 16, token));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            SceneGranny2SourceWindows.Partition(source, null, null, 1, 0, 16, token));
        foreach (var invalid in InvalidEndpoints)
        {
            Assert.Throws<ArgumentOutOfRangeException>(() =>
                SceneGranny2SourceWindows.Partition(source, null, null, invalid, 1, 16, token));
            Assert.Throws<ArgumentOutOfRangeException>(() =>
                SceneGranny2SourceWindows.Partition(source, null, null, 0, invalid, 16, token));
        }

        var negativeZero = BitConverter.Int32BitsToSingle(int.MinValue);
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            SceneGranny2SourceWindows.Partition(source, null, null, negativeZero, 1, 16, token));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            SceneGranny2SourceWindows.Partition(source, null, null, 0, negativeZero, 16, token));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            SceneGranny2SourceWindows.Partition(source, null, null, 0, 1, 0, token));
        Assert.Throws<ArgumentOutOfRangeException>(() => SceneGranny2SourceWindows.Partition(source, null, null, 0, 1,
            SceneMatrixComponentConversion.MaximumKeys + 1, token));
        Assert.Throws<NotSupportedException>(() =>
            SceneGranny2SourceWindows.Partition(source, null, null, 0, 3, 2, token));
        var loop = new SceneAnimationClock(1, 0, 0, 1, SceneAnimationCycle.Loop);
        Assert.Throws<NotSupportedException>(() =>
            SceneGranny2SourceWindows.Partition(Create(), loop, null, 0, 3, 2, token));
        var outside = new SceneAnimationClock(1, -2, -2, 0, SceneAnimationCycle.Clamp);
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            SceneGranny2SourceWindows.Partition(source, outside, null, 0, 1, 16, token));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            SceneGranny2SourceWindows.Partition(source, null, null, 0, 4, 16, token));
    }

    /// <summary>
    ///     Emitted-cell charges persist across local exhaustion, caller refusal and cancellation without exposing a
    ///     partial list.
    /// </summary>
    [Fact]
    public void PersistentCallbackKeepsChargesFromAbandonedPartitions()
    {
        var token = TestContext.Current.CancellationToken;
        var source = Create(Numeric(OrdinaryKnots));
        var charged = 0;
        IReadOnlyList<SceneGranny2SourceWindow>? published = null;
        Assert.Throws<NotSupportedException>(() => published = SceneGranny2SourceWindows.Partition(source,
            null, null, 0, 3, 2, count => charged += count, token));
        Assert.Equal(2, charged);
        var failure = new InvalidOperationException("persistent budget exhausted");
        Assert.Same(failure, Assert.Throws<InvalidOperationException>(() => published =
            SceneGranny2SourceWindows.Partition(source,
                null, null, 0, 3, 16, count =>
                {
                    charged += count;
                    if (charged == 4)
                    {
                        throw failure;
                    }
                }, token)));
        Assert.Equal(4, charged);
        using var canceled = CancellationTokenSource.CreateLinkedTokenSource(token);
        Assert.Equal(canceled.Token, Assert.Throws<OperationCanceledException>(() => published =
            SceneGranny2SourceWindows.Partition(source,
                null, null, 0, 3, 16, count =>
                {
                    charged += count;
                    canceled.Cancel();
                }, canceled.Token)).CancellationToken);
        Assert.Equal(5, charged);
        Assert.Null(published);
    }

    /// <summary>Cancellation exposes no partial result, source controls stay unchanged and published windows are read-only.</summary>
    [Fact]
    public void CancellationAndReadonlyResultsPreserveOriginalSource()
    {
        var source = Create(Numeric(RepeatedKnots));
        var knots = source.Translation!.Times.ToArray();
        var controls = source.Translation.ControlPoints.ToArray();
        var canceled = new CancellationToken(true);
        Assert.Equal(canceled, Assert.Throws<OperationCanceledException>(() => SceneGranny2SourceWindows.Partition(
            source, null, null, 0, 3, 16, canceled)).CancellationToken);
        var windows = CheckPartition(source, null, null, 0, 3);
        Assert.Throws<NotSupportedException>(() =>
            Assert.IsAssignableFrom<IList<SceneGranny2SourceWindow>>(windows).Clear());
        Assert.Equal(knots, source.Translation.Times);
        Assert.Equal(controls, source.Translation.ControlPoints);
        var repeated = CheckPartition(source, null, null, 0, 3);
        Assert.Equal(windows.Count, repeated.Count);
        for (var index = 0; index < windows.Count; index++)
        {
            AssertWindow(repeated[index], windows[index].OutputStartSeconds, windows[index].OutputStopSeconds,
                windows[index].SourceStartSeconds, windows[index].SourceStopSeconds);
        }
    }

    /// <summary>Checks partition coverage, true mapped endpoints and bounded public-sampler selector observations.</summary>
    /// <param name="source">The retained independently knotted source.</param>
    /// <param name="clip">The optional first stored clock map.</param>
    /// <param name="track">The optional second stored clock map.</param>
    /// <param name="start">The first requested output instant.</param>
    /// <param name="stop">The inclusive requested output endpoint.</param>
    /// <returns>The actual read-only partition for additional fixture-specific assertions.</returns>
    private static IReadOnlyList<SceneGranny2SourceWindow> CheckPartition(SceneGranny2SrtCurve source,
        SceneAnimationClock? clip, SceneAnimationClock? track, float start, float stop)
    {
        var token = TestContext.Current.CancellationToken;
        var windows = SceneGranny2SourceWindows.Partition(source, clip, track, start, stop, 128, token);
        Assert.NotEmpty(windows);
        AssertBits(start, windows[0].OutputStartSeconds);
        AssertBits(stop, windows[^1].OutputStopSeconds);
        var probes = SelectorProbes(source);
        for (var index = 0; index < windows.Count; index++)
        {
            var window = windows[index];
            Assert.True(window.OutputStartSeconds <= window.OutputStopSeconds);
            if (index > 0)
            {
                AssertBits(MathF.BitIncrement(windows[index - 1].OutputStopSeconds), window.OutputStartSeconds);
            }

            AssertBits(SceneClockSampling.Map(clip, track, window.OutputStartSeconds), window.SourceStartSeconds);
            AssertBits(SceneClockSampling.Map(clip, track, window.OutputStopSeconds), window.SourceStopSeconds);
            Assert.Equal(Math.Min(window.SourceStartSeconds, window.SourceStopSeconds), window.SourceMinimumSeconds);
            Assert.Equal(Math.Max(window.SourceStartSeconds, window.SourceStopSeconds), window.SourceMaximumSeconds);
            var expected = new float[1];
            var actual = new float[1];
            foreach (var probe in probes)
            {
                SceneGranny2NumericSampler.Sample(probe, window.SourceStartSeconds, source.SamplingPrecision, expected,
                    token);
                foreach (var output in SampleTimes(window))
                {
                    var mapped = SceneClockSampling.Map(clip, track, output);
                    Assert.InRange(mapped, window.SourceMinimumSeconds, window.SourceMaximumSeconds);
                    SceneGranny2NumericSampler.Sample(probe, mapped, source.SamplingPrecision, actual, token);
                    Assert.Equal(expected[0], actual[0]);
                }
            }
        }

        return windows;
    }

    /// <summary>Builds degree-zero public-sampler probes whose held values identify original control indices.</summary>
    /// <param name="source">The original source domains, without sampling their arithmetic.</param>
    /// <returns>One independent raw selector probe per present channel family.</returns>
    private static List<SceneGrannyCurve> SelectorProbes(SceneGranny2SrtCurve source)
    {
        SceneGrannyCurve?[] domains =
            [source.Translation, source.Rotation, source.ScaleRows.Count == 0 ? null : source.ScaleRows[0]];
        var probes = new List<SceneGrannyCurve>();
        foreach (var domain in domains)
        {
            if (domain is null)
            {
                continue;
            }

            var controls = new float[domain.ControlPointCount];
            for (var index = 0; index < controls.Length; index++)
            {
                controls[index] = index;
            }

            probes.Add(new SceneGrannyCurve(0, 1, domain.Times, controls));
        }

        return probes;
    }

    /// <summary>
    ///     Chooses a bounded set of exact Float32 output clocks, including both endpoints and their nearest interior
    ///     neighbors.
    /// </summary>
    /// <param name="window">One inclusive representable output range.</param>
    /// <returns>Sorted distinct Float32 clocks without a duration-dependent sweep.</returns>
    private static float[] SampleTimes(SceneGranny2SourceWindow window)
    {
        var values = new SortedSet<float> { window.OutputStartSeconds, window.OutputStopSeconds };
        for (var sample = 1; sample < 32; sample++)
        {
            values.Add((float)(window.OutputStartSeconds +
                               ((double)window.OutputStopSeconds - window.OutputStartSeconds) * sample / 32));
        }

        var next = MathF.BitIncrement(window.OutputStartSeconds);
        var previous = MathF.BitDecrement(window.OutputStopSeconds);
        if (next <= window.OutputStopSeconds)
        {
            values.Add(next);
        }

        if (previous >= window.OutputStartSeconds)
        {
            values.Add(previous);
        }

        return values.ToArray();
    }

    /// <summary>Locates the unique partition owner of one actual output instant.</summary>
    /// <param name="windows">The completed ordered partition.</param>
    /// <param name="seconds">One requested stored output clock.</param>
    /// <returns>The single window containing the instant.</returns>
    private static SceneGranny2SourceWindow Find(IReadOnlyList<SceneGranny2SourceWindow> windows, float seconds)
    {
        return Assert.Single(windows,
            window => seconds >= window.OutputStartSeconds && seconds <= window.OutputStopSeconds);
    }

    /// <summary>Checks exact directional endpoint bits instead of assuming source and output clocks coincide.</summary>
    /// <param name="actual">The returned source window.</param>
    /// <param name="outputStart">The expected first output clock.</param>
    /// <param name="outputStop">The expected last output clock.</param>
    /// <param name="sourceStart">The expected mapped first clock.</param>
    /// <param name="sourceStop">The expected mapped last clock, including descending playback.</param>
    private static void AssertWindow(SceneGranny2SourceWindow actual, float outputStart, float outputStop,
        float sourceStart, float sourceStop)
    {
        AssertBits(outputStart, actual.OutputStartSeconds);
        AssertBits(outputStop, actual.OutputStopSeconds);
        AssertBits(sourceStart, actual.SourceStartSeconds);
        AssertBits(sourceStop, actual.SourceStopSeconds);
    }

    /// <summary>Compares sampled stored SRT components with the separately computed frame enclosure.</summary>
    /// <param name="actual">One successfully evaluated native source frame.</param>
    /// <param name="bounds">The corresponding source-window enclosure.</param>
    private static void AssertFrameContained(SceneGranny2Frame actual, SceneGranny2FrameBounds bounds)
    {
        var point = SceneGranny2FrameBounds.FromFrame(actual, TestContext.Current.CancellationToken);
        for (var lane = 0; lane < point.Lanes.Count; lane++)
        {
            Assert.InRange(point.Lanes[lane].Low, bounds.Lanes[lane].Low, bounds.Lanes[lane].High);
        }

        Assert.Equal(actual.Components, bounds.Components);
        Assert.Equal(actual.Precision, bounds.Precision);
    }

    /// <summary>Retains source sign bits when comparing output or mapped clocks.</summary>
    /// <param name="expected">The exact expected Float32 clock.</param>
    /// <param name="actual">The actual mapped or partitioned Float32 clock.</param>
    private static void AssertBits(float expected, float actual)
    {
        Assert.Equal(BitConverter.SingleToInt32Bits(expected), BitConverter.SingleToInt32Bits(actual));
    }

    /// <summary>Creates raw numeric controls with distinguishable selected-index values on the supplied source knots.</summary>
    /// <param name="knots">Unchanged finite source knots, including repeats and signed origins.</param>
    /// <returns>A width-three degree-zero source.</returns>
    private static SceneGrannyCurve Numeric(float[] knots)
    {
        var controls = new float[knots.Length * 3];
        for (var index = 0; index < knots.Length; index++)
        {
            controls[index * 3] = index;
            controls[index * 3 + 1] = -index;
            controls[index * 3 + 2] = .25f * index;
        }

        return new SceneGrannyCurve(0, 3, knots, controls);
    }

    /// <summary>Retains optional source channels with explicit native binding and sampling precision.</summary>
    /// <param name="translation">An optional raw numeric channel.</param>
    /// <param name="rotation">An optional raw quaternion channel.</param>
    /// <param name="rows">Optional complete scale/shear row curves.</param>
    /// <param name="precision">The explicit source operation precision.</param>
    /// <returns>The unchanged source track.</returns>
    private static SceneGranny2SrtCurve Create(SceneGrannyCurve? translation = null, SceneGrannyCurve? rotation = null,
        SceneGrannyCurve[]? rows = null, SceneGranny2Precision precision = SceneGranny2Precision.Pc53)
    {
        return new SceneGranny2SrtCurve(SceneGrannySrt.Identity, translation, rotation, rows, precision, precision,
            TestContext.Current.CancellationToken);
    }
}
