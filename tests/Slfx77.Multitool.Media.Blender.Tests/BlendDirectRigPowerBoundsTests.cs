// SPDX-License-Identifier: 0BSD

using System.Runtime.CompilerServices;
using Xunit;
using A = Slfx77.Multitool.Media.Blender.BlendDirectRigRuntimeArithmetic;
using I = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;

namespace Slfx77.Multitool.Media.Blender.Tests;

/// <summary>Exercises continuous native value bounds independently of the time solver and its admission.</summary>
public sealed class BlendDirectRigPowerBoundsTests
{
    /// <summary>A near-constant quaternion-sized lane no longer pays the generic sixteen-operation error floor.</summary>
    [Fact]
    public void NarrowValueImageRetainsMandatoryFloat32Storage()
    {
        var bounds = Enclose(.707017f, .707018f, .707016f, .707019f, .5, .5);
        Assert.InRange(bounds.High - bounds.Low, 0, 2e-7);
        foreach (var fused in new[] { false, true })
        {
            Contains(bounds, Native(.707017f, .707018f, .707016f, .707019f, .5f, fused, false));
        }
    }

    /// <summary>Both explicit operation schedules and their flushing alternatives lie inside a true nonpoint image.</summary>
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void ContinuousWindowContainsSeparatedAndFusedOperations(bool fused, bool flush)
    {
        (float A, float B, float C, float D)[] controls =
        [
            (.707017f, .707018f, .707016f, .707019f),
            (-120.25f, 37.5f, -10.75f, 199.875f),
            (10_000, -10_000, 10_000, -10_000),
            (float.Epsilon, -float.Epsilon, 2 * float.Epsilon, -2 * float.Epsilon)
        ];
        foreach (var (a, b, c, d) in controls)
        {
            var bounds = Enclose(a, b, c, d, .49f, .51f);
            for (var index = 0; index <= 64; index++)
            {
                var parameter = .49f + (.51f - .49f) * index / 64;
                Contains(bounds, Native(a, b, c, d, parameter, fused, flush));
            }
        }
    }

    /// <summary>Subnormal source values and arithmetic can remain gradual or flush to zero before the final store.</summary>
    [Fact]
    public void SubnormalDomainPreservesZeroAndGradualResults()
    {
        var bounds = Enclose(float.Epsilon, 2 * float.Epsilon, 3 * float.Epsilon, 4 * float.Epsilon, 0, 1);
        Contains(bounds, 0);
        foreach (var parameter in new[] { 0f, .25f, .5f, .75f, 1f })
        {
            Contains(bounds, Native(float.Epsilon, 2 * float.Epsilon, 3 * float.Epsilon,
                4 * float.Epsilon, parameter, false, false));
        }
    }

    /// <summary>Endpoint-store tightening cannot bypass the old possible-overflow refusal.</summary>
    [Fact]
    public void IntermediateOverflowStillRefusesFiniteLookingCancellation()
    {
        Assert.Throws<ArithmeticException>(() => Enclose(float.MaxValue, -float.MaxValue,
            float.MaxValue, -float.MaxValue, .5, .5));
    }

    /// <summary>A narrowed value image does not manufacture a successful native time inversion.</summary>
    [Fact]
    public void GeneralTimeSolverStillIncludesItsFailureZero()
    {
        var bounds = A.Bezier(I.Exact(1), I.Exact(2), I.Exact(3), I.Exact(4));
        Contains(bounds, 0);
        Contains(bounds, Native(1, 2, 3, 4, -1e-10f, false, false));
        Contains(bounds, Native(1, 2, 3, 4, 1.000001f, true, false));
    }

    /// <summary>Normal production scalar queries use the tightening on continuous windows without changing keys.</summary>
    [Fact]
    public void AffineClockUsesTheTighterImageForANonpointQuaternionSizedLane()
    {
        var channel = new BlendDirectRigChannel(0, "location", 3, [0, .75f],
            [.707017f, 0, 0, .707019f, 0, 0], ["BEZIER"], [0, .5f], [.25f, .75f],
            [.707017f, 0, 0, .707016f, 0, 0], [.707018f, 0, 0, .707019f, 0, 0]);
        var token = TestContext.Current.CancellationToken;
        var curve = new BlendDirectRigCurveEvaluator(channel, .75f, token);
        var range = curve.Enclose(.375f, MathF.BitIncrement(.375f), token);
        Assert.True(range.IsBounded);
        Assert.False(range.IncludesBezierFailureZero);
        Assert.InRange(range.Components[0].High - range.Components[0].Low, 0, 3e-7);
    }

    private static I Enclose(float a, float b, float c, float d, double first, double last) =>
        A.BezierAtParameters(I.Exact(a), I.Exact(b), I.Exact(c), I.Exact(d), I.FromBounds(first, last));

    private static void Contains(I bounds, float value) => Assert.InRange((double)value, bounds.Low, bounds.High);

    // Deliberately separate primitive calls prevent the test's ordinary schedule from being silently
    // contracted. Explicit FMA paths exercise permitted removed stores independently. This is not
    // a substitute for the pinned Blender integration check or a copy of its root solver.
    private static float Native(float a, float b, float c, float d, float t, bool fused, bool flush)
    {
        a = Store(a, flush);
        b = Store(b, flush);
        c = Store(c, flush);
        d = Store(d, flush);
        t = Store(t, flush);
        var linear = Multiply(3, Add(b, -a, flush), flush);
        var middle = fused ? Fma(-2, b, a, flush) : Add(a, -Multiply(2, b, flush), flush);
        var quadratic = Multiply(3, Add(middle, c, flush), flush);
        var difference = Add(b, -c, flush);
        var width = Add(d, -a, flush);
        var cubic = fused ? Fma(3, difference, width, flush) : Add(width, Multiply(3, difference, flush), flush);
        var square = Multiply(t, t, flush);
        var cube = Multiply(square, t, flush);
        var first = fused ? Fma(t, linear, a, flush) : Add(a, Multiply(t, linear, flush), flush);
        var second = fused ? Fma(square, quadratic, first, flush) : Add(first, Multiply(square, quadratic, flush), flush);
        return fused ? Fma(cube, cubic, second, flush) : Add(second, Multiply(cube, cubic, flush), flush);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static float Add(float first, float second, bool flush) => Store(Store(first, flush) + Store(second, flush), flush);

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static float Multiply(float first, float second, bool flush) => Store(Store(first, flush) * Store(second, flush), flush);

    private static float Fma(float first, float second, float third, bool flush) =>
        Store(MathF.FusedMultiplyAdd(Store(first, flush), Store(second, flush), Store(third, flush)), flush);

    private static float Store(float value, bool flush) => flush && Math.Abs(value) < A.MinimumNormal
        ? MathF.CopySign(0, value) : value;
}
