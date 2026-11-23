// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;
using Bound = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Distinguishes complete discrete source arithmetic admission from successful-output-only ranges.</summary>
public sealed class SceneGranny2DefinedBoundsTests
{
    private static readonly int[] Degrees = [0, 1, 2];
    private static readonly bool[] Policies = [false, true];

    private static readonly (float Start, float Stop)[] OrdinaryWindows =
        [(.25f, .75f), (1.25f, 1.75f), (2.25f, 2.75f)];

    private static readonly float[] CounterexampleSamples =
        [0, float.Epsilon, 2 * float.Epsilon, MathF.ScaleB(1, -130), MathF.ScaleB(1, -110), MathF.ScaleB(1, -100)];

    /// <summary>The executed quadratic counterexample remains accepted only by the old successful-output contract in PC24.</summary>
    [Fact]
    public void UnsafePc24InteriorIsRejectedWithoutChangingLegacyBounds()
    {
        var token = TestContext.Current.CancellationToken;
        var curve = Counterexample();
        var stop = MathF.ScaleB(1, -100);
        var legacy = Sentinels();
        SceneGranny2CurveBounds.EncloseQuaternion(curve, 0, stop, SceneGranny2Precision.Pc24, legacy, token);
        for (var lane = 0; lane < 4; lane++)
        {
            Assert.True(double.IsFinite(legacy[lane].Low));
            Assert.True(double.IsFinite(legacy[lane].High));
        }

        var expected = new Quaternion(1, 0, 0, 0);
        Assert.Equal(expected, SceneGranny2QuaternionSampler.Sample(curve, 0, SceneGranny2Precision.Pc24, token));
        Assert.Equal(expected, SceneGranny2QuaternionSampler.Sample(curve, stop, SceneGranny2Precision.Pc24, token));
        Assert.Throws<ArithmeticException>(() => SceneGranny2QuaternionSampler.Sample(curve, float.Epsilon,
            SceneGranny2Precision.Pc24, token));
        var destination = Sentinels();
        AssertDomainRejected(() => SceneGranny2CurveBounds.EncloseQuaternionDefined(curve, 0, stop,
            SceneGranny2Precision.Pc24, destination, token));
        Assert.Equal(Sentinels(), destination);
        var source = Source(SceneGranny2Precision.Pc24, rotation: curve);
        var retained = SceneGranny2SrtBounds.Enclose(source, 0, stop, token);
        Assert.Equal(SceneGranny2TransformComponents.Rotation, retained.Components);
        AssertDomainRejected(() => SceneGranny2SrtBounds.EncloseDefined(source, 0, stop, token));
    }

    /// <summary>PC53 accepts the same finite quadratic domain and encloses actual subnormal-intermediate evaluations.</summary>
    [Fact]
    public void Pc53CounterexampleDomainRemainsValid()
    {
        var token = TestContext.Current.CancellationToken;
        var curve = Counterexample();
        var stop = MathF.ScaleB(1, -100);
        var destination = Sentinels();
        SceneGranny2CurveBounds.EncloseQuaternionDefined(curve, 0, stop, SceneGranny2Precision.Pc53, destination,
            token);
        var source = Source(SceneGranny2Precision.Pc53, rotation: curve);
        var frames = SceneGranny2SrtBounds.EncloseDefined(source, 0, stop, token);
        foreach (var seconds in CounterexampleSamples)
        {
            var sampled = SceneGranny2QuaternionSampler.Sample(curve, seconds, SceneGranny2Precision.Pc53, token);
            AssertQuaternionContained(sampled, destination);
            AssertFrameContained(source.SampleFrame(seconds, token), frames);
        }

        AssertExact(105, destination[4]);
    }

    /// <summary>
    ///     Ordinary varying curves retain all source degrees, zero crossings, padded windows and stored subnormal numeric
    ///     lanes.
    /// </summary>
    /// <param name="precision">The explicit native arithmetic precision.</param>
    [Theory]
    [InlineData(SceneGranny2Precision.Pc24)]
    [InlineData(SceneGranny2Precision.Pc53)]
    public void OrdinaryNumericAndQuaternionWindowsRemainAdmitted(SceneGranny2Precision precision)
    {
        var token = TestContext.Current.CancellationToken;
        foreach (var degree in Degrees)
        {
            var numeric = new SceneGrannyCurve(degree, 3, [0, 1, 2, 3],
            [
                -1, .5f, float.Epsilon, 1, -.5f, 2 * float.Epsilon, -2, 3, -3 * float.Epsilon,
                4, -2, 4 * float.Epsilon
            ], degree == 2 ? 3 : 0);
            var quaternion = new SceneGrannyCurve(degree, 4, [0, 1, 2, 3],
            [
                0, 0, 0, 1, .2f, .1f, .3f, .9f, -.1f, .3f, .2f, .85f,
                .15f, -.2f, .1f, .95f
            ], degree == 2 ? 3 : 0);
            foreach (var window in OrdinaryWindows)
            {
                var numericBounds = Sentinels();
                var quaternionBounds = Sentinels();
                SceneGranny2CurveBounds.EncloseNumericDefined(numeric, window.Start, window.Stop, precision,
                    numericBounds, token);
                SceneGranny2CurveBounds.EncloseQuaternionDefined(quaternion, window.Start, window.Stop, precision,
                    quaternionBounds, token);
                var sampled = new float[3];
                for (var sample = 0; sample <= 32; sample++)
                {
                    var seconds = (float)(window.Start + ((double)window.Stop - window.Start) * sample / 32);
                    SceneGranny2NumericSampler.Sample(numeric, seconds, precision, sampled, token);
                    for (var lane = 0; lane < sampled.Length; lane++)
                    {
                        Assert.InRange(sampled[lane], numericBounds[lane].Low, numericBounds[lane].High);
                    }

                    AssertQuaternionContained(
                        SceneGranny2QuaternionSampler.Sample(quaternion, seconds, precision, token), quaternionBounds);
                }

                AssertExact(104, numericBounds[3]);
                AssertExact(105, numericBounds[4]);
                AssertExact(105, quaternionBounds[4]);
            }
        }
    }

    /// <summary>
    ///     Actual Float32 subnormals and signed zero are admitted by both raw singleton policies at arbitrary finite
    ///     times.
    /// </summary>
    /// <param name="precision">The qualified native arithmetic precision.</param>
    [Theory]
    [InlineData(SceneGranny2Precision.Pc24)]
    [InlineData(SceneGranny2Precision.Pc53)]
    public void RawSubnormalAndSignedZeroStoresRemainExact(SceneGranny2Precision precision)
    {
        float[] controls =
            [BitConverter.Int32BitsToSingle(int.MinValue), float.Epsilon, -float.Epsilon, 2 * float.Epsilon];
        var curve = new SceneGrannyCurve(2, 4, [2], controls);
        foreach (var quaternion in Policies)
        {
            var destination = Sentinels();
            Enclose(curve, -float.MaxValue, float.MaxValue, precision, destination, quaternion,
                TestContext.Current.CancellationToken);
            for (var lane = 0; lane < controls.Length; lane++)
            {
                AssertExact(controls[lane], destination[lane]);
            }

            AssertExact(105, destination[4]);
        }
    }

    /// <summary>
    ///     Positive accumulated norms admit both normalization branches and rest-relative sign changes over real source
    ///     windows.
    /// </summary>
    /// <param name="precision">The source sampling and finalization precision.</param>
    [Theory]
    [InlineData(SceneGranny2Precision.Pc24)]
    [InlineData(SceneGranny2Precision.Pc53)]
    public void SrtNormalizationThresholdsAndSignBranchesRemainAdmitted(SceneGranny2Precision precision)
    {
        var lower = Source(precision, rotation: new SceneGrannyCurve(1, 4, [0, 1], [0, 0, 0, .8f, 0, 0, 0, .82f]));
        var upper = Source(precision, rotation: new SceneGrannyCurve(1, 4, [0, 1], [0, 0, 0, 2, 0, 0, 0, 2.02f]));
        Assert.True(StoredScalarNorm(lower, .44f) < .9f);
        Assert.True(StoredScalarNorm(lower, .46f) > .9f);
        Assert.True(StoredScalarNorm(upper, .53f) < 1.1f);
        Assert.True(StoredScalarNorm(upper, .56f) > 1.1f);
        CheckFrames(lower, .44f, .46f);
        CheckFrames(upper, .53f, .56f);
        var crossing = Source(precision,
            new SceneGrannyCurve(1, 3, [0, 1], [-1, 0, 0, 1, 0, 0]),
            new SceneGrannyCurve(1, 4, [0, 1, 2], [1, 0, 0, 1, 1, 0, 0, -1, -1, 0, 0, -1]));
        Assert.Equal(SceneGranny2QuaternionMode.RestRelative, crossing.QuaternionMode);
        var bounds = CheckFrames(crossing, .49f, .51f);
        Assert.True(bounds.Rotation[0].Low < 0);
        Assert.True(bounds.Rotation[0].High > 0);
        Assert.True(bounds.Translation[0].Low < 0);
        Assert.True(bounds.Translation[0].High > 0);
        var negativeBind = new SceneGrannySrt(Vector3.Zero, new Quaternion(0, 0, 0, -1), Matrix4x4.Identity);
        var negated = Source(precision, rotation: new SceneGrannyCurve(0, 4, [0], [0, 0, 0, .95f]), bind: negativeBind);
        var negative = CheckFrames(negated, -1, 1);
        for (var lane = 0; lane < 3; lane++)
        {
            AssertExact(BitConverter.Int32BitsToSingle(int.MinValue), negative.Rotation[lane]);
        }

        AssertExact(BitConverter.Int32BitsToSingle(-1082130774), negative.Rotation[3]);
    }

    /// <summary>
    ///     A branch-only Float32 norm store may be infinite while the retained reciprocal-root expression is fully
    ///     defined.
    /// </summary>
    /// <param name="precision">The source's extended-exponent arithmetic policy.</param>
    [Theory]
    [InlineData(SceneGranny2Precision.Pc24)]
    [InlineData(SceneGranny2Precision.Pc53)]
    public void InfiniteBranchNormStoreStillAdmitsFiniteFinalization(SceneGranny2Precision precision)
    {
        Assert.True(float.IsPositiveInfinity((float)((double)float.MaxValue * float.MaxValue)));
        var source = Source(precision, rotation: new SceneGrannyCurve(0, 4, [0], [0, 0, 0, float.MaxValue]));
        var bounds = CheckFrames(source, 0, 1);
        var actual = source.SampleFrame(.375, TestContext.Current.CancellationToken).Transform.Rotation.W;
        Assert.InRange(actual, .9999999f, 1.0000001f);
        AssertExact(actual, bounds.Rotation[3]);
    }

    /// <summary>Raw zero quaternions remain finite curve outputs but cannot establish a defined positive-norm local pose.</summary>
    [Fact]
    public void ZeroNormRequiresSeparateSrtAdmission()
    {
        var token = TestContext.Current.CancellationToken;
        var zero = new SceneGrannyCurve(0, 4, [0], [0, 0, 0, 0]);
        var raw = Sentinels();
        SceneGranny2CurveBounds.EncloseQuaternionDefined(zero, 0, 1, SceneGranny2Precision.Pc24, raw, token);
        for (var lane = 0; lane < 4; lane++)
        {
            AssertExact(0, raw[lane]);
        }

        Assert.Throws<NotSupportedException>(() => SceneGranny2SrtBounds.EncloseDefined(
            Source(SceneGranny2Precision.Pc24, rotation: zero), 0, 1, token));
    }

    /// <summary>
    ///     Invalid selectors, divisors, destinations and cancellation never replace caller-owned output with partial
    ///     proofs.
    /// </summary>
    /// <param name="quaternion">Whether to request quaternion or numeric source admission.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void InvalidInputsAndCancellationPreserveDestination(bool quaternion)
    {
        var token = TestContext.Current.CancellationToken;
        var curve = new SceneGrannyCurve(1, 4, [0, 1, 2], [0, 0, 0, 1, 0, 0, 1, 0, 0, 1, 0, 0]);
        var destination = Sentinels();
        Assert.Throws<ArgumentNullException>(() =>
            Enclose(null!, 0, 0, SceneGranny2Precision.Pc24, destination, quaternion, token));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            Enclose(curve, -1, 0, SceneGranny2Precision.Pc24, destination, quaternion, token));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            Enclose(curve, 1, 0, SceneGranny2Precision.Pc24, destination, quaternion, token));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            Enclose(curve, float.NaN, 1, SceneGranny2Precision.Pc24, destination, quaternion, token));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            Enclose(curve, 0, float.PositiveInfinity, SceneGranny2Precision.Pc24, destination, quaternion, token));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            Enclose(curve, 0, 1, (SceneGranny2Precision)(-1), destination, quaternion, token));
        Assert.Throws<ArgumentException>(() =>
            Enclose(curve, 0, 1, SceneGranny2Precision.Pc24, destination.AsSpan(0, 3), quaternion, token));
        Assert.Throws<NotSupportedException>(() =>
            Enclose(curve, 1, MathF.BitIncrement(1), SceneGranny2Precision.Pc24, destination, quaternion, token));
        var repeated = new SceneGrannyCurve(1, 4, [0, 0, 1], [0, 0, 0, 1, 0, 0, 1, 0, 0, 1, 0, 0]);
        Assert.Throws<ArithmeticException>(() =>
            Enclose(repeated, 0, 0, SceneGranny2Precision.Pc24, destination, quaternion, token));
        var canceled = new CancellationToken(true);
        Assert.Equal(canceled, Assert.Throws<OperationCanceledException>(() => Enclose(curve, 0, 1,
            SceneGranny2Precision.Pc24, destination, quaternion, canceled)).CancellationToken);
        Assert.Equal(Sentinels(), destination);
    }

    /// <summary>
    ///     Nonfinite quaternion output and canceled or invalid local-pose requests cannot publish defined-domain
    ///     evidence.
    /// </summary>
    [Fact]
    public void OverflowAndSrtFailuresRemainExplicit()
    {
        var token = TestContext.Current.CancellationToken;
        var huge = new SceneGrannyCurve(1, 4, [0, 1], [0, 0, 0, float.MaxValue, 0, 0, 0, float.MaxValue]);
        var destination = Sentinels();
        Assert.Throws<ArithmeticException>(() => SceneGranny2CurveBounds.EncloseQuaternionDefined(huge, .5f, .5f,
            SceneGranny2Precision.Pc24, destination, token));
        Assert.Equal(Sentinels(), destination);
        var source = Source(SceneGranny2Precision.Pc24, new SceneGrannyCurve(0, 3, [0, 1, 2],
            [0, 0, 0, 1, 2, 3, 4, 5, 6]));
        Assert.Throws<ArgumentNullException>(() => SceneGranny2SrtBounds.EncloseDefined(null!, 0, 1, token));
        Assert.Throws<ArgumentOutOfRangeException>(() => SceneGranny2SrtBounds.EncloseDefined(source, 1, 0, token));
        Assert.Throws<NotSupportedException>(() =>
            SceneGranny2SrtBounds.EncloseDefined(source, 1, MathF.BitIncrement(1), token));
        var canceled = new CancellationToken(true);
        Assert.Equal(canceled, Assert.Throws<OperationCanceledException>(() =>
            SceneGranny2SrtBounds.EncloseDefined(source, 0, 1, canceled)).CancellationToken);
        Assert.Equal(SceneGranny2TransformComponents.Translation, CheckFrames(source, 0, 1).Components);
    }

    /// <summary>Recreates the executed fixture whose retained w square enters the unsupported PC24 binary64-subnormal domain.</summary>
    /// <returns>The unchanged raw quadratic quaternion controls and original knot duration.</returns>
    private static SceneGrannyCurve Counterexample()
    {
        var duration = MathF.ScaleB(1, 73);
        return new SceneGrannyCurve(2, 4, [0, 1, duration],
            [1, 0, 0, 0, 1, 0, 0, float.Epsilon, 1, 0, 0, 0], duration);
    }

    /// <summary>Checks a defined local-pose range against a fixed dense set of actual source evaluations.</summary>
    /// <param name="source">The immutable qualified source.</param>
    /// <param name="start">The inclusive first source clock.</param>
    /// <param name="stop">The inclusive last source clock.</param>
    /// <returns>The complete defined-domain frame enclosure.</returns>
    private static SceneGranny2FrameBounds CheckFrames(SceneGranny2SrtCurve source, float start, float stop)
    {
        var token = TestContext.Current.CancellationToken;
        var bounds = SceneGranny2SrtBounds.EncloseDefined(source, start, stop, token);
        for (var sample = 0; sample <= 32; sample++)
        {
            var seconds = (float)(start + ((double)stop - start) * sample / 32);
            AssertFrameContained(source.SampleFrame(seconds, token), bounds);
        }

        return bounds;
    }

    /// <summary>Checks all sixteen stored source components and their retained policy metadata.</summary>
    /// <param name="frame">One actually sampled native frame.</param>
    /// <param name="bounds">The defined-domain enclosure for its window.</param>
    private static void AssertFrameContained(SceneGranny2Frame frame, SceneGranny2FrameBounds bounds)
    {
        var point = SceneGranny2FrameBounds.FromFrame(frame, TestContext.Current.CancellationToken);
        for (var lane = 0; lane < point.Lanes.Count; lane++)
        {
            Assert.InRange(point.Lanes[lane].Low, bounds.Lanes[lane].Low, bounds.Lanes[lane].High);
        }

        Assert.Equal(frame.Components, bounds.Components);
        Assert.Equal(frame.Precision, bounds.Precision);
    }

    /// <summary>Checks the actual unnormalized quaternion output against all four declared source ranges.</summary>
    /// <param name="actual">The original public sampler's result.</param>
    /// <param name="bounds">At least four component intervals.</param>
    private static void AssertQuaternionContained(Quaternion actual, Bound[] bounds)
    {
        Assert.InRange(actual.X, bounds[0].Low, bounds[0].High);
        Assert.InRange(actual.Y, bounds[1].Low, bounds[1].High);
        Assert.InRange(actual.Z, bounds[2].Low, bounds[2].High);
        Assert.InRange(actual.W, bounds[3].Low, bounds[3].High);
    }

    /// <summary>Allows either a proved unsafe source operation or a conservative inability to establish its domain.</summary>
    /// <param name="action">The defined-domain request that must refuse.</param>
    private static void AssertDomainRejected(Action action)
    {
        var error = Record.Exception(action);
        Assert.NotNull(error);
        Assert.True(error is NotSupportedException or ArithmeticException, error.ToString());
    }

    /// <summary>Routes shared atomic-admission fixtures through either public defined curve API.</summary>
    /// <param name="curve">The source curve or deliberately null input.</param>
    /// <param name="start">The inclusive first clock.</param>
    /// <param name="stop">The inclusive last clock.</param>
    /// <param name="precision">The explicit source arithmetic precision.</param>
    /// <param name="destination">Caller-owned interval storage.</param>
    /// <param name="quaternion">Whether to request quaternion normalization semantics.</param>
    /// <param name="token">The test or deliberately canceled token.</param>
    private static void Enclose(SceneGrannyCurve curve, float start, float stop, SceneGranny2Precision precision,
        Span<Bound> destination, bool quaternion, CancellationToken token)
    {
        if (quaternion)
        {
            SceneGranny2CurveBounds.EncloseQuaternionDefined(curve, start, stop, precision, destination, token);
        }
        else
        {
            SceneGranny2CurveBounds.EncloseNumericDefined(curve, start, stop, precision, destination, token);
        }
    }

    /// <summary>Observes the actual scalar quaternion's stored norm to confirm a normalization-threshold crossing.</summary>
    /// <param name="source">A source whose raw rotation has only a w component.</param>
    /// <param name="seconds">The stored source clock.</param>
    /// <returns>The norm after the explicit Float32 branch store.</returns>
    private static float StoredScalarNorm(SceneGranny2SrtCurve source, float seconds)
    {
        var raw = SceneGranny2QuaternionSampler.Sample(source.Rotation!, seconds, source.SamplingPrecision,
            TestContext.Current.CancellationToken);
        return (float)((double)raw.W * raw.W);
    }

    /// <summary>Creates unchanged optional source domains with explicit source arithmetic and bind alignment.</summary>
    /// <param name="precision">The binding and sampling precision.</param>
    /// <param name="translation">The optional raw numeric source.</param>
    /// <param name="rotation">The optional raw quaternion source.</param>
    /// <param name="bind">An optional nonidentity bind used only for source contribution policy.</param>
    /// <returns>The qualified immutable source track.</returns>
    private static SceneGranny2SrtCurve Source(SceneGranny2Precision precision, SceneGrannyCurve? translation = null,
        SceneGrannyCurve? rotation = null, SceneGrannySrt? bind = null)
    {
        return new SceneGranny2SrtCurve(bind ?? SceneGrannySrt.Identity, translation, rotation, null, precision,
            precision,
            TestContext.Current.CancellationToken);
    }

    /// <summary>Creates distinct exact values that expose both partial publication and trailing-span changes.</summary>
    /// <returns>Five independently owned sentinels.</returns>
    private static Bound[] Sentinels()
    {
        return [Bound.Exact(101), Bound.Exact(102), Bound.Exact(103), Bound.Exact(104), Bound.Exact(105)];
    }

    /// <summary>Compares exact widened Float32 endpoints, including the sign bit of zero.</summary>
    /// <param name="expected">The exact expected source output.</param>
    /// <param name="actual">The returned point interval.</param>
    private static void AssertExact(float expected, Bound actual)
    {
        var bits = BitConverter.DoubleToInt64Bits(expected);
        Assert.Equal(bits, BitConverter.DoubleToInt64Bits(actual.Low));
        Assert.Equal(bits, BitConverter.DoubleToInt64Bits(actual.High));
    }
}
