// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;
using Bound = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks stored-pose enclosures against native fixture bits and independent direct source evaluations.</summary>
public sealed class SceneGranny2SrtBoundsTests
{
    [Fact]
    public void SingleControlTrackReusesTheSameDefinedFrameAcrossTimes()
    {
        var token = TestContext.Current.CancellationToken;
        var source = Create(SceneGranny2Precision.Pc24,
            translation: new SceneGrannyCurve(0, 3, [7], [1, 2, 3]),
            rotation: new SceneGrannyCurve(0, 4, [9], [0, 0, 0, .95f]));
        var window = SceneGranny2SrtBounds.EncloseDefined(source, -3, 2, token);
        var point = SceneGranny2SrtBounds.EncloseDefined(source, -1, -1, token);
        Assert.Same(window, SceneGranny2SrtBounds.EncloseDefined(source, 18, 19, token));
        Assert.Same(point, SceneGranny2SrtBounds.EncloseDefined(source, 20, 20, token));
        Assert.NotSame(window, point);
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            SceneGranny2SrtBounds.EncloseDefined(source, 1, float.NaN, token));
        using var canceled = new CancellationTokenSource();
        canceled.Cancel();
        Assert.Throws<OperationCanceledException>(() =>
            SceneGranny2SrtBounds.EncloseDefined(source, 18, 19, canceled.Token));
    }

    [Fact]
    public void HeldInterpolationWithMultipleControlsStillFollowsTheSelectedKnot()
    {
        var token = TestContext.Current.CancellationToken;
        var source = Create(SceneGranny2Precision.Pc24,
            translation: new SceneGrannyCurve(0, 3, [0, 1, 2], [0, 0, 0, 1, 2, 3, 5, 6, 7]));
        var before = SceneGranny2SrtBounds.EncloseDefined(source, .25f, .75f, token);
        var after = SceneGranny2SrtBounds.EncloseDefined(source, 1.25f, 1.75f, token);
        Assert.Equal(1d, before.Lanes[0].High);
        Assert.Equal(5d, after.Lanes[0].Low);
    }

    /// <summary>Both point and nonzero windows retain native polynomial-finalizer bits and contribution zero signs.</summary>
    /// <param name="precision">The source operation precision.</param>
    /// <param name="restW">The original bind alignment sign.</param>
    [Theory]
    [InlineData(SceneGranny2Precision.Pc24, 1)]
    [InlineData(SceneGranny2Precision.Pc53, 1)]
    [InlineData(SceneGranny2Precision.Pc24, -1)]
    [InlineData(SceneGranny2Precision.Pc53, -1)]
    public void ConstantPolynomialKeepsNativeBits(SceneGranny2Precision precision, float restW)
    {
        // LcpNativePoseNormalization01 records .95f -> W bits 1065352874 in both modes.
        var bind = new SceneGrannySrt(Vector3.Zero, new Quaternion(0, 0, 0, restW), Matrix4x4.Identity);
        var source = Create(precision, rotation: new SceneGrannyCurve(0, 4, [0], [0, 0, 0, .95f]), bind: bind);
        foreach (var stop in new[] { 0f, 17f })
        {
            var result = SceneGranny2SrtBounds.Enclose(source, 0, stop, TestContext.Current.CancellationToken);
            for (var lane = 0; lane < 3; lane++)
            {
                AssertBits(restW < 0 ? int.MinValue : 0, result.Rotation[lane]);
            }

            AssertBits(restW < 0 ? -1082130774 : 1065352874, result.Rotation[3]);
            Assert.Equal(SceneGranny2TransformComponents.Rotation, result.Components);
            Assert.Equal(precision, result.Precision);
        }
    }

    /// <summary>Interpolation and reciprocal-root finalization retain distinct native rounding at a captured midpoint.</summary>
    /// <param name="precision">The explicit source precision.</param>
    /// <param name="expectedLane">The independently captured final z and w bits.</param>
    [Theory]
    [InlineData(SceneGranny2Precision.Pc24, 1060439284)]
    [InlineData(SceneGranny2Precision.Pc53, 1060439283)]
    public void InterpolatedNativePointAndInteriorAreEnclosed(SceneGranny2Precision precision, int expectedLane)
    {
        // LcpNativeRotation02 midpoint feeds LcpNativePoseNormalization01's (.625,.625) input.
        var rotation = new SceneGrannyCurve(1, 4, [0, 1], [0, 0, 0, 1, 0, 0, 1, 6.123032e-17f]);
        var source = Create(precision, rotation: rotation);
        var point = SceneGranny2SrtBounds.Enclose(source, .5f, .5f, TestContext.Current.CancellationToken);
        AssertBits(expectedLane, point.Rotation[2]);
        AssertBits(expectedLane, point.Rotation[3]);
        CheckWindow(source, .49f, .51f);
        CheckWindow(source, .5f, MathF.BitIncrement(.5f));
    }

    /// <summary>A single stable selector can visit both sides of either stored-norm normalization threshold.</summary>
    /// <param name="precision">The sampling and pose precision.</param>
    [Theory]
    [InlineData(SceneGranny2Precision.Pc24)]
    [InlineData(SceneGranny2Precision.Pc53)]
    public void BothNormalizationBranchBoundariesAreEnclosed(SceneGranny2Precision precision)
    {
        var lower = Create(precision, rotation: new SceneGrannyCurve(1, 4, [0, 1],
            [0, 0, 0, .8f, 0, 0, 0, .82f]));
        var upper = Create(precision, rotation: new SceneGrannyCurve(1, 4, [0, 1],
            [0, 0, 0, 2, 0, 0, 0, 2.02f]));
        Assert.True(StoredScalarNorm(lower, .44f) < .9f);
        Assert.True(StoredScalarNorm(lower, .46f) > .9f);
        Assert.True(StoredScalarNorm(upper, .53f) < 1.1f);
        Assert.True(StoredScalarNorm(upper, .56f) > 1.1f);
        CheckWindow(lower, .44f, .46f);
        CheckWindow(upper, .53f, .56f);
    }

    /// <summary>Uncertain rest-relative alignment encloses both signs without losing the correlated positive norm.</summary>
    /// <param name="precision">The original operation precision.</param>
    [Theory]
    [InlineData(SceneGranny2Precision.Pc24)]
    [InlineData(SceneGranny2Precision.Pc53)]
    public void StrictNegativeContributionCrossingRetainsBothBranches(SceneGranny2Precision precision)
    {
        var rotation = new SceneGrannyCurve(1, 4, [0, 1, 2], [1, 0, 0, 1, 1, 0, 0, -1, -1, 0, 0, -1]);
        var source = Create(precision, rotation: rotation);
        Assert.Equal(SceneGranny2QuaternionMode.RestRelative, source.QuaternionMode);
        var result = CheckWindow(source, .49f, .51f);
        Assert.True(result.Rotation[0].Low < 0);
        Assert.True(result.Rotation[0].High > 0);
        var exactTie = SceneGranny2SrtBounds.Enclose(source, .5f, .5f, TestContext.Current.CancellationToken);
        AssertBits(BitConverter.SingleToInt32Bits(1), exactTie.Rotation[0]);
        AssertBits(0, exactTie.Rotation[3]);
    }

    /// <summary>Empty and partial tracks keep identity defaults and presence flags separately from their nonidentity rest.</summary>
    [Fact]
    public void EmptyPartialAndRestFramesRetainDifferentContracts()
    {
        var bind = new SceneGrannySrt(new Vector3(8, 9, 10), new Quaternion(0, 0, 0, .95f),
            Matrix4x4.CreateScale(2, -3, 4));
        var restFrame = new SceneGranny2Frame(bind, (SceneGranny2TransformComponents)7, SceneGranny2Precision.Pc53);
        var rest = SceneGranny2FrameBounds.FromFrame(restFrame, TestContext.Current.CancellationToken);
        AssertBits(BitConverter.SingleToInt32Bits(.95f), rest.Rotation[3]);
        AssertBits(BitConverter.SingleToInt32Bits(-3), rest.ScaleShear[4]);
        for (var flags = 0; flags < 8; flags++)
        {
            var translation = (flags & 1) != 0 ? new SceneGrannyCurve(0, 3, [0], [0, 0, 0]) : null;
            var rotation = (flags & 2) != 0 ? new SceneGrannyCurve(0, 4, [0], [0, 0, 0, 1]) : null;
            SceneGrannyCurve[]? rows = (flags & 4) != 0
                ? [Row(1, 0, 0), Row(0, 1, 0), Row(0, 0, 1)]
                : null;
            var source = Create(SceneGranny2Precision.Pc24, translation, rotation, rows, bind);
            var result = CheckWindow(source, -10, 10);
            Assert.Equal((SceneGranny2TransformComponents)flags, result.Components);
            AssertBits(0, result.Translation[0]);
            AssertBits(BitConverter.SingleToInt32Bits(1), result.Rotation[3]);
            AssertBits(BitConverter.SingleToInt32Bits(1), result.ScaleShear[4]);
            Assert.Equal(bind, source.BindFrame);
        }

        var copy = rest.Lanes.ToArray();
        var owned = new SceneGranny2FrameBounds(copy, rest.Components, rest.Precision);
        copy[0] = Bound.Exact(100);
        AssertBits(BitConverter.SingleToInt32Bits(8), owned.Translation[0]);
        Assert.Throws<NotSupportedException>(() => Assert.IsAssignableFrom<IList<Bound>>(owned.Lanes)[0] = default);
        Assert.Throws<NotSupportedException>(() => Assert.IsAssignableFrom<IList<Bound>>(owned.Rotation)[0] = default);
    }

    /// <summary>A norm overflowing its branch-only Float32 store still uses the finite retained reciprocal-root path.</summary>
    /// <param name="precision">The source precision with an extended intermediate exponent.</param>
    [Theory]
    [InlineData(SceneGranny2Precision.Pc24)]
    [InlineData(SceneGranny2Precision.Pc53)]
    public void OverflowedStoredNormDoesNotDiscardSuccessfulFrames(SceneGranny2Precision precision)
    {
        var source = Create(precision, rotation: new SceneGrannyCurve(0, 4, [0], [0, 0, 0, float.MaxValue]));
        var result = CheckWindow(source, 0, 1);
        var actual = source.SampleFrame(.375, TestContext.Current.CancellationToken).Transform.Rotation.W;
        AssertBits(BitConverter.SingleToInt32Bits(actual), result.Rotation[3]);
        Assert.InRange(actual, .9999999f, 1.0000001f);
    }

    /// <summary>Repeated-knot numeric and independent scale domains retain every raw row and source buffer.</summary>
    /// <param name="precision">The source sampler precision.</param>
    [Theory]
    [InlineData(SceneGranny2Precision.Pc24)]
    [InlineData(SceneGranny2Precision.Pc53)]
    public void IndependentDomainsAndRepeatedKnotsRemainUnchanged(SceneGranny2Precision precision)
    {
        var translation = new SceneGrannyCurve(2, 3, [0, 1, 1, 2],
            [1, 2, 3, 4, -5, 6, 7, 8, -9, 10, 11, 12], 2);
        SceneGrannyCurve[] rows =
        [
            new(1, 3, [0, 2], [1, .2f, -.3f, 2, -.5f, .7f]),
            new(1, 3, [0, 2], [.4f, -2, .6f, -.8f, -3, 1]),
            new(1, 3, [0, 2], [-.1f, .9f, 3, .5f, -.4f, 4])
        ];
        var original = translation.ControlPoints.Select(BitConverter.SingleToInt32Bits).ToArray();
        var source = Create(precision, translation, scaleRows: rows);
        CheckWindow(source, MathF.BitIncrement(1), 1.2f);
        Assert.Same(translation, source.Translation);
        Assert.Same(rows[1], source.ScaleRows[1]);
        Assert.Equal(original, translation.ControlPoints.Select(BitConverter.SingleToInt32Bits));
        Assert.Equal(new[] { 0f, 1, 1, 2 }, translation.Times);
    }

    /// <summary>Undefined norms, selector changes and invalid domains cannot publish a misleading finite enclosure.</summary>
    [Fact]
    public void UnprovedAndInvalidWindowsAreRejected()
    {
        var token = TestContext.Current.CancellationToken;
        var zero = Create(SceneGranny2Precision.Pc53, rotation: new SceneGrannyCurve(0, 4, [0], [0, 0, 0, 0]));
        Assert.Throws<NotSupportedException>(() => SceneGranny2SrtBounds.Enclose(zero, 0, 1, token));
        var source = Create(SceneGranny2Precision.Pc53,
            new SceneGrannyCurve(0, 3, [0, 1, 2], [1, 2, 3, 4, 5, 6, 7, 8, 9]));
        Assert.Throws<NotSupportedException>(() =>
            SceneGranny2SrtBounds.Enclose(source, 1, MathF.BitIncrement(1), token));
        Assert.Throws<ArgumentOutOfRangeException>(() => SceneGranny2SrtBounds.Enclose(source, -1, 1, token));
        Assert.Throws<ArgumentOutOfRangeException>(() => SceneGranny2SrtBounds.Enclose(source, 1, 0, token));
        Assert.Throws<ArgumentOutOfRangeException>(() => SceneGranny2SrtBounds.Enclose(source, float.NaN, 1, token));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            SceneGranny2SrtBounds.Enclose(source, 0, float.PositiveInfinity, token));
        Assert.Throws<ArgumentNullException>(() => SceneGranny2SrtBounds.Enclose(null!, 0, 1, token));
        Assert.Throws<ArgumentException>(() => SceneGranny2FrameBounds.FromFrame(default, token));
    }

    /// <summary>Cancellation is observed before even an empty source or already stored rest can publish ranges.</summary>
    [Fact]
    public void CancellationPreventsTrackAndRestPublication()
    {
        var source = Create(SceneGranny2Precision.Pc53);
        var token = new CancellationToken(true);
        Assert.Equal(token,
            Assert.Throws<OperationCanceledException>(() => SceneGranny2SrtBounds.Enclose(source, 0, 1, token))
                .CancellationToken);
        var frame = new SceneGranny2Frame(SceneGrannySrt.Identity, SceneGranny2TransformComponents.None,
            SceneGranny2Precision.Pc24);
        Assert.Equal(token,
            Assert.Throws<OperationCanceledException>(() => SceneGranny2FrameBounds.FromFrame(frame, token))
                .CancellationToken);
    }

    /// <summary>Samples finite source times independently and checks every stored lane against the returned interval.</summary>
    private static SceneGranny2FrameBounds CheckWindow(SceneGranny2SrtCurve source, float start, float stop)
    {
        var token = TestContext.Current.CancellationToken;
        var bounds = SceneGranny2SrtBounds.Enclose(source, start, stop, token);
        for (var sample = 0; sample <= 64; sample++)
        {
            var time = (float)(start + ((double)stop - start) * sample / 64);
            var actual = SceneGranny2FrameBounds.FromFrame(source.SampleFrame(time, token), token);
            for (var lane = 0; lane < 16; lane++)
            {
                Assert.InRange(actual.Lanes[lane].Low, bounds.Lanes[lane].Low, bounds.Lanes[lane].High);
            }

            Assert.Equal(actual.Components, bounds.Components);
            Assert.Equal(actual.Precision, bounds.Precision);
        }

        return bounds;
    }

    /// <summary>Observes the scalar-only sampler's stored norm to establish that a test reaches both native branches.</summary>
    private static float StoredScalarNorm(SceneGranny2SrtCurve source, float time)
    {
        var sampled = SceneGranny2QuaternionSampler.Sample(source.Rotation!, time, source.SamplingPrecision,
            TestContext.Current.CancellationToken);
        return (float)((double)sampled.W * sampled.W);
    }

    /// <summary>Creates a qualified source with optional unchanged domains and deliberately independent binding precision.</summary>
    private static SceneGranny2SrtCurve Create(SceneGranny2Precision precision, SceneGrannyCurve? translation = null,
        SceneGrannyCurve? rotation = null, IEnumerable<SceneGrannyCurve>? scaleRows = null, SceneGrannySrt? bind = null)
    {
        return new SceneGranny2SrtCurve(bind ?? SceneGrannySrt.Identity, translation, rotation, scaleRows,
            SceneGranny2Precision.Pc53, precision, TestContext.Current.CancellationToken);
    }

    /// <summary>Creates one stored singleton scale/shear row without matrix decomposition.</summary>
    private static SceneGrannyCurve Row(float x, float y, float z)
    {
        return new SceneGrannyCurve(0, 3, [0], [x, y, z]);
    }

    /// <summary>Checks both exact endpoint encodings, retaining native residual amplitudes and signed zeros.</summary>
    private static void AssertBits(int expected, Bound actual)
    {
        Assert.Equal(expected, BitConverter.SingleToInt32Bits((float)actual.Low));
        Assert.Equal(expected, BitConverter.SingleToInt32Bits((float)actual.High));
    }
}
