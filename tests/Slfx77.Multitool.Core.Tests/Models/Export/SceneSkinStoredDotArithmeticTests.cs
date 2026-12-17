// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models.Export;
using Xunit;
using Arithmetic = Slfx77.Multitool.Core.Models.Export.SceneSkinPositionArithmetic;
using Bound = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;
using Scalar = Slfx77.Multitool.Core.Models.Export.SceneScalarTaylorNode;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks correlated stored-palette dot rounding independently from inherited errors and legacy finite admission.</summary>
public sealed class SceneSkinStoredDotArithmeticTests
{
    private static readonly float Tiny = 32 * float.Epsilon;

    /// <summary>Exact products across several stored cells tighten the actual skin path without erasing operand variation.</summary>
    [Fact]
    public void StoredPowerOfTwoProductsAvoidContinuousCellRounding()
    {
        const float step = 1f / 8388608;
        Scalar[] point = [Scalar.Constant(2), Scalar.Constant(0), Scalar.Constant(0), Scalar.Constant(1)];
        Scalar[] operands =
        [
            new(Bound.FromBounds(1.25, 1.25 + 8 * step), default, default, 0),
            Scalar.Constant(0), Scalar.Constant(0), Scalar.Constant(0)
        ];
        var palette = Pack(operands, 4);
        var previous = Legacy(point, palette, 4);
        var refined = Arithmetic.DestinationDot(point, palette, 0);
        AssertReferenceUnchanged(previous, refined);
        Assert.True(refined.Error < previous.Error * .000001);
        float[] positions = [2, 0, 0, 1];
        float[] coefficients = [1.25f, 0, 0, 0];
        for (var offset = 0; offset <= 8; offset++)
        {
            coefficients[0] = 1.25f + offset * step;
            var reference = Dot64(positions, coefficients);
            foreach (var order in Orders())
            {
                for (var fusion = 0; fusion < 3; fusion++)
                for (var profile = 0; profile < 4; profile++)
                {
                    Assert.InRange(Math.Abs(Execute(positions, coefficients, order, fusion, profile) - reference),
                        0, refined.Error);
                }
            }
        }
    }

    /// <summary>
    ///     Narrow moving operands avoid whole-image decorrelation while all term orders and sampled fused schedules
    ///     remain enclosed.
    /// </summary>
    [Fact]
    public void CancellingStoredProductsImproveTheLegacyBoundAcrossIndependentSchedules()
    {
        const float high = 1024 + 1f / 512;
        Scalar[] point = [Scalar.Constant(1024.25), Scalar.Constant(-1024), Scalar.Constant(Tiny), Scalar.Constant(1)];
        Scalar[] operands =
        [
            new(Bound.FromBounds(1024, high), default, default, 0), Scalar.Constant(1024),
            Scalar.Constant(1), Scalar.Constant(-.25)
        ];
        var palette = Pack(operands, 4);
        var previous = Legacy(point, palette, 4);
        var refined = Arithmetic.DestinationDot(point, palette, 0);
        Assert.True(refined.Error < previous.Error * .8,
            $"Stored dot bound {refined.Error:R}; legacy gamma/image bound {previous.Error:R}.");
        AssertReferenceUnchanged(previous, refined);

        float[] positions = [1024.25f, -1024, Tiny, 1];
        float[] coefficients = [1024, 1024, 1, -.25f];
        float[] moving = [1024, 1024 + 1f / 1024, high];
        foreach (var value in moving)
        {
            coefficients[0] = value;
            var reference = Dot64(positions, coefficients);
            foreach (var order in Orders())
            {
                for (var fusion = 0; fusion < 3; fusion++)
                for (var profile = 0; profile < 4; profile++)
                {
                    var actual = Execute(positions, coefficients, order, fusion, profile);
                    Assert.InRange(Math.Abs(actual - reference), 0, refined.Error);
                }
            }
        }
    }

    /// <summary>New arithmetic-only evidence cannot erase inherited palette displacement or alter ideal derivatives.</summary>
    [Fact]
    public void NonzeroInheritedErrorSurvivesTheArithmeticRefinement()
    {
        const double inherited = 1d / 1024;
        Scalar[] point = [Scalar.Constant(1024.25), Scalar.Constant(-1024), Scalar.Constant(Tiny), Scalar.Constant(1)];
        Scalar[] operands =
        [
            new(Bound.Exact(1024), Bound.Exact(.125), Bound.Exact(-.25), inherited),
            Scalar.Constant(1024), Scalar.Constant(1), Scalar.Constant(-.25)
        ];
        var palette = Pack(operands, 4);
        var previous = Legacy(point, palette, 4);
        var refined = Arithmetic.DestinationDot(point, palette, 0);
        AssertReferenceUnchanged(previous, refined);
        Assert.True(refined.Error >= 1024.25 * inherited);
        float[] positions = [1024.25f, -1024, Tiny, 1];
        float[] referenceOperands = [1024, 1024, 1, -.25f];
        var reference = Dot64(positions, referenceOperands);
        float[] displacements = [-(float)inherited, (float)inherited];
        foreach (var displacement in displacements)
        {
            float[] actualOperands = [1024 + displacement, 1024, 1, -.25f];
            foreach (var order in Orders())
            {
                for (var fusion = 0; fusion < 3; fusion++)
                for (var profile = 0; profile < 4; profile++)
                {
                    Assert.InRange(Math.Abs(Execute(positions, actualOperands, order, fusion, profile) - reference),
                        0, refined.Error);
                }
            }
        }
    }

    /// <summary>Continuous blend operands retain their old proof, and exact cancellation never bypasses the full finite guard.</summary>
    [Fact]
    public void UnstoredMatricesAndOriginalOverflowAdmissionStayUnchanged()
    {
        Scalar[] point = [Scalar.Constant(1024.25), Scalar.Constant(-1024), Scalar.Constant(Tiny), Scalar.Constant(1)];
        Scalar[] operands =
        [
            Scalar.Constant(1024 + Math.ScaleB(1d, -20)), Scalar.Constant(1024),
            Scalar.Constant(1), Scalar.Constant(-.25)
        ];
        var continuous = Pack(operands, 3);
        var previous = Legacy(point, continuous, 3);
        var actual = Arithmetic.DestinationDot(point, continuous, 0, 3);
        AssertReferenceUnchanged(previous, actual);
        Assert.Equal(previous.Error, actual.Error);

        Scalar[] largePoint =
        [
            Scalar.Constant(float.MaxValue / 2), Scalar.Constant(-float.MaxValue / 2),
            Scalar.Constant(0), Scalar.Constant(1)
        ];
        Scalar[] cancelling = [Scalar.Constant(1), Scalar.Constant(1), Scalar.Constant(0), Scalar.Constant(0)];
        var stored = Pack(cancelling, 4);
        var blended = Pack(cancelling, 3);
        Assert.Throws<NotSupportedException>(() => Legacy(largePoint, stored, 4));
        Assert.Throws<NotSupportedException>(() => Arithmetic.DestinationDot(largePoint, stored, 0));
        Assert.Throws<NotSupportedException>(() => Arithmetic.DestinationDot(largePoint, blended, 0, 3));
    }

    /// <summary>Reconstructs the preceding complete gamma-plus-image proof without calling the newly refined destination dot.</summary>
    /// <param name="point">Four point operands.</param>
    /// <param name="palette">Stored or continuous row-major matrix.</param>
    /// <param name="stride">Four for stored palette or three for a continuous blended matrix.</param>
    /// <returns>The prior independent error and unchanged reference/derivative fields.</returns>
    private static Scalar Legacy(Scalar[] point, Scalar[] palette, int stride)
    {
        var sum = Scalar.Constant(0);
        var magnitude = 0d;
        var operands = new Scalar[4];
        for (var lane = 0; lane < 4; lane++)
        {
            operands[lane] = palette[lane * stride];
            var product = stride == 4
                ? Arithmetic.MultiplyStoredFloat(point[lane], operands[lane])
                : Arithmetic.MultiplyFloat(point[lane], operands[lane]);
            sum = sum.Add(product);
            magnitude = Arithmetic.Sum(magnitude, Arithmetic.Magnitude(product));
        }

        var result = Arithmetic.FinishFloatSum(sum, magnitude, 4);
        if (SceneHierarchyFloatImages.TryIntermediateError(point, operands, result, stride == 4, out var error))
        {
            result = new Scalar(result.Value, result.First, result.Second, Math.Min(result.Error, error));
        }

        return result;
    }

    /// <summary>Places exactly four column operands in the documented stored or blended row-major layout.</summary>
    /// <param name="column">Four retained component proofs.</param>
    /// <param name="stride">The target row stride.</param>
    /// <returns>A private matrix array with zero unused lanes.</returns>
    private static Scalar[] Pack(Scalar[] column, int stride)
    {
        var matrix = new Scalar[4 * stride];
        for (var lane = 0; lane < 4; lane++)
        {
            matrix[lane * stride] = column[lane];
        }

        return matrix;
    }

    /// <summary>Checks reference and both derivative intervals independently from the improved runtime error field.</summary>
    /// <param name="expected">Legacy complete dot.</param>
    /// <param name="actual">Refined complete dot.</param>
    private static void AssertReferenceUnchanged(Scalar expected, Scalar actual)
    {
        Assert.Equal(expected.Value, actual.Value);
        Assert.Equal(expected.First, actual.First);
        Assert.Equal(expected.Second, actual.Second);
    }

    /// <summary>Enumerates the twenty-four distinct four-term accumulation orders without random or unbounded sampling.</summary>
    /// <returns>Each permutation exactly once.</returns>
    private static IEnumerable<int[]> Orders()
    {
        for (var first = 0; first < 4; first++)
        for (var second = 0; second < 4; second++)
        for (var third = 0; third < 4; third++)
        {
            if (first != second && first != third && second != third)
            {
                yield return [first, second, third, 6 - first - second - third];
            }
        }
    }

    /// <summary>Computes a separate high-precision reference from the actual stored factors.</summary>
    /// <param name="left">Four stored position lanes.</param>
    /// <param name="right">Four stored coefficients.</param>
    /// <returns>The binary64 product sum; normal cancellation is exact for these fixtures.</returns>
    private static double Dot64(float[] left, float[] right)
    {
        return (double)left[0] * right[0] + (double)left[1] * right[1] + (double)left[2] * right[2] +
               (double)left[3] * right[3];
    }

    /// <summary>Runs ordinary, fully fused, or alternating fused/stored accumulation with explicit DAZ and FTZ.</summary>
    /// <param name="left">Four stored point lanes.</param>
    /// <param name="right">Four actual stored coefficients.</param>
    /// <param name="order">The chosen term permutation.</param>
    /// <param name="fusion">Zero stores products, one fuses all, two alternates.</param>
    /// <param name="profile">Bit zero flushes inputs; bit one flushes outputs.</param>
    /// <returns>The actual stored result.</returns>
    private static double Execute(float[] left, float[] right, int[] order, int fusion, int profile)
    {
        var sum = 0f;
        var daz = (profile & 1) != 0;
        var ftz = (profile & 2) != 0;
        for (var index = 0; index < order.Length; index++)
        {
            var lane = order[index];
            var a = Flush(left[lane], daz);
            var b = Flush(right[lane], daz);
            sum = Flush(sum, daz);
            if (fusion == 1 || (fusion == 2 && index % 2 == 0))
            {
                sum = Flush(MathF.FusedMultiplyAdd(a, b, sum), ftz);
            }
            else
            {
                var product = Flush(a * b, ftz);
                sum = Flush(sum + Flush(product, daz), ftz);
            }
        }

        return sum;
    }

    /// <summary>Flushes subnormal values only when the selected explicit arithmetic profile requires it.</summary>
    /// <param name="value">Stored operand or result.</param>
    /// <param name="enabled">Whether this boundary flushes.</param>
    /// <returns>Zero for flushed subnormal values and the unchanged value otherwise.</returns>
    private static float Flush(float value, bool enabled)
    {
        return enabled && float.IsSubnormal(value) ? 0 : value;
    }
}
