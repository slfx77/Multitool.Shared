// SPDX-License-Identifier: 0BSD

using System.Diagnostics.CodeAnalysis;
using Bound = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;
using Scalar = Slfx77.Multitool.Core.Models.Export.SceneScalarTaylorNode;

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Bounds new Float32 dot-product error over every grouping of four actual matrix products.</summary>
/// <remarks>
///     A sixteen-entry subset table retains each real product-sum enclosure and the maximum new arithmetic error
///     over all binary partitions. Input uncertainty only widens the operation ranges; the caller propagates its
///     inherited error separately. Unfused products may contribute any error within their bounds, including zero,
///     so fused subsets are also enclosed when their final addition is rounded. Input and output subnormal flushing
///     remain included. Time and stack space are fixed independently of the scene, key count and parameter width.
///     The optional refined proof also retains signed defects relative to the exact sums of the actual unflushed
///     leaves. A proven single-cell store coalesces prior defects; every raw alternative remains in the signed hull.
/// </remarks>
internal static class SceneHierarchyDotArithmetic
{
    private const double MinimumNormal = 1d / 85070591730234615865843651857942052864d;

    /// <summary>Computes a complete arithmetic-only error for one row/column dot without changing its reference.</summary>
    /// <param name="local">Sixteen row-major local references enclosing actual finite Float32 operands.</param>
    /// <param name="parent">Corresponding parent operands, including their inherited uncertainty.</param>
    /// <param name="row">Local row from zero through three.</param>
    /// <param name="column">Parent column from zero through two.</param>
    /// <returns>A conservative nonnegative error, or infinity if the optional refinement cannot prove finite rounding.</returns>
    internal static double Enclose(Scalar[] local, Scalar[] parent, int row, int column)
    {
        return Enclose(local, parent, row, column, false);
    }

    /// <summary>Collects the four actual products for the original or already-admitted refined proof.</summary>
    /// <param name="local">Sixteen local operands.</param>
    /// <param name="parent">Sixteen parent operands.</param>
    /// <param name="row">Local row.</param>
    /// <param name="column">Parent column.</param>
    /// <param name="refineStores">Whether a complete single-cell domain may tighten a store radius.</param>
    /// <returns>A nonnegative arithmetic-only bound, or infinity on an unproved finite domain.</returns>
    private static double Enclose(Scalar[] local, Scalar[] parent, int row, int column, bool refineStores)
    {
        Span<Scalar> left = stackalloc Scalar[4];
        Span<Scalar> right = stackalloc Scalar[4];
        for (var lane = 0; lane < 4; lane++)
        {
            left[lane] = local[row * 4 + lane];
            right[lane] = parent[lane * 4 + column];
        }

        return Enclose(left, right, refineStores);
    }

    /// <summary>Bounds only new arithmetic for a four-product dot of already stored Float32 operands.</summary>
    /// <param name="leftOperands">Four complete stored-operand envelopes, including inherited uncertainty.</param>
    /// <param name="rightOperands">Four matching stored-operand envelopes.</param>
    /// <returns>A finite arithmetic-only allowance, or infinity when the optional domain cannot be proved.</returns>
    /// <remarks>
    ///     The complete source-reference operand error must be propagated separately. Raw fused results
    ///     and stored results are both admitted; the stored alternative bounds the final rounding of a raw subset.
    ///     This overload does not establish finite admission or qualify continuous unrounded leaf operands.
    /// </remarks>
    internal static double Enclose(ReadOnlySpan<Scalar> leftOperands, ReadOnlySpan<Scalar> rightOperands)
    {
        return Enclose(leftOperands, rightOperands, false);
    }

    /// <summary>Encloses all subset reductions with the selected conservative store proof.</summary>
    /// <param name="leftOperands">Four stored Float32 operand envelopes.</param>
    /// <param name="rightOperands">Four matching stored Float32 operand envelopes.</param>
    /// <param name="refineStores">True only for stored-product and rounding-cell refinement after unchanged admission.</param>
    /// <returns>The complete arithmetic-only allowance, or infinity if finite rounding is unproved.</returns>
    private static double Enclose(ReadOnlySpan<Scalar> leftOperands, ReadOnlySpan<Scalar> rightOperands,
        bool refineStores)
    {
        if (leftOperands.Length != 4 || rightOperands.Length != 4)
        {
            return double.PositiveInfinity;
        }

        Span<Bound> sums = stackalloc Bound[16];
        Span<double> errors = stackalloc double[16];
        Span<bool> zero = stackalloc bool[16];
        var defects = refineStores ? stackalloc Bound[16] : [];
        sums.Clear();
        errors.Clear();
        zero.Clear();
        defects.Clear();
        var signedValid = refineStores;
        for (var lane = 0; lane < 4; lane++)
        {
            var slot = 1 << lane;
            var left = leftOperands[lane];
            var right = rightOperands[lane];
            zero[slot] = SceneHierarchyArithmetic.IsRuntimeConstant(left, 0) ||
                         SceneHierarchyArithmetic.IsRuntimeConstant(right, 0);
            if (zero[slot])
            {
                continue;
            }

            var a = Actual(left);
            var b = Actual(right);
            sums[slot] = a * b;
            var inputLoss = (Bound.Exact(MinimumNormal) *
                             (Bound.Exact(a.Magnitude()) + Bound.Exact(b.Magnitude()) + Bound.Exact(MinimumNormal)))
                .High;
            var unit = SceneHierarchyArithmetic.IsRuntimeConstant(left, 1) ||
                       SceneHierarchyArithmetic.IsRuntimeConstant(left, -1) ||
                       SceneHierarchyArithmetic.IsRuntimeConstant(right, 1) ||
                       SceneHierarchyArithmetic.IsRuntimeConstant(right, -1);
            var rounding = unit ? 0 : Store(sums[slot], inputLoss, refineStores);
            var productDefect = default(Bound);
            var hasProductDefect = false;
            // A stored pair's product is exact in binary64. DAZ replaces that product by zero,
            // whose store is exact; inputLoss still charges its complete displacement from the unflushed pair.
            if (refineStores && !unit && SceneHierarchyStoredProductRounding.TryEnclose(a, b,
                    out var productRounding, out productDefect))
            {
                rounding = Math.Min(rounding, productRounding);
                hasProductDefect = true;
            }

            errors[slot] = Add(Add(inputLoss, rounding), MinimumNormal);
            if (signedValid)
            {
                signedValid = double.IsFinite(errors[slot]) && Finite(sums[slot]);
                if (!signedValid)
                {
                    continue;
                }

                var residual = hasProductDefect ? productDefect : Bound.FromBounds(-rounding, rounding);
                var flushing = Add(inputLoss, MinimumNormal);
                defects[slot] = residual + Bound.FromBounds(-flushing, flushing);
                signedValid = Finite(defects[slot]);
            }
        }

        for (var mask = 1; mask < 16; mask++)
        {
            var first = mask & -mask;
            var rest = mask ^ first;
            if (rest == 0)
            {
                continue;
            }

            zero[mask] = zero[first] && zero[rest];
            if (zero[mask])
            {
                continue;
            }

            sums[mask] = sums[first] + sums[rest];
            var maximum = 0d;
            var signedMaximum = default(Bound);
            var hasSignedMaximum = false;
            for (var left = (mask - 1) & mask; left > 0; left = (left - 1) & mask)
            {
                var right = mask ^ left;
                if (right == 0 || left > right)
                {
                    continue;
                }

                // Both child results may flush before addition, and the stored sum may flush afterward.
                var before = Add(Add(errors[left], errors[right]), 2 * MinimumNormal);
                var rounding = zero[left] || zero[right] ? 0 : Store(sums[mask], before, refineStores);
                maximum = Math.Max(maximum, Add(Add(before, rounding), MinimumNormal));
                if (signedValid)
                {
                    var raw = defects[left] + defects[right] + Bound.FromBounds(-2 * MinimumNormal, 2 * MinimumNormal);
                    signedValid = TryPartitionDefect(sums[mask], raw, rounding,
                        zero[left] || zero[right], out var candidate);
                    if (!signedValid)
                    {
                        continue;
                    }

                    signedMaximum = hasSignedMaximum ? Hull(signedMaximum, candidate) : candidate;
                    hasSignedMaximum = true;
                }
            }

            errors[mask] = maximum;
            if (signedValid)
            {
                defects[mask] = signedMaximum;
            }
        }

        return signedValid ? Math.Min(errors[15], defects[15].Magnitude()) : errors[15];
    }

    /// <summary>Encloses one partition's raw and stored defects without adding inherited source-reference error.</summary>
    /// <param name="reference">Exact-real sum image of the actual unflushed leaves, not the ideal source reference.</param>
    /// <param name="raw">Signed child defects plus the existing symmetric child-input flushing allowance.</param>
    /// <param name="rounding">The unchanged unsigned proof's complete store radius for this partition.</param>
    /// <param name="zeroChild">Whether adding a proven zero only repeats the child's already admitted storage choice.</param>
    /// <param name="defect">Complete raw/stored hull with the original output-flushing allowance, or zero on failure.</param>
    /// <returns>False when the optional signed arithmetic cannot establish finite endpoints.</returns>
    /// <remarks>
    ///     All inputs to a single rounding cell produce its constant stored value c, so their net stored
    ///     defect is c-reference. Prior defects are absorbed by that store, not added again. The raw branch is always
    ///     retained, including for fused subsets. Other cells use the existing unsigned radius; no raw value is snapped
    ///     to the Float32 lattice. A failed optional proof preserves the unsigned traversal's result.
    /// </remarks>
    [SuppressMessage("Sonar", "S1244", Justification =
        "Exact equality of finite rounded endpoints proves one rounding cell; approximate equality is unsound.")]
    private static bool TryPartitionDefect(Bound reference, Bound raw, double rounding, bool zeroChild,
        out Bound defect)
    {
        defect = default;
        if (!Finite(reference) || !Finite(raw) || !double.IsFinite(rounding))
        {
            return false;
        }

        var stored = raw;
        if (!zeroChild)
        {
            var input = reference + raw;
            if (!Finite(input))
            {
                return false;
            }

            var low = (float)input.Low;
            var high = (float)input.High;
            if (!float.IsFinite(low) || !float.IsFinite(high))
            {
                return false;
            }

            stored = low.Equals(high)
                ? Bound.Exact(low) - reference
                : raw + Bound.FromBounds(-rounding, rounding);
        }

        if (!Finite(stored))
        {
            return false;
        }

        var result = Hull(raw, stored) + Bound.FromBounds(-MinimumNormal, MinimumNormal);
        if (!Finite(result))
        {
            return false;
        }

        defect = result;
        return true;
    }

    /// <summary>Combines complete finite alternatives without an additional arithmetic rounding charge.</summary>
    private static Bound Hull(Bound first, Bound second)
    {
        return Bound.FromBounds(Math.Min(first.Low, second.Low), Math.Max(first.High, second.High));
    }

    /// <summary>Guards optional interval construction so nonfinite alternatives decline rather than throw.</summary>
    private static bool Finite(Bound value)
    {
        return double.IsFinite(value.Low) && double.IsFinite(value.High);
    }

    /// <summary>Refines new rounding over bounded stored operands and proven Float32 cells after original matrix admission.</summary>
    /// <param name="local">Sixteen complete stored local operand envelopes.</param>
    /// <param name="parent">Sixteen complete stored parent operand envelopes.</param>
    /// <param name="row">Local row from zero through three.</param>
    /// <param name="column">Parent column from zero through two.</param>
    /// <returns>A conservative arithmetic-only error with every grouping, fusion and flushing alternative retained.</returns>
    /// <remarks>This optional refinement does not replace the original product's finite admission or its inherited errors.</remarks>
    internal static double EncloseWithinCells(Scalar[] local, Scalar[] parent, int row, int column)
    {
        return Enclose(local, parent, row, column, true);
    }

    /// <summary>Refines an already-admitted stored skin dot without changing inherited errors or fused alternatives.</summary>
    /// <param name="leftOperands">Four complete stored point envelopes.</param>
    /// <param name="rightOperands">Four complete stored matrix envelopes; continuous blends are not eligible.</param>
    /// <returns>A conservative arithmetic-only bound over every existing grouping and flushing choice.</returns>
    internal static double EncloseWithinCells(ReadOnlySpan<Scalar> leftOperands, ReadOnlySpan<Scalar> rightOperands)
    {
        return Enclose(leftOperands, rightOperands, true);
    }

    /// <summary>Uses proven representable constants or the complete actual-operand enclosure.</summary>
    /// <param name="value">A finite Float32 operand with ideal reference and inherited error.</param>
    /// <returns>An interval of actual values, not a replacement for the caller's ideal reference.</returns>
    private static Bound Actual(Scalar value)
    {
        if (SceneHierarchyArithmetic.IsRuntimeConstant(value, 1))
        {
            return Bound.Exact(1);
        }

        if (SceneHierarchyArithmetic.IsRuntimeConstant(value, -1))
        {
            return Bound.Exact(-1);
        }

        return Bound.FromBounds(value.LowInclusive, value.HighInclusive);
    }

    /// <summary>Bounds one nearest Float32 rounding after all upstream new arithmetic deviations.</summary>
    /// <param name="reference">The sum or product of the actual unrounded input operands.</param>
    /// <param name="error">New upstream rounding and input-flushing error.</param>
    /// <param name="refine">Whether the complete input domain may tighten the original half-spacing bound.</param>
    /// <returns>The full-interval store radius, or infinity on an unproved finite domain.</returns>
    /// <remarks>
    ///     The exact full-interval conversion radius retains partial-cell and binade-boundary information.
    ///     Flushing is charged separately by the caller. Raw fused intermediates remain continuous and are never
    ///     snapped. The original half-spacing proof remains available when refinement is disabled.
    /// </remarks>
    private static double Store(Bound reference, double error, bool refine)
    {
        var low = Math.BitDecrement(reference.Low - error);
        var high = Math.BitIncrement(reference.High + error);
        var original = SceneGranny1SrtFloat32StoreBound.MaximumRoundoff(low, high);
        if (!refine || !double.IsFinite(original))
        {
            return original;
        }

        return Math.Min(original, Float32RoundingBound.MaximumError(low, high));
    }

    /// <summary>Adds nonnegative bounds outward while preserving an exact zero.</summary>
    /// <param name="first">The first certified error.</param>
    /// <param name="second">The second certified error.</param>
    /// <returns>A conservative nonnegative sum.</returns>
    private static double Add(double first, double second)
    {
        return SceneHierarchyArithmetic.Sum(first, second);
    }
}
