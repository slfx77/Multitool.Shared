// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks analytic controls, source-rounding containment and atomic publication independently of the GLB writer.</summary>
public sealed class SceneGamebryoSegmentsTests
{
    /// <summary>The perpendicular-key span has independently known Bernstein controls and exact endpoints.</summary>
    [Fact]
    public void PerpendicularKeysProduceFullSegmentCubic()
    {
        var track = Rotation([2, 10], [0, 0, 0, 1, 0, 0, 1, 0]);
        var controls = Enumerable.Repeat(91d, 18).ToArray();
        var errors = Enumerable.Repeat(92d, 18).ToArray();
        SceneGamebryoSegments.GetCubicBezierSpan(track, 0, controls, errors, TestContext.Current.CancellationToken);
        var firstInterior = (1d + 0.5854922f) / 3;
        var secondInterior = (2d - 0.5854922f) / 3;
        Assert.Equal(new double[] { 0, 0, 0, 1 }, controls[..4]);
        Assert.Equal(new double[] { 0, 0, 1, 0 }, controls[12..16]);
        Assert.InRange(Math.Abs(controls[6] - firstInterior), 0, errors[6]);
        Assert.InRange(Math.Abs(controls[10] - secondInterior), 0, errors[10]);
        Assert.InRange(Math.Abs(controls[7] - (1 - firstInterior)), 0, errors[7]);
        Assert.InRange(Math.Abs(controls[11] - (1 - secondInterior)), 0, errors[11]);
        Assert.All(errors[..16], value => Assert.InRange(value, 0, 1e-14));
        Assert.Equal(new double[] { 91, 91 }, controls[16..]);
        Assert.Equal(new double[] { 92, 92 }, errors[16..]);
        Assert.Equal(new float[] { 2, 10 }, track.Times);
        Assert.Equal(new float[] { 0, 0, 0, 1, 0, 0, 1, 0 }, track.Values);
    }

    /// <summary>Both runtime warp branches remain inside the separately declared vector radius, including negative dots.</summary>
    /// <param name="degrees">The authored signed-axis rotation; values above 180 preserve the long arc.</param>
    [Theory]
    [InlineData(0)]
    [InlineData(90)]
    [InlineData(170)]
    [InlineData(180)]
    [InlineData(240)]
    [InlineData(350)]
    public void FloatSamplerStaysInsideReferenceTube(double degrees)
    {
        var q = Quaternion.CreateFromAxisAngle(Vector3.Normalize(new Vector3(1, 2, 3)),
            (float)(degrees * Math.PI / 180));
        var track = Rotation([0, 1], [0, 0, 0, 1, q.X, q.Y, q.Z, q.W]);
        var controls = new double[16];
        var errors = new double[16];
        SceneGamebryoSegments.GetCubicBezierSpan(track, 0, controls, errors, TestContext.Current.CancellationToken);
        for (var sample = 0; sample <= 1000; sample++)
        {
            var t = sample / 1000d;
            var actual = SceneGamebryoRotation.InterpolateComponents(Quaternion.Identity, q, (float)t);
            double squared = 0;
            for (var component = 0; component < 4; component++)
            {
                var s = 1 - t;
                var expected = s * s * s * controls[component] + 3 * s * s * t * controls[4 + component] +
                               3 * s * t * t * controls[8 + component] + t * t * t * controls[12 + component];
                var componentValue = component switch { 0 => actual.X, 1 => actual.Y, 2 => actual.Z, _ => actual.W };
                var difference = componentValue - expected;
                squared += difference * difference;
            }

            Assert.InRange(Math.Sqrt(squared), 0, SceneGamebryoSegments.SourceRoundingRadius);
        }
    }

    /// <summary>Local extraction supports signed source clocks without retiming, and adjacent intervals retain their own keys.</summary>
    [Fact]
    public void ExtractionPreservesSignedVariableIntervals()
    {
        var track = Rotation([-10, -3, 8], [0, 0, 0, 1, 0, 0, -1, 0, 0, 0, 0, -1]);
        var controls = new double[16];
        var errors = new double[16];
        SceneGamebryoSegments.GetCubicBezierSpan(track, 1, controls, errors, TestContext.Current.CancellationToken);
        Assert.Equal(new double[] { 0, 0, -1, 0 }, controls[..4]);
        Assert.Equal(new double[] { 0, 0, 0, -1 }, controls[12..]);
        Assert.Equal(new float[] { -10, -3, 8 }, track.Times);
    }

    /// <summary>Invalid time domains never partially overwrite caller buffers.</summary>
    /// <param name="stop">An equal, reversed or nonfinite second time.</param>
    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(float.NaN)]
    [InlineData(float.PositiveInfinity)]
    public void InvalidTimesPreserveDestinations(float stop)
    {
        var controls = Enumerable.Repeat(12d, 16).ToArray();
        var errors = Enumerable.Repeat(13d, 16).ToArray();
        Assert.Throws<InvalidDataException>(() => SceneGamebryoSegments.GetCubicBezierSpan(
            Rotation([0, stop], [0, 0, 0, 1, 0, 0, 1, 0]), 0, controls, errors, TestContext.Current.CancellationToken));
        Assert.All(controls, value => Assert.Equal(12, value));
        Assert.All(errors, value => Assert.Equal(13, value));
    }

    /// <summary>Nonunit or nonfinite keys cannot acquire an unsupported rounding certificate.</summary>
    /// <param name="component">An invalid final W component.</param>
    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    [InlineData(float.NaN)]
    public void InvalidKeysRefuse(float component)
    {
        Assert.Throws<InvalidDataException>(() =>
            SceneGamebryoSegments.GetCubicBezierSpan(Rotation([0, 1], [0, 0, 0, 1, 0, 0, 0, component]),
                0, new double[16], new double[16], TestContext.Current.CancellationToken));
    }

    /// <summary>Cancellation and overlapping outputs refuse without publishing any destination values.</summary>
    [Fact]
    public void CancellationAndOverlapAreAtomic()
    {
        var track = Rotation([0, 1], [0, 0, 0, 1, 0, 0, 1, 0]);
        var storage = Enumerable.Repeat(17d, 32).ToArray();
        using var canceled = new CancellationTokenSource();
        canceled.Cancel();
        Assert.Throws<OperationCanceledException>(() => SceneGamebryoSegments.GetCubicBezierSpan(
            track, 0, storage.AsSpan(0, 16), storage.AsSpan(16, 16), canceled.Token));
        Assert.Throws<ArgumentException>(() => SceneGamebryoSegments.GetCubicBezierSpan(
            track, 0, storage.AsSpan(0, 16), storage.AsSpan(8, 16), TestContext.Current.CancellationToken));
        Assert.All(storage, value => Assert.Equal(17, value));
    }

    /// <summary>Constructs the exact ordinary source-key layout without validating away deliberately malformed controls.</summary>
    /// <param name="times">The original source seconds.</param>
    /// <param name="values">Original X, Y, Z and W key components.</param>
    /// <returns>An immutable keyed Gamebryo track.</returns>
    private static SceneTransformTrack Rotation(float[] times, float[] values)
    {
        return new SceneTransformTrack(0, SceneTransformProperty.Rotation, times, values,
            SceneInterpolation.GamebryoCounterWarpedNlerp);
    }
}
