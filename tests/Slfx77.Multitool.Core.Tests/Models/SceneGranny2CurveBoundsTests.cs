// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks native curve output enclosures against retained captures and the public samplers.</summary>
public sealed class SceneGranny2CurveBoundsTests
{
    private static readonly float[] ZeroBoundary = [0];
    private static readonly float[] InteriorBoundaries = [100.25f, 100.75f];

    /// <summary>Degenerate numeric windows retain independently captured native bits, including all nine scale/shear lanes.</summary>
    /// <param name="name">The retained native fixture identity.</param>
    /// <param name="precision">The independently captured arithmetic precision.</param>
    /// <param name="width">The original three or nine component source width.</param>
    /// <param name="degree">The retained source polynomial degree.</param>
    /// <param name="knots">Original Float32 knot encodings.</param>
    /// <param name="controls">Original control-major Float32 encodings.</param>
    /// <param name="time">The captured source time encoding.</param>
    /// <param name="expected">Independent native output encodings.</param>
    [Theory]
    [MemberData(nameof(SceneGranny2NumericSamplerTests.NativeSamples),
        MemberType = typeof(SceneGranny2NumericSamplerTests))]
    public void NativeNumericPointEnclosuresRetainCapturedBits(string name, SceneGranny2Precision precision,
        int width, int degree, int[] knots, int[] controls, int time, int[] expected)
    {
        Assert.False(string.IsNullOrWhiteSpace(name));
        Assert.True(width is 3 or 9);
        var times = Array.ConvertAll(knots, BitConverter.Int32BitsToSingle);
        var seconds = BitConverter.Int32BitsToSingle(time);
        for (var row = 0; row < width / 3; row++)
        {
            var rowControls = new float[times.Length * 3];
            for (var control = 0; control < times.Length; control++)
            for (var lane = 0; lane < 3; lane++)
            {
                rowControls[control * 3 + lane] =
                    BitConverter.Int32BitsToSingle(controls[control * width + row * 3 + lane]);
            }

            var curve = new SceneGrannyCurve(degree, 3, times, rowControls,
                degree == 2 && times.Length > 1 ? times[^1] : 0);
            var destination = Sentinels();
            SceneGranny2CurveBounds.EncloseNumeric(curve, seconds, seconds, precision, destination,
                TestContext.Current.CancellationToken);
            for (var lane = 0; lane < 3; lane++)
            {
                AssertExact(destination[lane], BitConverter.Int32BitsToSingle(expected[row * 3 + lane]));
            }

            AssertExact(destination[3], 104);
            AssertExact(destination[4], 105);
        }
    }

    /// <summary>Prefix, interior and terminal selector windows enclose dense actual numeric outputs in both native precisions.</summary>
    /// <param name="degree">The raw source degree.</param>
    /// <param name="precision">The selected arithmetic precision.</param>
    [Theory]
    [InlineData(0, SceneGranny2Precision.Pc24)]
    [InlineData(1, SceneGranny2Precision.Pc24)]
    [InlineData(2, SceneGranny2Precision.Pc24)]
    [InlineData(0, SceneGranny2Precision.Pc53)]
    [InlineData(1, SceneGranny2Precision.Pc53)]
    [InlineData(2, SceneGranny2Precision.Pc53)]
    public void StableNumericWindowsContainActualSamples(int degree, SceneGranny2Precision precision)
    {
        var curve = new SceneGrannyCurve(degree, 3, [0, .7f, 1.3f, 3],
            [1, -2, .125f, -4, .25f, 8, .5f, 6, -3, -2, -1, 4], degree == 2 ? 999 : 0);
        AssertDenseWindows(curve, precision, false);
    }

    /// <summary>Quaternion windows contain actual outputs across raw, interpolated and padded sign-alignment paths.</summary>
    /// <param name="degree">The retained source degree.</param>
    /// <param name="precision">The selected arithmetic precision.</param>
    [Theory]
    [InlineData(0, SceneGranny2Precision.Pc24)]
    [InlineData(1, SceneGranny2Precision.Pc24)]
    [InlineData(2, SceneGranny2Precision.Pc24)]
    [InlineData(0, SceneGranny2Precision.Pc53)]
    [InlineData(1, SceneGranny2Precision.Pc53)]
    [InlineData(2, SceneGranny2Precision.Pc53)]
    public void StableQuaternionWindowsContainActualSamples(int degree, SceneGranny2Precision precision)
    {
        var curve = new SceneGrannyCurve(degree, 4, [0, .7f, 1.3f, 3],
        [
            0, 0, 0, 1, .1f, .2f, .3f, .92736185f, .2f, .1f, .4f, .88881946f,
            .3f, .15f, .2f, .92059761f
        ], degree == 2 ? 999 : 0);
        AssertDenseWindows(curve, precision, true);
        var opposing = new SceneGrannyCurve(degree, 4, [0, .7f, 1.3f, 3],
            [0, 0, 0, 1, 0, 0, 0, -1, 0, 0, 0, -1, 0, 0, 0, -1], degree == 2 ? 3 : 0);
        AssertDenseWindows(opposing, precision, true);
    }

    /// <summary>Every representable clock in short windows immediately before and after a knot is enclosed.</summary>
    /// <param name="degree">The retained source degree.</param>
    /// <param name="precision">The selected source precision.</param>
    [Theory]
    [InlineData(0, SceneGranny2Precision.Pc24)]
    [InlineData(1, SceneGranny2Precision.Pc24)]
    [InlineData(2, SceneGranny2Precision.Pc24)]
    [InlineData(0, SceneGranny2Precision.Pc53)]
    [InlineData(1, SceneGranny2Precision.Pc53)]
    [InlineData(2, SceneGranny2Precision.Pc53)]
    public void AdjacentFloatWindowsContainEveryActualOutput(int degree, SceneGranny2Precision precision)
    {
        var curve = new SceneGrannyCurve(degree, 4, [0, .7f, 1.3f, 3],
        [
            0, 0, 0, 1, .1f, .2f, .3f, .92736185f, .2f, .1f, .4f, .88881946f,
            .3f, .15f, .2f, .92059761f
        ], degree == 2 ? 3 : 0);
        var first = .7f;
        var last = MathF.BitIncrement(.7f);
        for (var step = 0; step < 16; step++)
        {
            first = MathF.BitDecrement(first);
            last = MathF.BitIncrement(last);
        }

        (float Start, float Stop)[] windows = [(first, .7f), (MathF.BitIncrement(.7f), last)];
        foreach (var quaternion in new[] { false, true })
        foreach (var window in windows)
        {
            var destination = Sentinels();
            Enclose(curve, window.Start, window.Stop, precision, destination, quaternion,
                TestContext.Current.CancellationToken);
            var sampled = new float[4];
            var sampledCount = 0;
            for (var seconds = window.Start; seconds <= window.Stop; seconds = MathF.BitIncrement(seconds))
            {
                Sample(curve, seconds, precision, sampled, quaternion);
                for (var lane = 0; lane < 4; lane++)
                {
                    Assert.InRange(sampled[lane], destination[lane].Low, destination[lane].High);
                }

                sampledCount++;
            }

            Assert.Equal(17, sampledCount);
            AssertExact(destination[4], 105);
        }
    }

    /// <summary>Independent quadratic captures discriminate the source precision and quaternion normalization stores.</summary>
    /// <param name="precision">The captured arithmetic precision.</param>
    /// <param name="seconds">The captured source clock.</param>
    /// <param name="x">The native x encoding.</param>
    /// <param name="y">The native y encoding.</param>
    /// <param name="z">The native z encoding.</param>
    /// <param name="w">The native w encoding.</param>
    [Theory]
    [InlineData(SceneGranny2Precision.Pc24, .31f, 1009661335, 1018049943, 1023584305, 1065338742)]
    [InlineData(SceneGranny2Precision.Pc53, .31f, 1009661334, 1018049942, 1023584305, 1065338743)]
    [InlineData(SceneGranny2Precision.Pc24, .7f, 1029736715, 1038125323, 1042835145, 1064988029)]
    [InlineData(SceneGranny2Precision.Pc53, .7f, 1029736714, 1038125322, 1042835144, 1064988029)]
    [InlineData(SceneGranny2Precision.Pc24, 1.3f, 1040286020, 1043505318, 1051162268, 1064012578)]
    [InlineData(SceneGranny2Precision.Pc53, 1.3f, 1040286021, 1043505318, 1051162268, 1064012578)]
    public void NativeQuaternionPointEnclosuresRetainCapturedBits(SceneGranny2Precision precision,
        float seconds, int x, int y, int z, int w)
    {
        // LcpNativeRotationWindows01 cases 3 and 8, also retained by SceneGranny2QuaternionSamplerTests.
        var curve = new SceneGrannyCurve(2, 4, [0, .7f, 1.3f, 3],
        [
            0, 0, 0, 1, .1f, .2f, .3f, .92736185f, .2f, .1f, .4f, .88881946f,
            .3f, .15f, .2f, .92059761f
        ], 3);
        var destination = Sentinels();
        SceneGranny2CurveBounds.EncloseQuaternion(curve, seconds, seconds, precision, destination,
            TestContext.Current.CancellationToken);
        int[] expected = [x, y, z, w];
        for (var lane = 0; lane < 4; lane++)
        {
            AssertExact(destination[lane], BitConverter.Int32BitsToSingle(expected[lane]));
        }

        AssertExact(destination[4], 105);
    }

    /// <summary>
    ///     Native nonunit amplitude and tiny retained intermediates cannot be replaced by exact normalization or Float32
    ///     ratios.
    /// </summary>
    /// <param name="precision">The selected arithmetic precision.</param>
    [Theory]
    [InlineData(SceneGranny2Precision.Pc24)]
    [InlineData(SceneGranny2Precision.Pc53)]
    public void QuaternionPointsRetainNativeAmplitudeAndExponent(SceneGranny2Precision precision)
    {
        var halfTurn = new SceneGrannyCurve(1, 4, [0, 1], [0, 0, 0, 1, 0, 0, 1, 6.123032e-17f]);
        var destination = Sentinels();
        SceneGranny2CurveBounds.EncloseQuaternion(halfTurn, .5f, .5f, precision, destination,
            TestContext.Current.CancellationToken);
        AssertExact(destination[0], 0);
        AssertExact(destination[1], 0);
        AssertExact(destination[2], .625f);
        AssertExact(destination[3], .625f);
        var tiny = new SceneGrannyCurve(1, 4, [0, 1e30f], [0, 0, 0, 1, 1e30f, 0, 0, 1]);
        SceneGranny2CurveBounds.EncloseQuaternion(tiny, 1e-40f, 1e-40f, precision, destination,
            TestContext.Current.CancellationToken);
        AssertExact(destination[0], BitConverter.Int32BitsToSingle(71362));
        AssertExact(destination[1], 0);
        AssertExact(destination[2], 0);
        AssertExact(destination[3], 1);
        AssertExact(destination[4], 105);
    }

    /// <summary>
    ///     Degree zero selects index one at the first knot, preserves raw magnitudes and owns exact upper ties
    ///     inclusively.
    /// </summary>
    /// <param name="precision">The explicitly selected source precision.</param>
    [Theory]
    [InlineData(SceneGranny2Precision.Pc24)]
    [InlineData(SceneGranny2Precision.Pc53)]
    public void DegreeZeroPreservesRawInclusiveSelection(SceneGranny2Precision precision)
    {
        var negativeZero = BitConverter.Int32BitsToSingle(int.MinValue);
        var curve = new SceneGrannyCurve(0, 4, [-2, 1, 3],
            [99, 98, 97, 96, negativeZero, 2, -3, 4, 5, -6, 7, -8]);
        foreach (var quaternion in new[] { false, true })
        {
            var destination = Sentinels();
            Enclose(curve, -2, 1, precision, destination, quaternion, TestContext.Current.CancellationToken);
            float[] middle = [negativeZero, 2, -3, 4];
            for (var lane = 0; lane < 4; lane++)
            {
                AssertExact(destination[lane], middle[lane]);
            }

            Enclose(curve, MathF.BitIncrement(1), 3, precision, destination, quaternion,
                TestContext.Current.CancellationToken);
            float[] last = [5, -6, 7, -8];
            for (var lane = 0; lane < 4; lane++)
            {
                AssertExact(destination[lane], last[lane]);
            }

            AssertExact(destination[4], 105);
        }
    }

    /// <summary>A singleton admits all finite signed clocks without interpolation or quaternion normalization.</summary>
    /// <param name="degree">The retained polynomial degree.</param>
    /// <param name="precision">The explicit operation precision.</param>
    [Theory]
    [InlineData(0, SceneGranny2Precision.Pc24)]
    [InlineData(1, SceneGranny2Precision.Pc24)]
    [InlineData(2, SceneGranny2Precision.Pc24)]
    [InlineData(0, SceneGranny2Precision.Pc53)]
    [InlineData(1, SceneGranny2Precision.Pc53)]
    [InlineData(2, SceneGranny2Precision.Pc53)]
    public void SingletonAdmitsSignedTimeAndRetainsRawBits(int degree, SceneGranny2Precision precision)
    {
        float[] controls = [BitConverter.Int32BitsToSingle(int.MinValue), 2, -3, 4];
        var curve = new SceneGrannyCurve(degree, 4, [2], controls);
        foreach (var quaternion in new[] { false, true })
        {
            var destination = Sentinels();
            Enclose(curve, -float.MaxValue, float.MaxValue, precision, destination, quaternion,
                TestContext.Current.CancellationToken);
            for (var lane = 0; lane < 4; lane++)
            {
                AssertExact(destination[lane], controls[lane]);
            }

            AssertExact(destination[4], 105);
            Enclose(curve, -1, -1, precision, destination, quaternion, TestContext.Current.CancellationToken);
            for (var lane = 0; lane < 4; lane++)
            {
                AssertExact(destination[lane], controls[lane]);
            }
        }

        Assert.Equal(new[] { -4f, -1f }, SceneGranny2CurveBounds.Boundaries(curve, -4, -1, precision,
            TestContext.Current.CancellationToken));
    }

    /// <summary>Crossing an inclusive selector transition is refused atomically even when both source outputs happen to agree.</summary>
    /// <param name="quaternion">Whether to use the four-lane quaternion policy.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void SelectorCrossingPreservesDestination(bool quaternion)
    {
        var curve = new SceneGrannyCurve(0, 4, [0, 1, 2], [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]);
        var destination = Sentinels();
        Assert.Throws<NotSupportedException>(() => Enclose(curve, 1, MathF.BitIncrement(1),
            SceneGranny2Precision.Pc53, destination, quaternion, TestContext.Current.CancellationToken));
        Assert.Equal(Sentinels(), destination);
    }

    /// <summary>Invalid domains, widths, precision and cancellation leave every destination lane unchanged.</summary>
    /// <param name="quaternion">Whether to check quaternion or numeric admission.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void InvalidInputsAndCancellationPreserveDestination(bool quaternion)
    {
        var curve = new SceneGrannyCurve(1, 4, [0, 1], [0, 0, 0, 1, 0, 0, 1, 0]);
        var singleton = new SceneGrannyCurve(1, 4, [0], [0, 0, 0, 1]);
        var destination = Sentinels();
        var token = TestContext.Current.CancellationToken;
        Assert.Throws<ArgumentNullException>(() =>
            Enclose(null!, 0, 0, SceneGranny2Precision.Pc53, destination, quaternion, token));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            Enclose(curve, .75f, .25f, SceneGranny2Precision.Pc53, destination, quaternion, token));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            Enclose(curve, -float.Epsilon, 0, SceneGranny2Precision.Pc53, destination, quaternion, token));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            Enclose(curve, 1, MathF.BitIncrement(1), SceneGranny2Precision.Pc53, destination, quaternion, token));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            Enclose(singleton, 0, 0, (SceneGranny2Precision)(-1), destination, quaternion, token));
        foreach (var invalid in new[] { float.NaN, float.NegativeInfinity, float.PositiveInfinity })
        {
            Assert.Throws<ArgumentOutOfRangeException>(() =>
                Enclose(singleton, invalid, 0, SceneGranny2Precision.Pc53, destination, quaternion, token));
            Assert.Throws<ArgumentOutOfRangeException>(() =>
                Enclose(singleton, 0, invalid, SceneGranny2Precision.Pc53, destination, quaternion, token));
        }

        Assert.Throws<ArgumentException>(() =>
            Enclose(curve, 0, 1, SceneGranny2Precision.Pc53, destination.AsSpan(0, 3), quaternion, token));
        Assert.Throws<OperationCanceledException>(() => Enclose(curve, 0, 1, SceneGranny2Precision.Pc53, destination,
            quaternion, new CancellationToken(true)));
        Assert.Throws<OperationCanceledException>(() => Enclose(singleton, -1, 1, SceneGranny2Precision.Pc53,
            destination, quaternion, new CancellationToken(true)));
        Assert.Equal(Sentinels(), destination);
        if (quaternion)
        {
            var numeric = new SceneGrannyCurve(0, 3, [0], [1, 2, 3]);
            Assert.Throws<ArgumentException>(() =>
                Enclose(numeric, 0, 0, SceneGranny2Precision.Pc53, destination, true, token));
            Assert.Equal(Sentinels(), destination);
        }
    }

    /// <summary>Required zero divisors cannot be replaced by held controls or partially published bounds.</summary>
    /// <param name="degree">A degree requiring native interpolation divisors.</param>
    /// <param name="precision">The selected source precision.</param>
    [Theory]
    [InlineData(1, SceneGranny2Precision.Pc24)]
    [InlineData(2, SceneGranny2Precision.Pc24)]
    [InlineData(1, SceneGranny2Precision.Pc53)]
    [InlineData(2, SceneGranny2Precision.Pc53)]
    public void InvalidDivisorsPreserveDestination(int degree, SceneGranny2Precision precision)
    {
        var curve = new SceneGrannyCurve(degree, 4, [0, 0, 1],
            [0, 0, 0, 1, 0, 0, 1, 0, 0, 1, 0, 0], degree == 2 ? 1 : 0);
        foreach (var quaternion in new[] { false, true })
        {
            var destination = Sentinels();
            Assert.Throws<ArithmeticException>(() => Enclose(curve, 0, 0, precision, destination, quaternion,
                TestContext.Current.CancellationToken));
            Assert.Equal(Sentinels(), destination);
        }
    }

    /// <summary>A late quaternion overflow cannot publish earlier finite lanes or silently clamp the nonfinite result.</summary>
    /// <param name="precision">The selected source precision.</param>
    [Theory]
    [InlineData(SceneGranny2Precision.Pc24)]
    [InlineData(SceneGranny2Precision.Pc53)]
    public void NonfiniteQuaternionOutputPreservesDestination(SceneGranny2Precision precision)
    {
        var curve = new SceneGrannyCurve(1, 4, [0, 1],
            [0, 0, 0, float.MaxValue, 0, 0, 0, float.MaxValue]);
        var destination = Sentinels();
        Assert.Throws<ArithmeticException>(() => SceneGranny2CurveBounds.EncloseQuaternion(curve, .5f, .5f,
            precision, destination, TestContext.Current.CancellationToken));
        Assert.Equal(Sentinels(), destination);
    }

    /// <summary>
    ///     Boundary extraction retains original knots and their successor clocks once, clipping repeated runs to the
    ///     requested window.
    /// </summary>
    /// <param name="precision">The supported source precision.</param>
    [Theory]
    [InlineData(SceneGranny2Precision.Pc24)]
    [InlineData(SceneGranny2Precision.Pc53)]
    public void BoundariesRetainExactKnotsAndSuccessors(SceneGranny2Precision precision)
    {
        var curve = new SceneGrannyCurve(0, 1, [-2, -1, -1, 0, 0, 2, 3], [1, 2, 3, 4, 5, 6, 7]);
        float[] expected =
            [-1.5f, -1, MathF.BitIncrement(-1), 0, MathF.BitIncrement(0), 2, MathF.BitIncrement(2), 2.5f];
        Assert.Equal(expected, SceneGranny2CurveBounds.Boundaries(curve, -1.5f, 2.5f, precision,
            TestContext.Current.CancellationToken));
        Assert.Equal(new[] { 0f, MathF.BitIncrement(0), 1f }, SceneGranny2CurveBounds.Boundaries(curve, 0, 1,
            precision, TestContext.Current.CancellationToken));
        Assert.Equal(new[] { -1f }, SceneGranny2CurveBounds.Boundaries(curve, -1, -1, precision,
            TestContext.Current.CancellationToken));
        var simple = new SceneGrannyCurve(0, 1, [0, 1, 2], [1, 2, 3]);
        Assert.Equal(new[] { 0f, 1f, MathF.BitIncrement(1), 2f }, SceneGranny2CurveBounds.Boundaries(simple, 0, 2,
            precision, TestContext.Current.CancellationToken));
    }

    /// <summary>
    ///     Repeated source controls consume the boundary budget by unique clocks, and a narrow window excludes unrelated
    ///     knots.
    /// </summary>
    [Fact]
    public void BoundaryBudgetCountsUniqueNeededClocks()
    {
        var count = SceneMatrixComponentConversion.MaximumKeys + 1;
        var repeated = new SceneGrannyCurve(0, 1, new float[count], new float[count]);
        Assert.Equal(ZeroBoundary, SceneGranny2CurveBounds.Boundaries(repeated, 0, 0,
            SceneGranny2Precision.Pc53, TestContext.Current.CancellationToken));
        var times = new float[count];
        for (var index = 0; index < times.Length; index++)
        {
            times[index] = index;
        }

        var broad = new SceneGrannyCurve(0, 1, times, new float[count]);
        Assert.Equal(InteriorBoundaries, SceneGranny2CurveBounds.Boundaries(broad, 100.25f, 100.75f,
            SceneGranny2Precision.Pc53, TestContext.Current.CancellationToken));
        Assert.Throws<NotSupportedException>(() => SceneGranny2CurveBounds.Boundaries(broad, 0, times[^1],
            SceneGranny2Precision.Pc53, TestContext.Current.CancellationToken));
    }

    /// <summary>Finite output ranges do not certify that every interior source operation is defined.</summary>
    [Fact]
    public void QualifiedOutputEnclosureDoesNotProveInteriorDefinedness()
    {
        var interval = SceneClockInterval.FromBounds(0, Math.ScaleB(1d, -500));
        var enclosed = new SceneGranny2BoundArithmetic(SceneGranny2Precision.Pc24).Square(interval);
        Assert.True(double.IsFinite(enclosed.Low));
        Assert.True(double.IsFinite(enclosed.High));
        var interior = Math.ScaleB(1d, -520);
        Assert.InRange(interior, interval.Low, interval.High);
        Assert.Throws<ArithmeticException>(() => new SceneGrannyCurveArithmetic(true).Multiply(interior, interior));
    }

    /// <summary>
    ///     Boundary extraction validates singleton precision, finite clocks, ordering, multicontrol domains and
    ///     cancellation.
    /// </summary>
    [Fact]
    public void InvalidBoundaryRequestsRemainRejected()
    {
        var singleton = new SceneGrannyCurve(0, 1, [2], [1]);
        var curve = new SceneGrannyCurve(0, 1, [0, 1], [1, 2]);
        var token = TestContext.Current.CancellationToken;
        Assert.Throws<ArgumentNullException>(() =>
            SceneGranny2CurveBounds.Boundaries(null!, 0, 0, SceneGranny2Precision.Pc53, token));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            SceneGranny2CurveBounds.Boundaries(singleton, 1, 0, SceneGranny2Precision.Pc53, token));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            SceneGranny2CurveBounds.Boundaries(singleton, 0, 0, (SceneGranny2Precision)(-1), token));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            SceneGranny2CurveBounds.Boundaries(curve, -1, 0, SceneGranny2Precision.Pc53, token));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            SceneGranny2CurveBounds.Boundaries(curve, 0, 2, SceneGranny2Precision.Pc53, token));
        foreach (var invalid in new[] { float.NaN, float.NegativeInfinity, float.PositiveInfinity })
        {
            Assert.Throws<ArgumentOutOfRangeException>(() =>
                SceneGranny2CurveBounds.Boundaries(singleton, invalid, 0, SceneGranny2Precision.Pc53, token));
            Assert.Throws<ArgumentOutOfRangeException>(() =>
                SceneGranny2CurveBounds.Boundaries(singleton, 0, invalid, SceneGranny2Precision.Pc53, token));
        }

        Assert.Throws<OperationCanceledException>(() => SceneGranny2CurveBounds.Boundaries(curve, 0, 1,
            SceneGranny2Precision.Pc53, new CancellationToken(true)));
    }

    /// <summary>Samples three explicitly stable source intervals without deriving the enclosure's arithmetic.</summary>
    /// <param name="curve">The fixed four-knot source fixture.</param>
    /// <param name="precision">The source operation precision.</param>
    /// <param name="quaternion">Whether to use the quaternion sampler.</param>
    private static void AssertDenseWindows(SceneGrannyCurve curve, SceneGranny2Precision precision, bool quaternion)
    {
        (float Start, float Stop)[] windows =
            [(0, .7f), (MathF.BitIncrement(.7f), 1.3f), (MathF.BitIncrement(1.3f), 3)];
        foreach (var window in windows)
        {
            var destination = Sentinels();
            Enclose(curve, window.Start, window.Stop, precision, destination, quaternion,
                TestContext.Current.CancellationToken);
            for (var lane = 0; lane < curve.ComponentCount; lane++)
            {
                Assert.True(double.IsFinite(destination[lane].Low));
                Assert.True(double.IsFinite(destination[lane].High));
                Assert.True(destination[lane].Low <= destination[lane].High);
            }

            var sampled = new float[4];
            for (var step = 0; step <= 256; step++)
            {
                var seconds = (float)(window.Start + ((double)window.Stop - window.Start) * step / 256);
                Sample(curve, seconds, precision, sampled, quaternion);
                for (var lane = 0; lane < curve.ComponentCount; lane++)
                {
                    Assert.InRange(sampled[lane], destination[lane].Low, destination[lane].High);
                }
            }

            for (var lane = curve.ComponentCount; lane < destination.Length; lane++)
            {
                AssertExact(destination[lane], 101 + lane);
            }
        }
    }

    /// <summary>Reads the existing public sampler as an oracle without recreating its operation sequence.</summary>
    /// <param name="curve">The immutable raw fixture.</param>
    /// <param name="seconds">The exact stored source clock.</param>
    /// <param name="precision">The native operation precision.</param>
    /// <param name="destination">Four private sample lanes.</param>
    /// <param name="quaternion">Whether to sample the quaternion policy.</param>
    private static void Sample(SceneGrannyCurve curve, float seconds, SceneGranny2Precision precision,
        Span<float> destination, bool quaternion)
    {
        if (quaternion)
        {
            var value = SceneGranny2QuaternionSampler.Sample(curve, seconds, precision,
                TestContext.Current.CancellationToken);
            destination[0] = value.X;
            destination[1] = value.Y;
            destination[2] = value.Z;
            destination[3] = value.W;
        }
        else
        {
            SceneGranny2NumericSampler.Sample(curve, seconds, precision, destination,
                TestContext.Current.CancellationToken);
        }
    }

    /// <summary>Routes identical admission fixtures through either public enclosure contract.</summary>
    /// <param name="curve">The owned source or intentionally null invalid input.</param>
    /// <param name="start">The first source clock.</param>
    /// <param name="stop">The last source clock.</param>
    /// <param name="precision">The explicit source precision.</param>
    /// <param name="destination">Caller-owned intervals whose atomicity is under test.</param>
    /// <param name="quaternion">Whether to request quaternion output bounds.</param>
    /// <param name="token">The test or intentionally canceled token.</param>
    private static void Enclose(SceneGrannyCurve curve, float start, float stop, SceneGranny2Precision precision,
        Span<SceneClockInterval> destination, bool quaternion, CancellationToken token)
    {
        if (quaternion)
        {
            SceneGranny2CurveBounds.EncloseQuaternion(curve, start, stop, precision, destination, token);
        }
        else
        {
            SceneGranny2CurveBounds.EncloseNumeric(curve, start, stop, precision, destination, token);
        }
    }

    /// <summary>Creates distinct exact caller-owned values for untouched-lane and atomic-failure assertions.</summary>
    /// <returns>Five finite exact sentinels.</returns>
    private static SceneClockInterval[] Sentinels()
    {
        return
        [
            SceneClockInterval.Exact(101), SceneClockInterval.Exact(102), SceneClockInterval.Exact(103),
            SceneClockInterval.Exact(104), SceneClockInterval.Exact(105)
        ];
    }

    /// <summary>Checks both endpoints against exact widened source bits, including the sign of zero.</summary>
    /// <param name="actual">An expected point enclosure.</param>
    /// <param name="expected">The independently expected native Float32 output.</param>
    private static void AssertExact(SceneClockInterval actual, float expected)
    {
        var bits = BitConverter.DoubleToInt64Bits(expected);
        Assert.Equal(bits, BitConverter.DoubleToInt64Bits(actual.Low));
        Assert.Equal(bits, BitConverter.DoubleToInt64Bits(actual.High));
    }
}
