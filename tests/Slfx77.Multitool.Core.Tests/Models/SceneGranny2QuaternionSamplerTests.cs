// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks retained Granny 2 quaternion curves against independent native outputs and source ownership rules.</summary>
public sealed class SceneGranny2QuaternionSamplerTests
{
    private static readonly int[] TinyLinearNativeBits = [71362, 0, 0, 1065353216];

    /// <summary>Exact native degree-one outputs retain the approximate quaternion step and its Float32 stores.</summary>
    /// <param name="z">The second raw control's z component.</param>
    /// <param name="w">The second raw control's w component.</param>
    /// <param name="seconds">The source time between knots zero and one.</param>
    /// <param name="expectedZ">The native output z bits.</param>
    /// <param name="expectedW">The native output w bits.</param>
    [Theory]
    [InlineData(.099833414f, .9950042f, .5f, 1028437717, 1065332210)]
    [InlineData(.47942555f, .87758255f, .5f, 1048377964, 1064808332)]
    [InlineData(1f, 6.123032e-17f, .25f, 1050148864, 1063518208)]
    [InlineData(1f, 6.123032e-17f, .5f, 1059061760, 1059061760)]
    [InlineData(1f, 6.123032e-17f, .75f, 1063518208, 1050148864)]
    [InlineData(1f, 6.123032e-17f, 1f, 1065353216, 613232640)]
    public void Pc53LinearSamplesMatchNativeBits(float z, float w, float seconds, int expectedZ, int expectedW)
    {
        // LcpNativeRotation02/samples.json: exact Granny 2.4.0.10 DLL SHA256
        // bf8352a753a7b769faa3fdd4b10ed1b95bf5de2b5432ff5c097a7d87bfb6fb33, PC53 degree-one export.
        var curve = new SceneGrannyCurve(1, 4, [0, 1], [0, 0, 0, 1, 0, 0, z, w]);
        var actual = Sample(curve, seconds, SceneGranny2Precision.Pc53);
        Assert.Equal(new[] { 0, 0, expectedZ, expectedW }, Bits(actual));
    }

    /// <summary>Nonuniform native quadratic outputs distinguish precision modes at open-prefix and exact-knot boundaries.</summary>
    /// <param name="precision">The precision explicitly set by the independent native probe.</param>
    /// <param name="seconds">The original Float32 source time.</param>
    /// <param name="expectedX">The native output x bits.</param>
    /// <param name="expectedY">The native output y bits.</param>
    /// <param name="expectedZ">The native output z bits.</param>
    /// <param name="expectedW">The native output w bits.</param>
    [Theory]
    [InlineData(SceneGranny2Precision.Pc24, .31f, 1009661335, 1018049943, 1023584305, 1065338742)]
    [InlineData(SceneGranny2Precision.Pc53, .31f, 1009661334, 1018049942, 1023584305, 1065338743)]
    [InlineData(SceneGranny2Precision.Pc24, .7f, 1029736715, 1038125323, 1042835145, 1064988029)]
    [InlineData(SceneGranny2Precision.Pc53, .7f, 1029736714, 1038125322, 1042835144, 1064988029)]
    [InlineData(SceneGranny2Precision.Pc24, 1.3f, 1040286020, 1043505318, 1051162268, 1064012578)]
    [InlineData(SceneGranny2Precision.Pc53, 1.3f, 1040286021, 1043505318, 1051162268, 1064012578)]
    public void NonuniformQuadraticSamplesMatchNativeBits(SceneGranny2Precision precision, float seconds,
        int expectedX, int expectedY, int expectedZ, int expectedW)
    {
        // LcpNativeRotationWindows01/samples.json, cases 3 and 8: independent EvaluateCurveAtT outputs.
        var curve = new SceneGrannyCurve(2, 4, [0, .7f, 1.3f, 3],
        [
            0, 0, 0, 1, .1f, .2f, .3f, .92736185f, .2f, .1f, .4f, .88881946f,
            .3f, .15f, .2f, .92059761f
        ], 3);
        Assert.Equal(new[] { expectedX, expectedY, expectedZ, expectedW }, Bits(Sample(curve, seconds, precision)));
    }

    /// <summary>
    ///     A native intermediate smaller than the Float32 exponent range survives until a later multiplication restores
    ///     it.
    /// </summary>
    /// <param name="precision">The explicit x87 significand precision, independently of its exponent range.</param>
    [Theory]
    [InlineData(SceneGranny2Precision.Pc24)]
    [InlineData(SceneGranny2Precision.Pc53)]
    public void TinyLinearRatioRetainsTheNativeIntermediateExponent(SceneGranny2Precision precision)
    {
        // LcpNativeRotationWindows01/samples.json, cases 4 and 9. Storing the ratio as Float32 would lose x entirely.
        var curve = new SceneGrannyCurve(1, 4, [0, 1e30f], [0, 0, 0, 1, 1e30f, 0, 0, 1]);
        Assert.Equal(TinyLinearNativeBits, Bits(Sample(curve, 1e-40f, precision)));
    }

    /// <summary>
    ///     The half-turn midpoint preserves native amplitude instead of becoming an exactly normalized or spherical
    ///     blend.
    /// </summary>
    /// <param name="precision">The explicitly selected arithmetic precision.</param>
    [Theory]
    [InlineData(SceneGranny2Precision.Pc24)]
    [InlineData(SceneGranny2Precision.Pc53)]
    public void MidpointDoesNotAcquireAnExactNormalization(SceneGranny2Precision precision)
    {
        var curve = new SceneGrannyCurve(1, 4, [0, 1], [0, 0, 0, 1, 0, 0, 1, 6.123032e-17f]);
        var actual = Sample(curve, .5f, precision);
        Assert.Equal(new Quaternion(0, 0, .625f, .625f), actual);
        Assert.NotEqual(Quaternion.Normalize(new Quaternion(0, 0, .5f, .5f)), actual);
    }

    /// <summary>Degree-zero copies the selected raw tuple with inclusive ties and a minimum selected index of one.</summary>
    /// <param name="precision">The explicit precision, which cannot change a raw copy.</param>
    [Theory]
    [InlineData(SceneGranny2Precision.Pc24)]
    [InlineData(SceneGranny2Precision.Pc53)]
    public void DegreeZeroPreservesRawBitsAndInclusiveSelection(SceneGranny2Precision precision)
    {
        // Selection and raw magnitudes agree with LcpNativeRotationWindows01 cases 0 and 5;
        // the negative-zero lane additionally checks the raw-copy contract.
        var negativeZero = BitConverter.Int32BitsToSingle(int.MinValue);
        var curve = new SceneGrannyCurve(0, 4, [0, 1, 2],
            [1, 0, 0, 0, negativeZero, 2, -3, 4, 5, -6, 7, -8]);
        var middle = Bits(new Quaternion(negativeZero, 2, -3, 4));
        var last = Bits(new Quaternion(5, -6, 7, -8));
        Assert.Equal(middle, Bits(Sample(curve, 0, precision)));
        Assert.Equal(middle, Bits(Sample(curve, 1, precision)));
        Assert.Equal(last, Bits(Sample(curve, MathF.BitIncrement(1), precision)));
        Assert.Equal(last, Bits(Sample(curve, 2, precision)));
    }

    /// <summary>
    ///     A singleton bypasses interpolation and normalization at every finite time, irrespective of its retained
    ///     degree.
    /// </summary>
    /// <param name="degree">The retained polynomial degree.</param>
    /// <param name="precision">The explicitly selected arithmetic precision.</param>
    [Theory]
    [InlineData(0, SceneGranny2Precision.Pc24)]
    [InlineData(1, SceneGranny2Precision.Pc24)]
    [InlineData(2, SceneGranny2Precision.Pc24)]
    [InlineData(0, SceneGranny2Precision.Pc53)]
    [InlineData(1, SceneGranny2Precision.Pc53)]
    [InlineData(2, SceneGranny2Precision.Pc53)]
    public void SingletonCopiesUnchangedAtAnyFiniteTime(int degree, SceneGranny2Precision precision)
    {
        var negativeZero = BitConverter.Int32BitsToSingle(int.MinValue);
        var curve = new SceneGrannyCurve(degree, 4, [2], [negativeZero, 2, -3, 4]);
        var expected = Bits(new Quaternion(negativeZero, 2, -3, 4));
        Assert.Equal(expected, Bits(Sample(curve, -float.MaxValue, precision)));
        Assert.Equal(expected, Bits(Sample(curve, 2, precision)));
        Assert.Equal(expected, Bits(Sample(curve, float.MaxValue, precision)));
    }

    /// <summary>Open boundary windows align copied quaternions while interior controls retain their authored signs.</summary>
    /// <param name="precision">The explicit precision; the independently derived fixture uses exact dyadic arithmetic.</param>
    [Theory]
    [InlineData(SceneGranny2Precision.Pc24)]
    [InlineData(SceneGranny2Precision.Pc53)]
    public void BoundaryAlignmentDoesNotRewriteInteriorControls(SceneGranny2Precision precision)
    {
        // LcpNativeRotationWindows01 cases 2 and 7 independently confirm these boundary and interior values.
        float[] knots = [0, 1, 2, 3];
        float[] controls = [0, 0, 0, 1, 0, 0, 0, -1, 0, 0, 0, -1, 0, 0, 0, -1];
        var curve = new SceneGrannyCurve(2, 4, knots, controls, 3);
        var retainedBits = curve.ControlPoints.Select(BitConverter.SingleToInt32Bits).ToArray();
        // The payload owns the input. Boundary sampling must also keep its own sign changes private.
        knots[1] = 99;
        controls[7] = 99;
        Assert.Equal(Quaternion.Identity, Sample(curve, .5f, precision));
        Assert.Equal(Quaternion.Identity, Sample(curve, 1, precision));
        Assert.Equal(new Quaternion(0, 0, 0, -.9140625f), Sample(curve, 1.5f, precision));
        Assert.Equal(new Quaternion(0, 0, 0, -1), Sample(curve, 2, precision));
        Assert.Equal(new Quaternion(0, 0, 0, -1), Sample(curve, 2.5f, precision));
        Assert.Equal(Quaternion.Identity, Sample(curve, .5f, precision));
        Assert.Equal(new[] { 0f, 1, 2, 3 }, curve.Times);
        Assert.Equal(retainedBits, curve.ControlPoints.Select(BitConverter.SingleToInt32Bits).ToArray());
    }

    /// <summary>The open terminal window uses repeated source knots independently of the payload's legacy duration.</summary>
    /// <param name="precision">The explicitly selected arithmetic precision.</param>
    [Theory]
    [InlineData(SceneGranny2Precision.Pc24)]
    [InlineData(SceneGranny2Precision.Pc53)]
    public void OpenTerminalPaddingDoesNotExecuteLegacyDuration(SceneGranny2Precision precision)
    {
        float[] controls = [0, 0, 0, 1, 0, 0, 1, 0, 0, 0, 1, 0];
        var ordinaryDuration = new SceneGrannyCurve(2, 4, [0, 1, 2], controls, 2);
        var unrelatedDuration = new SceneGrannyCurve(2, 4, [0, 1, 2], controls, 999);
        Assert.Equal(new Quaternion(0, 0, 1, 0), Sample(ordinaryDuration, 2, precision));
        Assert.Equal(Bits(Sample(ordinaryDuration, 1.5f, precision)),
            Bits(Sample(unrelatedDuration, 1.5f, precision)));
        Assert.Equal(new Quaternion(0, 0, 1, 0), Sample(unrelatedDuration, 2, precision));
    }

    /// <summary>
    ///     Multicontrol sampling rejects times outside the qualified noncycling domain instead of clamping or
    ///     extrapolating.
    /// </summary>
    /// <param name="degree">The raw source degree.</param>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void OutsideSourceDomainIsRejected(int degree)
    {
        var curve = new SceneGrannyCurve(degree, 4, [-2, 3], [0, 0, 0, 1, 0, 0, 1, 0], degree == 2 ? 3 : 0);
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            Sample(curve, MathF.BitDecrement(-2), SceneGranny2Precision.Pc53));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            Sample(curve, MathF.BitIncrement(3), SceneGranny2Precision.Pc53));
    }

    /// <summary>Duplicate knots cannot replace a required native zero divisor with a held control or invented coefficient.</summary>
    /// <param name="degree">The degree containing a required interpolation divisor.</param>
    /// <param name="precision">The explicitly selected arithmetic precision.</param>
    [Theory]
    [InlineData(1, SceneGranny2Precision.Pc24)]
    [InlineData(2, SceneGranny2Precision.Pc24)]
    [InlineData(1, SceneGranny2Precision.Pc53)]
    [InlineData(2, SceneGranny2Precision.Pc53)]
    public void ZeroRequiredDivisorIsRejected(int degree, SceneGranny2Precision precision)
    {
        var curve = new SceneGrannyCurve(degree, 4, [0, 0, 1],
            [0, 0, 0, 1, 0, 0, 1, 0, 0, 1, 0, 0], degree == 2 ? 1 : 0);
        Assert.Throws<ArithmeticException>(() => Sample(curve, 0, precision));
    }

    /// <summary>Finite raw controls whose native quaternion step overflows cannot publish a nonfinite quaternion.</summary>
    /// <param name="precision">The explicitly selected arithmetic precision.</param>
    [Theory]
    [InlineData(SceneGranny2Precision.Pc24)]
    [InlineData(SceneGranny2Precision.Pc53)]
    public void NonfiniteArithmeticIsRejected(SceneGranny2Precision precision)
    {
        var curve = new SceneGrannyCurve(1, 4, [0, 1],
            [0, 0, 0, float.MaxValue, 0, 0, 0, float.MaxValue]);
        Assert.Throws<ArithmeticException>(() => Sample(curve, .5f, precision));
        Assert.Equal(float.MaxValue, curve.ControlPoints[3]);
        Assert.Equal(float.MaxValue, curve.ControlPoints[7]);
    }

    /// <summary>
    ///     Invalid source width, precision and time are rejected even when a singleton could otherwise return
    ///     immediately.
    /// </summary>
    [Fact]
    public void InvalidArgumentsCannotBypassSingletonValidation()
    {
        var singleton = new SceneGrannyCurve(0, 4, [0], [0, 0, 0, 1]);
        var numeric = new SceneGrannyCurve(0, 3, [0], [1, 2, 3]);
        Assert.Throws<ArgumentNullException>(() => Sample(null!, 0, SceneGranny2Precision.Pc53));
        Assert.Throws<ArgumentException>(() => Sample(numeric, 0, SceneGranny2Precision.Pc53));
        Assert.Throws<ArgumentOutOfRangeException>(() => Sample(singleton, 0, (SceneGranny2Precision)(-1)));
        Assert.Throws<ArgumentOutOfRangeException>(() => Sample(singleton, float.NaN, SceneGranny2Precision.Pc53));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            Sample(singleton, float.PositiveInfinity, SceneGranny2Precision.Pc53));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            Sample(singleton, float.NegativeInfinity, SceneGranny2Precision.Pc53));
    }

    /// <summary>Preexisting cancellation is observed before both raw copying and interpolated boundary sampling.</summary>
    /// <param name="singleton">Whether the curve takes the single-control copy path.</param>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void CancellationPreventsSampling(bool singleton)
    {
        var curve = singleton
            ? new SceneGrannyCurve(2, 4, [0], [0, 0, 0, 1])
            : new SceneGrannyCurve(2, 4, [0, 1], [0, 0, 0, 1, 0, 0, 0, -1], 1);
        var retained = curve.ControlPoints.ToArray();
        Assert.Throws<OperationCanceledException>(() => SceneGranny2QuaternionSampler.Sample(curve, 0,
            SceneGranny2Precision.Pc53, new CancellationToken(true)));
        Assert.Equal(retained, curve.ControlPoints);
    }

    /// <summary>Samples one fixture through the public policy with the test's cancellation token.</summary>
    /// <param name="curve">The immutable raw source controls.</param>
    /// <param name="seconds">The explicit source time.</param>
    /// <param name="precision">The selected native arithmetic precision.</param>
    /// <returns>The complete quaternion without further normalization.</returns>
    private static Quaternion Sample(SceneGrannyCurve curve, float seconds, SceneGranny2Precision precision)
    {
        return SceneGranny2QuaternionSampler.Sample(curve, seconds, precision, TestContext.Current.CancellationToken);
    }

    /// <summary>Exposes all four stored lanes for exact native and signed-zero comparisons.</summary>
    /// <param name="value">The sampled or independently expected quaternion.</param>
    /// <returns>The four Float32 bit patterns in source component order.</returns>
    private static int[] Bits(Quaternion value)
    {
        return
        [
            BitConverter.SingleToInt32Bits(value.X), BitConverter.SingleToInt32Bits(value.Y),
            BitConverter.SingleToInt32Bits(value.Z), BitConverter.SingleToInt32Bits(value.W)
        ];
    }
}
