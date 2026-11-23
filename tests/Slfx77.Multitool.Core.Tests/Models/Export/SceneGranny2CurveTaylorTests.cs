// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;
using Bound = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;
using Node = Slfx77.Multitool.Core.Models.Export.SceneScalarTaylorNode;

namespace Slfx77.Multitool.Core.Tests.Models.Export;

/// <summary>Checks native execution containment and independent derivatives of the qualified curve reference graph.</summary>
public sealed class SceneGranny2CurveTaylorTests
{
    /// <summary>Original numeric and quaternion outputs remain enclosed across all retained degrees and both precisions.</summary>
    /// <param name="degree">The original degree, including raw holds.</param>
    /// <param name="precision">The explicit native operation policy.</param>
    /// <param name="quaternion">Whether to execute the quaternion sampling path.</param>
    [Theory]
    [InlineData(0, SceneGranny2Precision.Pc24, false)]
    [InlineData(1, SceneGranny2Precision.Pc24, false)]
    [InlineData(2, SceneGranny2Precision.Pc24, false)]
    [InlineData(0, SceneGranny2Precision.Pc53, false)]
    [InlineData(1, SceneGranny2Precision.Pc53, false)]
    [InlineData(2, SceneGranny2Precision.Pc53, false)]
    [InlineData(0, SceneGranny2Precision.Pc24, true)]
    [InlineData(1, SceneGranny2Precision.Pc24, true)]
    [InlineData(2, SceneGranny2Precision.Pc24, true)]
    [InlineData(0, SceneGranny2Precision.Pc53, true)]
    [InlineData(1, SceneGranny2Precision.Pc53, true)]
    [InlineData(2, SceneGranny2Precision.Pc53, true)]
    public void StableSelectorsEncloseNativeSamples(int degree, SceneGranny2Precision precision, bool quaternion)
    {
        var curve = new SceneGrannyCurve(degree, 4, [0, .7f, 1.3f, 3],
        [
            0, 0, 0, 1, -.1f, -.2f, -.3f, -.92736185f,
            .2f, .1f, .4f, .88881946f, .3f, .15f, .2f, .92059761f
        ], degree == 2 ? 999 : 0);
        var original = curve.ControlPoints.ToArray();
        (float Start, float Stop)[] windows =
            [(0, .7f), (MathF.BitIncrement(.7f), 1.3f), (MathF.BitIncrement(1.3f), 3)];
        var sampled = new float[4];
        foreach (var (start, stop) in windows)
        {
            var destination = Sentinels();
            SceneGranny2CurveTaylor.Enclose(curve, start, stop, precision, quaternion, destination,
                TestContext.Current.CancellationToken);
            for (var step = 0; step <= 32; step++)
            {
                var seconds = (float)(start + ((double)stop - start) * step / 32);
                Sample(curve, seconds, precision, quaternion, sampled);
                for (var lane = 0; lane < 4; lane++)
                {
                    AssertRuntime(destination[lane], sampled[lane]);
                }
            }

            Assert.Equal(Node.Constant(105), destination[4]);
        }

        Assert.Equal(original, curve.ControlPoints);
    }

    /// <summary>
    ///     Linear and quadratic references retain analytic source-time derivatives rather than differentiating rounded
    ///     samples.
    /// </summary>
    /// <param name="degree">The retained linear or quadratic source degree.</param>
    /// <param name="precision">The native execution precision charged around the reference.</param>
    [Theory]
    [InlineData(1, SceneGranny2Precision.Pc24)]
    [InlineData(2, SceneGranny2Precision.Pc24)]
    [InlineData(1, SceneGranny2Precision.Pc53)]
    [InlineData(2, SceneGranny2Precision.Pc53)]
    public void NumericReferenceDerivativesMatchIndependentPolynomials(int degree, SceneGranny2Precision precision)
    {
        var curve = new SceneGrannyCurve(degree, 1, [0, 1, 2, 3], [2, 6, 10, 14], degree == 2 ? 3 : 0);
        var result = new Node[1];
        SceneGranny2CurveTaylor.Enclose(curve, .125f, .875f, precision, false, result,
            TestContext.Current.CancellationToken);
        var point = new Node[1];
        for (var index = 1; index <= 7; index++)
        {
            var time = index / 8d;
            // The repeated first quadratic control gives 2 + 4*(t²/2); the linear curve is 2 + 4*t.
            AssertContains(result[0].Value, degree == 1 ? 2 + 4 * time : 2 + 2 * time * time);
            AssertContains(result[0].First, degree == 1 ? 4 : 4 * time);
            AssertContains(result[0].Second, degree == 1 ? 0 : 4);
            SceneGranny2CurveTaylor.Enclose(curve, (float)time, (float)time, precision, false, point,
                TestContext.Current.CancellationToken);
            AssertContains(point[0].First, degree == 1 ? 4 : 4 * time);
            AssertContains(point[0].Second, degree == 1 ? 0 : 4);
            Assert.InRange(point[0].First.High - point[0].First.Low, 0, 1e-10);
            Assert.InRange(point[0].Second.High - point[0].Second.Low, 0, 1e-10);
        }

        Assert.InRange(result[0].Error, 0, .0001);
        if (degree == 1)
        {
            Assert.InRange(result[0].First.High - result[0].First.Low, 0, 1e-10);
        }
    }

    /// <summary>Approximate quaternion normalization retains its nonunit polynomial, with independently expanded derivatives.</summary>
    /// <param name="precision">The original native arithmetic policy.</param>
    [Theory]
    [InlineData(SceneGranny2Precision.Pc24)]
    [InlineData(SceneGranny2Precision.Pc53)]
    public void QuaternionReferenceRetainsApproximateNormalization(SceneGranny2Precision precision)
    {
        var curve = new SceneGrannyCurve(1, 4, [0, 1], [0, 0, 0, 1, 0, 0, 1, 0]);
        var result = new Node[4];
        SceneGranny2CurveTaylor.Enclose(curve, .25f, .75f, precision, true, result,
            TestContext.Current.CancellationToken);
        for (var index = 2; index <= 6; index++)
        {
            var time = index / 8d;
            var squared = time * time;
            var cubed = squared * time;
            // q=(0,0,t,1-t), f=(3-|q|²)/2=1+t-t², before any later pose finalizer.
            AssertContains(result[2].Value, time + squared - cubed);
            AssertContains(result[2].First, 1 + 2 * time - 3 * squared);
            AssertContains(result[2].Second, 2 - 6 * time);
            AssertContains(result[3].Value, 1 - 2 * squared + cubed);
            AssertContains(result[3].First, -4 * time + 3 * squared);
            AssertContains(result[3].Second, -4 + 6 * time);
        }

        SceneGranny2CurveTaylor.Enclose(curve, .5f, .5f, precision, true, result,
            TestContext.Current.CancellationToken);
        AssertRuntime(result[2], .625f);
        AssertRuntime(result[3], .625f);
        AssertContains(result[2].First, 1.25);
        AssertContains(result[3].First, -1.25);
        AssertContains(result[2].Second, -1);
        AssertContains(result[3].Second, -1);
        Assert.InRange(result[2].First.High - result[2].First.Low, 0, 1e-10);
        Assert.InRange(result[3].Second.High - result[3].Second.Low, 0, 1e-10);
        Assert.True(result[2].HighInclusive < .63);
    }

    /// <summary>Independent native captures remain inside point certificates for the quadratic register-W path.</summary>
    /// <param name="precision">The captured source arithmetic precision.</param>
    /// <param name="seconds">The captured stored source time.</param>
    /// <param name="x">Captured x encoding.</param>
    /// <param name="y">Captured y encoding.</param>
    /// <param name="z">Captured z encoding.</param>
    /// <param name="w">Captured w encoding.</param>
    [Theory]
    [InlineData(SceneGranny2Precision.Pc24, .31f, 1009661335, 1018049943, 1023584305, 1065338742)]
    [InlineData(SceneGranny2Precision.Pc53, .31f, 1009661334, 1018049942, 1023584305, 1065338743)]
    [InlineData(SceneGranny2Precision.Pc24, 1.3f, 1040286020, 1043505318, 1051162268, 1064012578)]
    [InlineData(SceneGranny2Precision.Pc53, 1.3f, 1040286021, 1043505318, 1051162268, 1064012578)]
    public void CapturedQuaternionSamplesRemainEnclosed(SceneGranny2Precision precision, float seconds,
        int x, int y, int z, int w)
    {
        // LcpNativeRotationWindows01 cases 3 and 8, also retained by SceneGranny2CurveBoundsTests.
        var curve = new SceneGrannyCurve(2, 4, [0, .7f, 1.3f, 3],
        [
            0, 0, 0, 1, .1f, .2f, .3f, .92736185f, .2f, .1f, .4f, .88881946f,
            .3f, .15f, .2f, .92059761f
        ], 3);
        var result = new Node[4];
        SceneGranny2CurveTaylor.Enclose(curve, seconds, seconds, precision, true, result,
            TestContext.Current.CancellationToken);
        int[] captured = [x, y, z, w];
        for (var lane = 0; lane < captured.Length; lane++)
        {
            AssertRuntime(result[lane], BitConverter.Int32BitsToSingle(captured[lane]));
        }
    }

    /// <summary>Singleton raw quaternions keep signed zero, subnormal controls and nonunit amplitude without normalization.</summary>
    /// <param name="precision">The selected native precision.</param>
    [Theory]
    [InlineData(SceneGranny2Precision.Pc24)]
    [InlineData(SceneGranny2Precision.Pc53)]
    public void SingletonControlsHaveExactValuesAndZeroDerivatives(SceneGranny2Precision precision)
    {
        float[] controls = [BitConverter.Int32BitsToSingle(int.MinValue), float.Epsilon, -float.Epsilon, 2];
        var curve = new SceneGrannyCurve(2, 4, [2], controls);
        var result = new Node[4];
        SceneGranny2CurveTaylor.Enclose(curve, -float.MaxValue, float.MaxValue, precision, true, result,
            TestContext.Current.CancellationToken);
        for (var lane = 0; lane < 4; lane++)
        {
            Assert.Equal(BitConverter.SingleToInt32Bits(controls[lane]),
                BitConverter.SingleToInt32Bits((float)result[lane].Value.Low));
            Assert.Equal(0, result[lane].Error);
            Assert.Equal(0, result[lane].First.Low);
            Assert.Equal(0, result[lane].Second.High);
        }
    }

    /// <summary>Invalid native domains and cancellation retain original failures and never publish partial Taylor output.</summary>
    /// <param name="quaternion">Whether to admit the numeric or quaternion source graph.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AdmissionFailuresAndCancellationPreserveDestination(bool quaternion)
    {
        var token = TestContext.Current.CancellationToken;
        var curve = new SceneGrannyCurve(1, 4, [0, 1, 2], [0, 0, 0, 1, 0, 0, 1, 0, 0, 1, 0, 0]);
        var result = Sentinels();
        Assert.Throws<ArgumentNullException>(() => SceneGranny2CurveTaylor.Enclose(null!, 0, 0,
            SceneGranny2Precision.Pc24, quaternion, result, token));
        Assert.Throws<ArgumentOutOfRangeException>(() => SceneGranny2CurveTaylor.Enclose(curve, float.NaN, 1,
            SceneGranny2Precision.Pc24, quaternion, result, token));
        Assert.Throws<ArgumentOutOfRangeException>(() => SceneGranny2CurveTaylor.Enclose(curve, 0, 1,
            (SceneGranny2Precision)(-1), quaternion, result, token));
        Assert.Throws<ArgumentException>(() => SceneGranny2CurveTaylor.Enclose(curve, 0, 1,
            SceneGranny2Precision.Pc24, quaternion, result.AsSpan(0, 3), token));
        Assert.Throws<NotSupportedException>(() => SceneGranny2CurveTaylor.Enclose(curve, 1, MathF.BitIncrement(1),
            SceneGranny2Precision.Pc24, quaternion, result, token));
        var repeated = new SceneGrannyCurve(1, 4, [0, 0, 1], [0, 0, 0, 1, 0, 0, 1, 0, 0, 1, 0, 0]);
        Assert.Throws<ArithmeticException>(() => SceneGranny2CurveTaylor.Enclose(repeated, 0, 0,
            SceneGranny2Precision.Pc24, quaternion, result, token));
        var canceled = new CancellationToken(true);
        Assert.Equal(canceled, Assert.Throws<OperationCanceledException>(() => SceneGranny2CurveTaylor.Enclose(curve, 0,
            1,
            SceneGranny2Precision.Pc24, quaternion, result, canceled)).CancellationToken);
        Assert.Equal(Sentinels(), result);
    }

    /// <summary>A known finite-endpoint curve with rejected interior PC24 arithmetic cannot gain a Taylor certificate.</summary>
    [Fact]
    public void OriginalInteriorDefinednessRefusalRemainsAuthoritative()
    {
        var duration = MathF.ScaleB(1, 73);
        var curve = new SceneGrannyCurve(2, 4, [0, 1, duration],
            [1, 0, 0, 0, 1, 0, 0, float.Epsilon, 1, 0, 0, 0], duration);
        var result = Sentinels();
        var original = new Bound[4];
        var token = TestContext.Current.CancellationToken;
        var expected = Assert.Throws<NotSupportedException>(() => SceneGranny2CurveBounds.EncloseQuaternionDefined(
            curve, 0, MathF.ScaleB(1, -100), SceneGranny2Precision.Pc24, original, token));
        var actual = Assert.Throws<NotSupportedException>(() => SceneGranny2CurveTaylor.Enclose(
            curve, 0, MathF.ScaleB(1, -100), SceneGranny2Precision.Pc24, true, result, token));
        Assert.Equal(expected.Message, actual.Message);
        Assert.Equal(Sentinels(), result);
    }

    /// <summary>Runs the existing native sampler with its exact numeric or quaternion interpretation.</summary>
    /// <param name="curve">The unchanged source curve.</param>
    /// <param name="seconds">An admitted stored source time.</param>
    /// <param name="precision">The source operation policy.</param>
    /// <param name="quaternion">The native channel interpretation.</param>
    /// <param name="destination">Four private sampled lanes.</param>
    private static void Sample(SceneGrannyCurve curve, float seconds, SceneGranny2Precision precision,
        bool quaternion, float[] destination)
    {
        if (!quaternion)
        {
            SceneGranny2NumericSampler.Sample(curve, seconds, precision, destination,
                TestContext.Current.CancellationToken);
            return;
        }

        var result =
            SceneGranny2QuaternionSampler.Sample(curve, seconds, precision, TestContext.Current.CancellationToken);
        destination[0] = result.X;
        destination[1] = result.Y;
        destination[2] = result.Z;
        destination[3] = result.W;
    }

    /// <summary>Requires a finite certificate containing one independently sampled stored result.</summary>
    /// <param name="certificate">The complete reference and runtime error.</param>
    /// <param name="actual">The native result.</param>
    private static void AssertRuntime(Node certificate, float actual)
    {
        Assert.True(certificate.IsFinite);
        Assert.InRange(actual, certificate.LowInclusive, certificate.HighInclusive);
    }

    /// <summary>Checks an independently expanded exact reference value or derivative against its interval.</summary>
    /// <param name="range">The outward reference interval.</param>
    /// <param name="value">The independent analytic value.</param>
    private static void AssertContains(Bound range, double value)
    {
        Assert.InRange(value, range.Low, range.High);
    }

    /// <summary>Creates distinguishable output sentinels for failed and partial-publication checks.</summary>
    /// <returns>Five independent exact constant certificates.</returns>
    private static Node[] Sentinels()
    {
        return [Node.Constant(101), Node.Constant(102), Node.Constant(103), Node.Constant(104), Node.Constant(105)];
    }
}
