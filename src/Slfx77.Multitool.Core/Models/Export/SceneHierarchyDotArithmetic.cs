// SPDX-License-Identifier: 0BSD

using Bound = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;
using Scalar = Slfx77.Multitool.Core.Models.Export.SceneScalarTaylorNode;

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Bounds new Float32 dot-product error over every grouping of four actual matrix products.</summary>
/// <remarks>
/// A sixteen-entry subset table retains each real product-sum enclosure and the maximum new arithmetic error
/// over all binary partitions. Input uncertainty only widens the operation ranges; the caller propagates its
/// inherited error separately. Unfused products may contribute any error within their bounds, including zero,
/// so fused subsets are also enclosed when their final addition is rounded. Input and output subnormal flushing
/// remain included. Time and stack space are fixed independently of the scene, key count and parameter width.
/// </remarks>
internal static class SceneHierarchyDotArithmetic
{
    private const double MinimumNormal = 1d / 85070591730234615865843651857942052864d;

    /// <summary>Computes a complete arithmetic-only error for one row/column dot without changing its reference.</summary>
    /// <param name="local">Sixteen row-major local references enclosing actual finite Float32 operands.</param>
    /// <param name="parent">Corresponding parent operands, including their inherited uncertainty.</param>
    /// <param name="row">Local row from zero through three.</param><param name="column">Parent column from zero through two.</param>
    /// <returns>A conservative nonnegative error, or infinity if the optional refinement cannot prove finite rounding.</returns>
    internal static double Enclose(Scalar[] local, Scalar[] parent, int row, int column)
    {
        Span<Scalar> left = stackalloc Scalar[4];
        Span<Scalar> right = stackalloc Scalar[4];
        for (var lane = 0; lane < 4; lane++)
        {
            left[lane] = local[row * 4 + lane];
            right[lane] = parent[lane * 4 + column];
        }
        return Enclose(left, right);
    }

    /// <summary>Bounds only new arithmetic for a four-product dot of already stored Float32 operands.</summary>
    /// <param name="leftOperands">Four complete stored-operand envelopes, including inherited uncertainty.</param>
    /// <param name="rightOperands">Four matching stored-operand envelopes.</param>
    /// <returns>A finite arithmetic-only allowance, or infinity when the optional domain cannot be proved.</returns>
    /// <remarks>The complete source-reference operand error must be propagated separately. Raw fused results
    /// and stored results are both admitted; the stored alternative bounds the final rounding of a raw subset.
    /// This overload does not establish finite admission or qualify continuous unrounded leaf operands.</remarks>
    internal static double Enclose(ReadOnlySpan<Scalar> leftOperands, ReadOnlySpan<Scalar> rightOperands)
    {
        if (leftOperands.Length != 4 || rightOperands.Length != 4) return double.PositiveInfinity;
        Span<Bound> sums = stackalloc Bound[16];
        Span<double> errors = stackalloc double[16];
        Span<bool> zero = stackalloc bool[16];
        sums.Clear();
        errors.Clear();
        zero.Clear();
        for (var lane = 0; lane < 4; lane++)
        {
            var slot = 1 << lane;
            var left = leftOperands[lane];
            var right = rightOperands[lane];
            zero[slot] = SceneHierarchyArithmetic.IsRuntimeConstant(left, 0) ||
                         SceneHierarchyArithmetic.IsRuntimeConstant(right, 0);
            if (zero[slot]) continue;
            var a = Actual(left);
            var b = Actual(right);
            sums[slot] = a * b;
            var inputLoss = (Bound.Exact(MinimumNormal) *
                (Bound.Exact(a.Magnitude()) + Bound.Exact(b.Magnitude()) + Bound.Exact(MinimumNormal))).High;
            var unit = SceneHierarchyArithmetic.IsRuntimeConstant(left, 1) ||
                       SceneHierarchyArithmetic.IsRuntimeConstant(left, -1) ||
                       SceneHierarchyArithmetic.IsRuntimeConstant(right, 1) ||
                       SceneHierarchyArithmetic.IsRuntimeConstant(right, -1);
            errors[slot] = Add(Add(inputLoss, unit ? 0 : Store(sums[slot], inputLoss)), MinimumNormal);
        }
        for (var mask = 1; mask < 16; mask++)
        {
            var first = mask & -mask;
            var rest = mask ^ first;
            if (rest == 0) continue;
            zero[mask] = zero[first] && zero[rest];
            if (zero[mask]) continue;
            sums[mask] = sums[first] + sums[rest];
            var maximum = 0d;
            for (var left = (mask - 1) & mask; left > 0; left = (left - 1) & mask)
            {
                var right = mask ^ left;
                if (right == 0 || left > right) continue;
                // Both child results may flush before addition, and the stored sum may flush afterward.
                var before = Add(Add(errors[left], errors[right]), 2 * MinimumNormal);
                var rounding = zero[left] || zero[right] ? 0 : Store(sums[mask], before);
                maximum = Math.Max(maximum, Add(Add(before, rounding), MinimumNormal));
            }
            errors[mask] = maximum;
        }
        return errors[15];
    }

    /// <summary>Uses proven representable constants or the complete actual-operand enclosure.</summary>
    /// <param name="value">A finite Float32 operand with ideal reference and inherited error.</param>
    /// <returns>An interval of actual values, not a replacement for the caller's ideal reference.</returns>
    private static Bound Actual(Scalar value)
    {
        if (SceneHierarchyArithmetic.IsRuntimeConstant(value, 1)) return Bound.Exact(1);
        if (SceneHierarchyArithmetic.IsRuntimeConstant(value, -1)) return Bound.Exact(-1);
        return Bound.FromBounds(value.LowInclusive, value.HighInclusive);
    }

    /// <summary>Bounds one nearest Float32 rounding after all upstream new arithmetic deviations.</summary>
    /// <param name="reference">The sum or product of the actual unrounded input operands.</param>
    /// <param name="error">New upstream rounding and input-flushing error.</param>
    /// <returns>The full-interval store radius, or infinity on an unproved finite domain.</returns>
    private static double Store(Bound reference, double error) =>
        SceneGranny1SrtFloat32StoreBound.MaximumRoundoff(
            Math.BitDecrement(reference.Low - error), Math.BitIncrement(reference.High + error));

    /// <summary>Adds nonnegative bounds outward while preserving an exact zero.</summary>
    /// <param name="first">The first certified error.</param><param name="second">The second certified error.</param>
    /// <returns>A conservative nonnegative sum.</returns>
    private static double Add(double first, double second) => SceneHierarchyArithmetic.Sum(first, second);
}
