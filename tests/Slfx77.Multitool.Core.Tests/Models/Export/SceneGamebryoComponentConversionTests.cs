// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>
///     Checks analytic Gamebryo component lowering, separate source-rounding admission and unchanged source
///     ownership.
/// </summary>
public sealed class SceneGamebryoComponentConversionTests
{
    private static readonly float[] UnitTimes = [0, 1];
    private static readonly float[] PerpendicularValues = [0, 0, 0, 1, 0, 0, 1, 0];
    private static readonly double[] Amounts = [0, .001, .0625, .193, .5, .713, .9375, .999, 1];

    /// <summary>Irregular original times and negative dots retain all key components and distinct per-second span derivatives.</summary>
    [Fact]
    public void IrregularNegativeDotIntervalsRetainOriginalTimesAndKeys()
    {
        float[] times = [.125f, .5f, 1.75f];
        float[] values = [0, 0, 0, 1, .5f, .5f, .5f, -.5f, -.5f, .5f, -.5f, .5f];
        var track = Rotation(times, values);
        var analysis = Analyze(track);
        var output = Lower(track);
        Assert.Equal(3, analysis.KeyCount);
        Assert.Equal(SceneInterpolation.CubicSpline, output.Interpolation);
        Assert.Equal(times, output.Times);
        for (var key = 0; key < times.Length; key++)
        {
            Assert.Equal(values[(key * 4)..(key * 4 + 4)], output.Values[(key * 12 + 4)..(key * 12 + 8)]);
        }

        Assert.All(output.Values[..4], value => Assert.Equal(0, value));
        Assert.All(output.Values[^4..], value => Assert.Equal(0, value));
        Assert.True(output.Values[8] > 0 && output.Values[20] < 0);
        Assert.True(analysis.MinimumNorm > .1);
        Assert.InRange(analysis.MaximumAngularErrorDegrees, 0, .1);
        CheckReferenceSamples(track, output, analysis);
    }

    /// <summary>An independent Bernstein evaluation of the original analytic controls stays inside coefficient-only error.</summary>
    [Fact]
    public void AnalyticReferenceAndStoredDerivativesHaveSeparateErrorCertificate()
    {
        var track = Rotation([.13f, 3.71f], PerpendicularValues);
        var analysis = Analyze(track);
        Assert.True(analysis.MaximumComponentError > 0);
        Assert.True(analysis.MaximumComponentError < SceneGamebryoSegments.SourceRoundingRadius);
        Assert.True(analysis.MaximumAngularErrorDegrees >
                    SceneGamebryoSegments.NormalizedRoundingErrorRadians * 180 / Math.PI);
        CheckReferenceSamples(track, Lower(track), analysis);
    }

    /// <summary>Actual Core Float32 source samples validate the combined certificate without participating in admission.</summary>
    [Fact]
    public void ActualSourceSamplerRegressionIsInsideCombinedAngularAllowance()
    {
        var track = Rotation([.125f, .5f, 1.75f],
            [0, 0, 0, 1, .5f, .5f, .5f, -.5f, -.5f, .5f, -.5f, .5f]);
        var analysis = Analyze(track);
        var output = Lower(track);
        for (var span = 0; span < track.Times.Count - 1; span++)
        for (var sample = 0; sample <= 64; sample++)
        {
            var seconds =
                (float)(track.Times[span] + ((double)track.Times[span + 1] - track.Times[span]) * sample / 64);
            var amount = ((double)seconds - track.Times[span]) / ((double)track.Times[span + 1] - track.Times[span]);
            var source = ScenePoseChannel.SampleRotation(track, seconds, TestContext.Current.CancellationToken);
            double[] actual = [source.X, source.Y, source.Z, source.W];
            Assert.InRange(AngularDegrees(actual, Sample(output, span, amount)), 0,
                analysis.MaximumAngularErrorDegrees);
        }
    }

    /// <summary>A singleton stays a raw signed STEP value and receives only the final source normalization allowance.</summary>
    [Fact]
    public void SingletonRetainsRawUnitToleranceAmplitudeAndSign()
    {
        float[] values = [0, 0, 0, -1.00002f];
        var track = Rotation([-17], values);
        var analysis = Analyze(track);
        var output = Lower(track);
        Assert.Equal(1, analysis.KeyCount);
        Assert.Equal(0, analysis.MaximumComponentError);
        Assert.Equal(SceneInterpolation.Step, output.Interpolation);
        Assert.Equal(track.Times, output.Times);
        Assert.Equal(values, output.Values);
        Assert.InRange(Math.Abs((double)values[3]), analysis.MinimumNorm, analysis.MaximumNorm);
        Assert.InRange(analysis.MaximumAngularErrorDegrees, .0001, .0002);
    }

    /// <summary>Numeric conversion preserves signed time domains without inventing a controller clock or rebasing keys.</summary>
    [Fact]
    public void SignedSourceTimesArePreservedMathematically()
    {
        var track = Rotation([-7, -2, 4], [0, 0, 0, 1, 0, 0, -1, 0, 0, 0, 0, -1]);
        var analysis = Analyze(track);
        var output = Lower(track);
        Assert.Equal(track.Times, output.Times);
        Assert.Null(track.Clock);
        CheckReferenceSamples(track, output, analysis);
    }

    /// <summary>Exact antipodal zeros and near-antipodal source-rounding amplification cannot be continuously certified.</summary>
    [Fact]
    public void ZeroAndNearZeroRawPathsRefuseWithoutSignRepair()
    {
        var crossing = Rotation(UnitTimes, [0, 0, 0, 1, 0, 0, 0, -1]);
        var near = Rotation(UnitTimes, [0, 0, 0, 1, .001f, 0, 0, -.9999995f]);
        Assert.Throws<NotSupportedException>(() => Analyze(crossing));
        Assert.Throws<NotSupportedException>(() => Lower(crossing));
        Assert.Throws<NotSupportedException>(() => Analyze(near));
        Assert.Equal(-1, crossing.Values[7]);
        Assert.True(near.Values[7] < 0);
    }

    /// <summary>Every original key, including singleton and final keys, must satisfy the existing finite unit condition.</summary>
    [Fact]
    public void NonunitAndNonfiniteKeysRefuseBeforeEmission()
    {
        foreach (var value in new[] { 0f, .5f, float.NaN, float.PositiveInfinity })
        {
            Assert.Throws<InvalidDataException>(() => Analyze(Rotation([0], [0, 0, 0, value])));
            Assert.Throws<InvalidDataException>(() => Lower(Rotation([0, 1, 2],
                [0, 0, 0, 1, 0, 0, 1, 0, 0, 0, 0, value])));
        }
    }

    /// <summary>Malformed source layout and nonincreasing or nonfinite times never reach output allocation.</summary>
    [Fact]
    public void MalformedImmediateTracksRefuse()
    {
        Assert.Throws<ArgumentNullException>(() => Analyze(null!));
        Assert.Throws<InvalidDataException>(() => Analyze(Rotation([], [])));
        Assert.Throws<InvalidDataException>(() => Analyze(Rotation(UnitTimes, [0, 0, 0, 1])));
        foreach (var stop in new[] { 0f, -1f, float.NaN, float.PositiveInfinity })
        {
            Assert.Throws<InvalidDataException>(() => Analyze(Rotation([0, stop], PerpendicularValues)));
        }

        Assert.Throws<InvalidDataException>(() => Analyze(new SceneTransformTrack(0, SceneTransformProperty.Translation,
            UnitTimes, PerpendicularValues, SceneInterpolation.GamebryoCounterWarpedNlerp)));
        Assert.Throws<InvalidDataException>(() => Analyze(new SceneTransformTrack(0, SceneTransformProperty.Rotation,
            UnitTimes, PerpendicularValues, SceneInterpolation.GamebryoCounterWarpedNlerp,
            state: SceneAnimationChannelState.Constant)));
        Assert.Throws<InvalidDataException>(() => Analyze(new SceneTransformTrack(0, SceneTransformProperty.Rotation,
            UnitTimes, PerpendicularValues, SceneInterpolation.GamebryoCounterWarpedNlerp, tbcParameters: [])));
        Assert.Throws<InvalidDataException>(() => Analyze(new SceneTransformTrack(0, SceneTransformProperty.Rotation,
            UnitTimes, PerpendicularValues, SceneInterpolation.GamebryoCounterWarpedNlerp,
            gamebryoSquadPolicy: SceneGamebryoSquadPolicy.PcFloat32)));
    }

    /// <summary>All controller clocks and alternative interpolation policies, including Squad, require separate lowering.</summary>
    [Fact]
    public void ClocksAndOtherPoliciesRefuse()
    {
        foreach (var interpolation in new[]
                 {
                     SceneInterpolation.Linear, SceneInterpolation.Step, SceneInterpolation.CubicSpline,
                     SceneInterpolation.Hermite, SceneInterpolation.Tbc, SceneInterpolation.GamebryoSquad,
                     SceneInterpolation.BSpline
                 })
        {
            Assert.Throws<NotSupportedException>(() => Analyze(new SceneTransformTrack(0,
                SceneTransformProperty.Rotation,
                UnitTimes, PerpendicularValues, interpolation)));
        }

        foreach (var frequency in new[] { 0f, 1f, -1f })
        {
            Assert.Throws<NotSupportedException>(() => Analyze(new SceneTransformTrack(0,
                SceneTransformProperty.Rotation,
                UnitTimes, PerpendicularValues, SceneInterpolation.GamebryoCounterWarpedNlerp,
                new SceneAnimationClock(frequency, 0, 0, 1, SceneAnimationCycle.Clamp))));
        }
    }

    /// <summary>Overflow and nonzero underflow in Float32 per-second derivative storage refuse explicitly.</summary>
    [Fact]
    public void DerivativeRepresentationFailuresRefuse()
    {
        Assert.Throws<NotSupportedException>(() => Analyze(Rotation([0, float.Epsilon], PerpendicularValues)));
        Assert.Throws<NotSupportedException>(() => Lower(Rotation([-float.MaxValue, float.MaxValue],
            [0, 0, 0, 1, float.Epsilon, 0, 0, 1])));
    }

    /// <summary>The key budget precedes full payload validation, and cancellation precedes source access or output allocation.</summary>
    [Fact]
    public void BudgetAndCancellationArePreallocationGates()
    {
        Assert.InRange(SceneGamebryoComponentConversion.MaximumKeys, 1, 1_048_576);
        var oversized = new SceneTransformTrack(0, SceneTransformProperty.Rotation,
            Enumerable.Repeat(0f, SceneGamebryoComponentConversion.MaximumKeys + 1), [],
            SceneInterpolation.GamebryoCounterWarpedNlerp);
        Assert.Throws<NotSupportedException>(() => Analyze(oversized));
        Assert.Throws<NotSupportedException>(() => Lower(oversized));
        var canceled = new CancellationToken(true);
        Assert.Throws<OperationCanceledException>(() => SceneGamebryoComponentConversion.Analyze(null!, canceled));
        Assert.Throws<OperationCanceledException>(() =>
            SceneGamebryoComponentConversion.Lower(Rotation(UnitTimes, PerpendicularValues), canceled));
    }

    /// <summary>Independent output arrays and repeated conversions never mutate the original owned times or signed values.</summary>
    [Fact]
    public void OutputOwnershipAndRepeatedConversionPreserveSource()
    {
        var track = Rotation(UnitTimes, PerpendicularValues);
        var first = Lower(track);
        var second = Lower(track);
        Assert.NotSame(first.Times, second.Times);
        Assert.NotSame(first.Values, second.Values);
        Assert.Equal(first.Times, second.Times);
        Assert.Equal(first.Values, second.Values);
        first.Times[0] = 9;
        first.Values[4] = -7;
        Assert.Equal(UnitTimes, track.Times);
        Assert.Equal(PerpendicularValues, track.Values);
        Assert.Equal(0, second.Times[0]);
        Assert.Equal(0, second.Values[4]);
    }

    /// <summary>A valid finite nonunit keyed fallback stays raw and does not replace the ordinary unit source keys.</summary>
    [Fact]
    public void NonunitKeyedFallbackIsRetainedWithoutAffectingConversion()
    {
        float[] fallback = [0, 0, 0, -3];
        var track = new SceneTransformTrack(0, SceneTransformProperty.Rotation, UnitTimes, PerpendicularValues,
            SceneInterpolation.GamebryoCounterWarpedNlerp, staticValue: fallback);
        var baseline = Lower(Rotation(UnitTimes, PerpendicularValues));
        var output = Lower(track);
        Assert.Equal(baseline.Values, output.Values);
        Assert.Equal(fallback, track.StaticValue);
        Assert.Throws<InvalidDataException>(() => Analyze(new SceneTransformTrack(0, SceneTransformProperty.Rotation,
            UnitTimes, PerpendicularValues, SceneInterpolation.GamebryoCounterWarpedNlerp, staticValue: [0, 0, 0, 0])));
    }

    /// <summary>Constructs a node-zero rotation track with the Gamebryo counter-warped nlerp policy.</summary>
    /// <param name="times">The source key times.</param>
    /// <param name="values">The key-major quaternion components.</param>
    /// <returns>The source track used by analysis and lowering checks.</returns>
    private static SceneTransformTrack Rotation(IEnumerable<float> times, IEnumerable<float> values)
    {
        return new SceneTransformTrack(0, SceneTransformProperty.Rotation, times, values,
            SceneInterpolation.GamebryoCounterWarpedNlerp);
    }

    /// <summary>Runs Gamebryo component analysis with the current test cancellation token.</summary>
    /// <param name="track">The rotation track to analyze.</param>
    /// <returns>The key count, norm bounds and component/angular error bounds reported by the production analyzer.</returns>
    private static (int KeyCount, double MinimumNorm, double MaximumNorm, double MaximumComponentError,
        double MaximumAngularErrorDegrees) Analyze(SceneTransformTrack track)
    {
        return SceneGamebryoComponentConversion.Analyze(track, TestContext.Current.CancellationToken);
    }

    /// <summary>Lowers the Gamebryo rotation track with the current test cancellation token.</summary>
    /// <param name="track">The source rotation track.</param>
    /// <returns>The produced component key arrays and interpolation declaration.</returns>
    private static (float[] Times, float[] Values, SceneInterpolation Interpolation) Lower(SceneTransformTrack track)
    {
        return SceneGamebryoComponentConversion.Lower(track, TestContext.Current.CancellationToken);
    }

    /// <summary>
    ///     Uses independent polynomial arithmetic solely as regression validation of a previously completed analytic
    ///     proof.
    /// </summary>
    private static void CheckReferenceSamples(SceneTransformTrack track,
        (float[] Times, float[] Values, SceneInterpolation Interpolation) output,
        (int KeyCount, double MinimumNorm, double MaximumNorm, double MaximumComponentError, double
            MaximumAngularErrorDegrees) analysis)
    {
        var controls = new double[16];
        var errors = new double[16];
        for (var span = 0; span < track.Times.Count - 1; span++)
        {
            SceneGamebryoSegments.GetCubicBezierSpan(track, span, controls, errors,
                TestContext.Current.CancellationToken);
            foreach (var amount in Amounts)
            {
                var remaining = 1 - amount;
                var reference = new double[4];
                for (var component = 0; component < 4; component++)
                {
                    reference[component] = remaining * remaining * remaining * controls[component] +
                                           3 * remaining * remaining * amount * controls[4 + component] +
                                           3 * remaining * amount * amount * controls[8 + component] +
                                           amount * amount * amount * controls[12 + component];
                }

                var destination = Sample(output, span, amount);
                Assert.InRange(Norm(reference), analysis.MinimumNorm, analysis.MaximumNorm);
                Assert.InRange(Distance(reference, destination), 0, analysis.MaximumComponentError + 1e-14);
                Assert.InRange(AngularDegrees(reference, destination), 0, analysis.MaximumAngularErrorDegrees);
            }
        }
    }

    /// <summary>Evaluates destination triples in the Hermite basis without calling source or destination samplers.</summary>
    private static double[] Sample((float[] Times, float[] Values, SceneInterpolation Interpolation) curve, int span,
        double amount)
    {
        var squared = amount * amount;
        var cubed = squared * amount;
        var duration = (double)curve.Times[span + 1] - curve.Times[span];
        var result = new double[4];
        for (var component = 0; component < 4; component++)
        {
            result[component] = (2 * cubed - 3 * squared + 1) * curve.Values[span * 12 + 4 + component] +
                                (-2 * cubed + 3 * squared) * curve.Values[(span + 1) * 12 + 4 + component] +
                                (cubed - 2 * squared + amount) * duration * curve.Values[span * 12 + 8 + component] +
                                (cubed - squared) * duration * curve.Values[(span + 1) * 12 + component];
        }

        return result;
    }

    /// <summary>Computes the Euclidean norm of an independent reference vector.</summary>
    /// <param name="values">The reference components to square and sum.</param>
    /// <returns>The square root of their squared sum.</returns>
    private static double Norm(double[] values)
    {
        return Math.Sqrt(values.Sum(value => value * value));
    }

    /// <summary>Computes Euclidean distance over the first four components of two reference quaternion vectors.</summary>
    /// <param name="first">The first vector, containing at least four components.</param>
    /// <param name="last">The second vector, containing at least four components.</param>
    /// <returns>The component-space distance without normalization or sign adjustment.</returns>
    private static double Distance(double[] first, double[] last)
    {
        var squared = 0d;
        for (var component = 0; component < 4; component++)
        {
            squared += Math.Pow(first[component] - last[component], 2);
        }

        return Math.Sqrt(squared);
    }

    /// <summary>Computes normalized orientation differences through a stable small quaternion chord.</summary>
    private static double AngularDegrees(double[] first, double[] last)
    {
        var firstNorm = Norm(first);
        var lastNorm = Norm(last);
        var squared = 0d;
        for (var component = 0; component < 4; component++)
        {
            var difference = first[component] / firstNorm - last[component] / lastNorm;
            squared += difference * difference;
        }

        return 4 * Math.Asin(Math.Min(1, Math.Sqrt(squared) / 2)) * 180 / Math.PI;
    }
}
