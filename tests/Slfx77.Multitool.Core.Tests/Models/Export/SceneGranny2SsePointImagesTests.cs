// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;
using Bound = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;

namespace Slfx77.Multitool.Core.Tests.Models.Export;

/// <summary>Checks complete native SSE point polynomials independently of quaternion normalization or point stores.</summary>
public sealed class SceneGranny2SsePointImagesTests
{
    /// <summary>Variation along the scalar quaternion component cancels for a point parallel to the vector part.</summary>
    /// <param name="precision">The original frame policy around the SSE branch.</param>
    /// <param name="negate">The complete quaternion sign.</param>
    [Theory]
    [InlineData(SceneGranny2Precision.Pc24, false)]
    [InlineData(SceneGranny2Precision.Pc53, false)]
    [InlineData(SceneGranny2Precision.Pc24, true)]
    [InlineData(SceneGranny2Precision.Pc53, true)]
    public void ParallelPointRetainsCrossRowCancellation(SceneGranny2Precision precision, bool negate)
    {
        var low = Step(.5f, -16);
        var high = Step(.5f, 16);
        Bound[] positive = [Bound.Exact(.5), Bound.Exact(.5), Bound.Exact(.5), Bound.FromBounds(low, high)];
        var quaternion = negate ? Negated(positive) : positive;
        var frame = Frame(quaternion, precision);
        var point = Point(Vector3.One);
        var original = Original(frame, point);
        var result = original.ToArray();

        Assert.True(
            SceneGranny2SsePointImages.TryContract(frame, point, result, TestContext.Current.CancellationToken));

        for (var axis = 0; axis < 3; axis++)
        {
            Assert.True(Width(result[axis]) < .75 * Width(original[axis]),
                $"Axis {axis}: point width {Width(result[axis]):R} must improve independent-basis width {Width(original[axis]):R}.");
        }

        for (var w = low; w <= high; w = MathF.BitIncrement(w))
        {
            var sample = new Quaternion(.5f, .5f, .5f, w);
            AssertNativePoint(frame, negate ? -sample : sample, Vector3.One, result);
        }

        Assert.Equal(quaternion, frame.Rotation);
        Assert.Equal(Point(Vector3.One), point);
    }

    /// <summary>All signs and nonunit amplitudes in two complete quaternion alternatives retain the actual native matrix.</summary>
    /// <param name="precision">The unchanged native policy.</param>
    [Theory]
    [InlineData(SceneGranny2Precision.Pc24)]
    [InlineData(SceneGranny2Precision.Pc53)]
    public void MixedSignsAndCompleteAlternativesContainNativeValues(SceneGranny2Precision precision)
    {
        Bound[] quaternion =
        [
            Bound.FromBounds(-.75, -.625), Bound.FromBounds(.1875, .25),
            Bound.FromBounds(.375, .4375), Bound.FromBounds(.5, .625)
        ];
        var frame = Frame(quaternion, precision, true);
        var point = new Vector3(.25f, -2, 3.5f);
        var result = Original(frame, Point(point));
        var original = result.ToArray();

        Assert.True(SceneGranny2SsePointImages.TryContract(frame, Point(point), result,
            TestContext.Current.CancellationToken));

        AssertSubset(original, result);
        foreach (var x in Samples(quaternion[0]))
        foreach (var y in Samples(quaternion[1]))
        foreach (var z in Samples(quaternion[2]))
        foreach (var w in Samples(quaternion[3]))
        {
            var sample = new Quaternion(x, y, z, w);
            AssertNativePoint(frame, sample, point, result);
            AssertNativePoint(frame, -sample, point, result);
        }
    }

    /// <summary>The complete point polynomial preserves nonunit amplitude and gradual-underflow basis entries.</summary>
    /// <param name="precision">The retained source precision.</param>
    [Theory]
    [InlineData(SceneGranny2Precision.Pc24)]
    [InlineData(SceneGranny2Precision.Pc53)]
    public void RawAmplitudeAndSubnormalBasisAreNotNormalizedOrFlushed(SceneGranny2Precision precision)
    {
        var quaternion = new Quaternion(.25f, -.5f, .75f, .9f);
        var frame = Frame(QuaternionPoint(quaternion), precision);
        var point = new Vector3(.5f, -1, 2);
        var result = Enumerable.Repeat(Bound.FromBounds(-100, 100), 3).ToArray();
        Assert.True(SceneGranny2SsePointImages.TryContract(frame, Point(point), result,
            TestContext.Current.CancellationToken));
        AssertNativePoint(frame, quaternion, point, result);
        var normalized = NativePoint(frame, Quaternion.Normalize(quaternion), point);
        Assert.Contains(Enumerable.Range(0, 3),
            axis => normalized[axis] < result[axis].Low || normalized[axis] > result[axis].High);

        var tiny = new Quaternion(float.Epsilon, -float.Epsilon, 0, 1);
        var tinyFrame = Frame(QuaternionPoint(tiny), precision, translation: Vector3.Zero);
        var tinyResult = Original(tinyFrame, Point(Vector3.UnitZ));
        Assert.True(SceneGranny2SsePointImages.TryContract(tinyFrame, Point(Vector3.UnitZ), tinyResult,
            TestContext.Current.CancellationToken));
        AssertNativePoint(tinyFrame, tiny, Vector3.UnitZ, tinyResult);
        var actual = NativePoint(tinyFrame, tiny, Vector3.UnitZ);
        Assert.Equal(-2 * (double)float.Epsilon, actual[0]);
        Assert.Equal(-2 * (double)float.Epsilon, actual[1]);
    }

    /// <summary>
    ///     Zero coefficients remain valid while unavailable, disjoint and x87-only candidates preserve all three old
    ///     lanes.
    /// </summary>
    [Fact]
    public void ZeroAndOptionalFailuresRemainAtomic()
    {
        var frame = Frame(QuaternionPoint(new Quaternion(0, 0, 0, 0)), SceneGranny2Precision.Pc24);
        var zero = Point(Vector3.Zero);
        var result = Original(frame, zero);
        Assert.True(SceneGranny2SsePointImages.TryContract(frame, zero, result, TestContext.Current.CancellationToken));
        AssertNativePoint(frame, new Quaternion(0, 0, 0, 0), Vector3.Zero, result);
        foreach (var failure in Enumerable.Range(0, 4))
        {
            var input = Point(Vector3.One);
            var target = Enumerable.Repeat(Bound.FromBounds(-100, 100), 3).ToArray();
            var selected = frame;
            if (failure == 0)
            {
                target[2] = Bound.Exact(1000);
            }

            if (failure == 1)
            {
                input[2] = Bound.Exact(double.NaN);
            }

            if (failure == 2)
            {
                selected = new SceneGranny2FrameBounds(frame.Lanes,
                    frame.Components | SceneGranny2TransformComponents.ScaleShear, frame.Precision);
            }

            if (failure == 3)
            {
                selected = Frame(QuaternionPoint(new Quaternion(float.MaxValue, 0, 0, 0)), frame.Precision);
            }

            var before = target.ToArray();
            Assert.False(SceneGranny2SsePointImages.TryContract(selected, input, target,
                TestContext.Current.CancellationToken));
            Assert.Equal(before, target);
        }
    }

    /// <summary>Cancellation and invalid scratch shapes cannot publish any partial point contraction.</summary>
    [Fact]
    public void CancellationAndShapesPreserveOriginalBits()
    {
        var frame = Frame(QuaternionPoint(Quaternion.Identity), SceneGranny2Precision.Pc53);
        var result = Original(frame, Point(Vector3.One));
        var before = result.ToArray();
        var canceled = new CancellationToken(true);
        var failure = Assert.Throws<OperationCanceledException>(() => SceneGranny2SsePointImages.TryContract(frame,
            Point(Vector3.One), result, canceled));
        Assert.Equal(canceled, failure.CancellationToken);
        Assert.Equal(before, result);
        Assert.Throws<ArgumentException>(() => SceneGranny2SsePointImages.TryContract(frame,
            new Bound[2], result, TestContext.Current.CancellationToken));
        Assert.Throws<ArgumentException>(() => SceneGranny2SsePointImages.TryContract(frame,
            Point(Vector3.One), new Bound[2], TestContext.Current.CancellationToken));
        Assert.Equal(before, result);
    }

    /// <summary>Creates immutable stored frame ranges with optional complete globally negated alternatives.</summary>
    private static SceneGranny2FrameBounds Frame(Bound[] quaternion, SceneGranny2Precision precision,
        bool bothSigns = false, Vector3? translation = null)
    {
        var value = translation ?? new Vector3(1, -2, .25f);
        var lanes = new Bound[16];
        for (var axis = 0; axis < 3; axis++)
        {
            lanes[axis] = Bound.Exact(value[axis]);
        }

        var negative = Negated(quaternion);
        for (var lane = 0; lane < 4; lane++)
        {
            lanes[3 + lane] = bothSigns
                ? Bound.FromBounds(Math.Min(quaternion[lane].Low, negative[lane].Low),
                    Math.Max(quaternion[lane].High, negative[lane].High))
                : quaternion[lane];
        }

        lanes[7] = lanes[11] = lanes[15] = Bound.Exact(1);
        var flags = SceneGranny2TransformComponents.Translation | SceneGranny2TransformComponents.Rotation;
        return bothSigns
            ? new SceneGranny2FrameBounds(lanes, flags, precision, 3, [.. quaternion, .. negative])
            : new SceneGranny2FrameBounds(lanes, flags, precision);
    }

    /// <summary>Reproduces the admitted independent-basis point image without any new contraction.</summary>
    private static Bound[] Original(SceneGranny2FrameBounds frame, Bound[] point)
    {
        var basis = new Bound[9];
        SceneGranny2TransformBounds.CopySseRotationBounds(frame, basis, TestContext.Current.CancellationToken);
        var result = new Bound[3];
        for (var axis = 0; axis < 3; axis++)
        {
            result[axis] = frame.Translation[axis];
            for (var row = 0; row < 3; row++)
            {
                result[axis] += point[row] * basis[row * 3 + axis];
            }
        }

        return result;
    }

    /// <summary>Evaluates actual native matrix storage, followed by an unrounded exact-real point dot represented in binary64.</summary>
    private static double[] NativePoint(SceneGranny2FrameBounds frame, Quaternion quaternion, Vector3 point)
    {
        var translation = new Vector3((float)frame.Translation[0].Low, (float)frame.Translation[1].Low,
            (float)frame.Translation[2].Low);
        var matrix = SceneGranny2TransformMath.ComposeWorld(
            new SceneGrannySrt(translation, quaternion, Matrix4x4.Identity),
            Matrix4x4.Identity, frame.Components, frame.Precision, TestContext.Current.CancellationToken);
        return Enumerable.Range(0, 3).Select(axis => (double)point.X * matrix[0, axis] +
                                                     (double)point.Y * matrix[1, axis] +
                                                     (double)point.Z * matrix[2, axis] + matrix[3, axis]).ToArray();
    }

    /// <summary>Requires each actual stored-kernel point coordinate to lie inside the complete optional image.</summary>
    private static void AssertNativePoint(SceneGranny2FrameBounds frame, Quaternion quaternion, Vector3 point,
        Bound[] image)
    {
        var actual = NativePoint(frame, quaternion, point);
        for (var axis = 0; axis < 3; axis++)
        {
            Assert.InRange(actual[axis], image[axis].Low, image[axis].High);
        }
    }

    /// <summary>Checks that an optional point proof never widens its admitted predecessor.</summary>
    private static void AssertSubset(Bound[] original, Bound[] result)
    {
        for (var axis = 0; axis < 3; axis++)
        {
            Assert.True(result[axis].Low >= original[axis].Low);
            Assert.True(result[axis].High <= original[axis].High);
        }
    }

    /// <summary>Copies three stored point constants into exact-real intervals.</summary>
    private static Bound[] Point(Vector3 point)
    {
        return [Bound.Exact(point.X), Bound.Exact(point.Y), Bound.Exact(point.Z)];
    }

    /// <summary>Copies an unnormalized stored quaternion without altering its amplitude.</summary>
    private static Bound[] QuaternionPoint(Quaternion value)
    {
        return [Bound.Exact(value.X), Bound.Exact(value.Y), Bound.Exact(value.Z), Bound.Exact(value.W)];
    }

    /// <summary>Negates an entire complete quaternion alternative exactly.</summary>
    private static Bound[] Negated(Bound[] values)
    {
        return values.Select(value => Bound.FromBounds(-value.High, -value.Low)).ToArray();
    }

    /// <summary>Returns representative exact stored endpoints and midpoint for the selected binary-fraction box.</summary>
    private static float[] Samples(Bound value)
    {
        return [(float)value.Low, (float)value.Center(), (float)value.High];
    }

    /// <summary>Measures the width of one completed point image.</summary>
    private static double Width(Bound value)
    {
        return value.High - value.Low;
    }

    /// <summary>Moves a finite stored value by a bounded number of adjacent Float32 representations.</summary>
    private static float Step(float value, int count)
    {
        for (var index = 0; index < Math.Abs(count); index++)
        {
            value = count < 0 ? MathF.BitDecrement(value) : MathF.BitIncrement(value);
        }

        return value;
    }
}
