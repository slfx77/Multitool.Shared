// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;

namespace Slfx77.Multitool.Media.Blender.Tests;

/// <summary>Checks source-independent emitted matrix evidence and compatibility with the qualified Granny 1 wrapper.</summary>
public sealed class BlendMatrixDestinationTests
{
    private static readonly float[] UnitTimes = [0, 1];
    private static readonly float[] UnitTranslations = [0, 1];
    private static readonly float[] LargeTranslations = [-100000000, 100000000];
    private static readonly float[] StepTimes = [0, 1, 2];
    private static readonly float[] StepTranslations = [0, 10, 20];
    private static readonly float[] DenseTimes = [0, .000001f, .000002f, .000003f, .000004f];
    private static readonly float[] DenseTranslations = [0, 10, -10, 20, 0];

    /// <summary>The unchanged G1 wrapper uses exactly the same emitted buffers and independent destination charges.</summary>
    /// <param name="interpolation">The admitted input layout, including existing cubic-to-chord preparation.</param>
    [Theory]
    [InlineData(SceneInterpolation.Linear)]
    [InlineData(SceneInterpolation.Step)]
    [InlineData(SceneInterpolation.CubicSpline)]
    public void GrannyWrapperRetainsDestinationNumerics(SceneInterpolation interpolation)
    {
        var token = TestContext.Current.CancellationToken;
        var values = interpolation == SceneInterpolation.CubicSpline ? Cubic(1) : Matrices(UnitTranslations);
        var source = Source();
        var old = BlendGrannySrtDestinationCertificate.Prepare(source, UnitTimes, values, interpolation, null, .125,
            token, 1024);
        var actual = BlendMatrixDestinationCertificate.Prepare(UnitTimes, values, interpolation, null, token, 1024);
        Assert.Equal(old.Times, actual.Times);
        Assert.Equal(old.Values, actual.Values);
        Assert.Equal(old.SegmentInterpolations, actual.SegmentInterpolations);
        Assert.Equal(old.ChordAbsoluteError, actual.ChordAbsoluteError);
        Assert.Equal(old.EvaluationAbsoluteError, actual.EvaluationAbsoluteError);
        Assert.Equal(old.SnapAbsoluteError, actual.SnapAbsoluteError);
        Assert.Equal(old.MaximumPlaybackTimeErrorSeconds, actual.MaximumPlaybackTimeErrorSeconds);
        Assert.Equal(old.Magnitude, Math.Max(source.Magnitude, actual.Magnitude));
        for (var lane = 0; lane < 16; lane++)
        {
            Assert.Equal(old.RuntimeLocalEnvelope.Components[lane].Low,
                actual.RuntimeLocalEnvelope.Components[lane].Low);
            Assert.Equal(old.RuntimeLocalEnvelope.Components[lane].High,
                actual.RuntimeLocalEnvelope.Components[lane].High);
        }

        Assert.True(old.CompleteAbsoluteLocalError >= .125 + actual.EvaluationAbsoluteError + actual.SnapAbsoluteError);
    }

    /// <summary>Source-independent cubic evidence measures chord loss while the G1 wrapper retains its own acceptance limit.</summary>
    [Fact]
    public void CubicLossIsMeasuredWithoutInventingSourceAcceptance()
    {
        var token = TestContext.Current.CancellationToken;
        var values = Cubic(100);
        var result = BlendMatrixDestinationCertificate.Prepare(UnitTimes, values, SceneInterpolation.CubicSpline,
            null, token);
        Assert.True(result.ChordAbsoluteError / result.Magnitude > 1e-6);
        Assert.Equal(SceneInterpolation.Linear, Assert.Single(result.SegmentInterpolations));
        Assert.Throws<NotSupportedException>(() => BlendGrannySrtDestinationCertificate.Prepare(Source(), UnitTimes,
            values, SceneInterpolation.CubicSpline, null, 0, token));
        var narrow = result.Enclose(.5f, .5f, token).Components[12];
        Assert.InRange(.5, narrow.Low, narrow.High);
        Assert.True(narrow.High - narrow.Low < .001); // Original cubic overshoot is not a destination runtime value.
    }

    /// <summary>Common-window bounds narrow the full hull and cover independent Float32 evaluation schedules.</summary>
    [Fact]
    public void LinearWindowCoversNativeEvaluationWithoutAWholeClipHull()
    {
        var token = TestContext.Current.CancellationToken;
        var result = BlendMatrixDestinationCertificate.Prepare(UnitTimes, Matrices(LargeTranslations),
            SceneInterpolation.Linear, null, token);
        var window = result.Enclose(.25f, .75f, token);
        Assert.True(result.EvaluationAbsoluteError > 0);
        Assert.True(result.SnapAbsoluteError > 0);
        Assert.True(window.Components[12].Low > -51000000);
        Assert.True(window.Components[12].High < 51000000);
        for (var index = 0; index <= 64; index++)
        {
            var seconds = .25f + index / 128f;
            var time = seconds * 32;
            var change = LargeTranslations[1] - LargeTranslations[0];
            var productFirst = LargeTranslations[0] + change * time / 32;
            var quotientFirst = LargeTranslations[0] + change * (time / 32);
            Assert.InRange(productFirst, window.Components[12].Low, window.Components[12].High);
            Assert.InRange(quotientFirst, window.Components[12].Low, window.Components[12].High);
        }

        for (var lane = 3; lane < 16; lane += 4)
        {
            Assert.Equal(lane == 15 ? 1 : 0, window.Components[lane].Low);
            Assert.Equal(lane == 15 ? 1 : 0, window.Components[lane].High);
        }
    }

    /// <summary>
    ///     A point just before a STEP fuzzy-matches the right key as Blender 5.1.1 does; distant held windows remain
    ///     exact.
    /// </summary>
    [Fact]
    public void StepWindowsIncludeFuzzyMatchesAndEndpointHolds()
    {
        var token = TestContext.Current.CancellationToken;
        var result = BlendMatrixDestinationCertificate.Prepare(StepTimes, Matrices(StepTranslations),
            SceneInterpolation.Step, null, token, 4);
        // The native search certainly matches frame 32 from 2^-24 s earlier and returns the stored key alone.
        var seconds = MathF.BitDecrement(1);
        var boundary = result.Enclose(seconds, seconds, token).Components[12];
        Assert.Equal(10, boundary.Low);
        Assert.Equal(10, boundary.High);
        var band = result.Enclose(.9999969f, .9999969f, token).Components[12];
        Assert.InRange(0, band.Low, band.High);
        Assert.InRange(10, band.Low, band.High);
        Assert.True(result.SnapAbsoluteError >= 10);
        Assert.Equal(0, result.EvaluationAbsoluteError);
        var held = result.Enclose(1.25f, 1.75f, token).Components[12];
        Assert.Equal(10, held.Low);
        Assert.Equal(10, held.High);
        var tail = result.Enclose(3, 4, token).Components[12];
        Assert.Equal(20, tail.Low);
        Assert.Equal(20, tail.High);
        var cluster = BlendMatrixDestinationCertificate.Prepare(DenseTimes, Matrices(DenseTranslations),
            SceneInterpolation.Step, null, token).Enclose(.000002f, .000002f, token).Components[12];
        Assert.InRange(-10, cluster.Low, cluster.High);
        Assert.InRange(20, cluster.Low, cluster.High);
    }

    /// <summary>Owned controls retain signed-zero bits and tiny spans; direct subnormal values include possible flushing.</summary>
    [Fact]
    public void OwnedKeysRetainOriginalBitsAndTinySpanSemantics()
    {
        var token = TestContext.Current.CancellationToken;
        float[] times = [0, float.Epsilon];
        var values = Matrices(UnitTranslations);
        values[0] = BitConverter.Int32BitsToSingle(int.MinValue);
        var result = BlendMatrixDestinationCertificate.Prepare(times, values, SceneInterpolation.Linear, null, token);
        times[1] = 9;
        values[0] = 9;
        Assert.Equal(float.Epsilon, result.Times[1]);
        Assert.Equal(int.MinValue, BitConverter.SingleToInt32Bits(result.Values[0]));
        Assert.Equal(0, result.EvaluationAbsoluteError);
        Assert.True(result.SnapAbsoluteError >= 1);
        var window = result.Enclose(0, 0, token).Components[12];
        Assert.InRange(0, window.Low, window.High);
        Assert.InRange(1, window.Low, window.High);
        values = Matrices(UnitTranslations);
        values[12] = values[28] = float.Epsilon;
        var flushed =
            BlendMatrixDestinationCertificate.Prepare(UnitTimes, values, SceneInterpolation.Step, null, token);
        Assert.Equal(BlendGrannySrtDestinationArithmetic.MinimumNormal, flushed.EvaluationAbsoluteError);
        var flushWindow = flushed.Enclose(.5f, .5f, token).Components[12];
        Assert.InRange(0, flushWindow.Low, flushWindow.High);
        Assert.InRange(float.Epsilon, flushWindow.Low, flushWindow.High);
    }

    /// <summary>Malformed controls, unproved arithmetic, invalid windows and cancellation publish no result.</summary>
    [Fact]
    public void NonfiniteInvalidAndCanceledInputsRefuse()
    {
        var token = TestContext.Current.CancellationToken;
        var values = Matrices(UnitTranslations);
        values[12] = float.NaN;
        Assert.Throws<NotSupportedException>(() => BlendMatrixDestinationCertificate.Prepare(UnitTimes, values,
            SceneInterpolation.Linear, null, token));
        Assert.True(float.IsNaN(values[12]));
        values[12] = -float.MaxValue;
        values[28] = float.MaxValue;
        Assert.Throws<NotSupportedException>(() => BlendMatrixDestinationCertificate.Prepare(UnitTimes, values,
            SceneInterpolation.Linear, null, token));
        values = Matrices(UnitTranslations);
        Assert.Throws<NotSupportedException>(() => BlendMatrixDestinationCertificate.Prepare(UnitTimes, values,
            SceneInterpolation.Linear, null, token, .5f));
        Assert.Throws<NotSupportedException>(() => BlendMatrixDestinationCertificate.Prepare(UnitTimes, values,
            SceneInterpolation.Linear, null, token, float.PositiveInfinity));
        var result =
            BlendMatrixDestinationCertificate.Prepare(UnitTimes, values, SceneInterpolation.Linear, null, token);
        Assert.Throws<ArgumentOutOfRangeException>(() => result.Enclose(-1, 1, token));
        Assert.Throws<ArgumentOutOfRangeException>(() => result.Enclose(float.NaN, 1, token));
        Assert.Throws<ArgumentOutOfRangeException>(() => result.Enclose(0, 2, token));
        Assert.Throws<ArgumentOutOfRangeException>(() => result.Enclose(1, 0, token));
        var canceled = new CancellationToken(true);
        Assert.Throws<OperationCanceledException>(() => BlendMatrixDestinationCertificate.Prepare(UnitTimes, values,
            SceneInterpolation.Linear, null, canceled));
        Assert.Throws<OperationCanceledException>(() => result.Enclose(0, 1, canceled));
    }

    /// <summary>Obtains an actual G1 source certificate solely to exercise the existing compatibility wrapper.</summary>
    private static SceneGranny1SrtComponentConversionResult Source()
    {
        var token = TestContext.Current.CancellationToken;
        var raw = new SceneGranny1SrtCurve(SceneGrannySrt.Identity,
            new SceneGrannyCurve(0, 3, [0], [0, 0, 0]), null, cancellationToken: token);
        var clip = new SceneAnimation("source", [], matrixTracks: [new SceneMatrixTrack(0, raw)], durationSeconds: 1);
        return BlendAnimationGrannySrtCurves.Source(Assert.Single(BlendAnimationCurves.Enumerate(clip)), token);
    }

    /// <summary>Independently packs affine translation keys without using destination preparation.</summary>
    private static float[] Matrices(float[] translations)
    {
        var values = new float[translations.Length * 16];
        for (var key = 0; key < translations.Length; key++)
        {
            values[key * 16] = values[key * 16 + 5] = values[key * 16 + 10] = values[key * 16 + 15] = 1;
            values[key * 16 + 12] = translations[key];
        }

        return values;
    }

    /// <summary>Builds original cubic tuples whose translation derivatives independently control chord loss.</summary>
    private static float[] Cubic(float derivative)
    {
        var values = new float[96];
        var matrices = Matrices(UnitTranslations);
        Array.Copy(matrices, 0, values, 16, 16);
        Array.Copy(matrices, 16, values, 64, 16);
        values[44] = derivative;
        values[60] = derivative;
        return values;
    }
}
