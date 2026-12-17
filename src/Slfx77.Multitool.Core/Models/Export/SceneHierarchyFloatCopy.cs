// SPDX-License-Identifier: 0BSD

using Bound = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;
using Scalar = Slfx77.Multitool.Core.Models.Export.SceneScalarTaylorNode;

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Proves exact signed Float32 copies through small residual terms in an affine dot product.</summary>
/// <remarks>
///     One product must be a normal Float32 operand multiplied by a proved signed unit. Every other product and
///     principal-free reduction is bounded in absolute magnitude, including its rounding. If their total remains
///     strictly inside the principal value's nearest-rounding cell, induction over all binary groupings and FMA
///     choices proves that each principal-containing stored result is the same signed operand. Input/output
///     subnormal flushing cannot increase a residual magnitude; the principal and its sums remain normal.
///     This optional constant-work proof retains the exact-real dot reference and its inherited input errors.
/// </remarks>
internal static class SceneHierarchyFloatCopy
{
    private const double MinimumNormal = 1d / 85070591730234615865843651857942052864d;

    /// <summary>Bounds a copied principal operand against the unchanged ideal four-product dot expression.</summary>
    /// <param name="local">Sixteen local references and errors enclosing actual Float32 operands.</param>
    /// <param name="parent">Sixteen parent operands with their complete inherited errors.</param>
    /// <param name="row">Local row from zero through three.</param>
    /// <param name="column">Parent column from zero through two.</param>
    /// <param name="reference">The caller's finite exact-real dot expression, whose fields are never replaced.</param>
    /// <param name="error">Receives a complete finite deviation only when one exact-copy proof succeeds.</param>
    /// <returns>Whether a strict normal-range rounding-cell proof exists; otherwise the caller retains its old bound.</returns>
    internal static bool TryEnclose(Scalar[] local, Scalar[] parent, int row, int column, Scalar reference,
        out double error)
    {
        error = 0;
        if (!reference.IsFinite)
        {
            return false;
        }

        for (var lane = 0; lane < 4; lane++)
        {
            var left = local[row * 4 + lane];
            var right = parent[lane * 4 + column];
            if (TryPrincipal(local, parent, row, column, lane, left, right, out error) ||
                TryPrincipal(local, parent, row, column, lane, right, left, out error))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Proves one candidate copy over the full operand domains and all residual operation orders.</summary>
    /// <param name="local">Original local operands.</param>
    /// <param name="parent">Original parent operands.</param>
    /// <param name="row">Dot row.</param>
    /// <param name="column">Dot column.</param>
    /// <param name="principal">Product slot containing the candidate signed unit.</param>
    /// <param name="unit">Operand that must execute as exactly positive or negative one.</param>
    /// <param name="variable">The copied normal Float32 operand, including inherited error.</param>
    /// <param name="error">Receives the symbolic reference difference plus the copied operand's error.</param>
    /// <returns>Whether every candidate-containing reduction remains in the same normal rounding cell.</returns>
    private static bool TryPrincipal(Scalar[] local, Scalar[] parent, int row, int column, int principal,
        Scalar unit, Scalar variable, out double error)
    {
        error = 0;
        int sign;
        if (SceneHierarchyArithmetic.IsRuntimeConstant(unit, 1))
        {
            sign = 1;
        }
        else if (SceneHierarchyArithmetic.IsRuntimeConstant(unit, -1))
        {
            sign = -1;
        }
        else
        {
            return false;
        }

        if (!variable.IsFinite)
        {
            return false;
        }

        var low = variable.LowInclusive;
        var high = variable.HighInclusive;
        if (!(low >= MinimumNormal || high <= -MinimumNormal))
        {
            return false;
        }

        var minimum = Math.Min(Math.Abs(low), Math.Abs(high));
        var residual = 0d;
        var idealResidual = Bound.Exact(0);
        for (var lane = 0; lane < 4; lane++)
        {
            if (lane == principal)
            {
                continue;
            }

            var a = local[row * 4 + lane];
            var b = parent[lane * 4 + column];
            idealResidual += a.Value * b.Value;
            if (SceneHierarchyArithmetic.IsRuntimeConstant(a, 0) ||
                SceneHierarchyArithmetic.IsRuntimeConstant(b, 0))
            {
                continue;
            }

            var magnitude = SceneHierarchyArithmetic.Product(
                Math.Max(Math.Abs(a.LowInclusive), Math.Abs(a.HighInclusive)),
                Math.Max(Math.Abs(b.LowInclusive), Math.Abs(b.HighInclusive)));
            residual = SceneHierarchyArithmetic.Sum(residual,
                SceneHierarchyArithmetic.Sum(magnitude, Float32RoundingBound.MaximumRoundoff(-magnitude, magnitude)));
        }

        // Three residual products require at most two principal-free additions. Absolute sums cover
        // every sign/cancellation, and including product rounding also covers fused products without it.
        for (var addition = 0; addition < 2; addition++)
        {
            residual = SceneHierarchyArithmetic.Sum(residual,
                Float32RoundingBound.MaximumRoundoff(-residual, residual));
        }

        var halfGap = Math.BitDecrement(minimum / 33554432d);
        if (!double.IsFinite(residual) || !(residual < halfGap) ||
            (Bound.Exact(minimum) - Bound.Exact(residual)).Low < MinimumNormal)
        {
            return false;
        }

        // Cancel the shared variable algebraically. Even when the unit's ideal reference differs
        // from its proven stored image, (sign-u)*v keeps that entire mismatch in the returned error.
        var difference = (Bound.Exact(sign) - unit.Value) * variable.Value - idealResidual;
        var complete = SceneHierarchyArithmetic.Sum(variable.Error, difference.Magnitude());
        if (!double.IsFinite(complete))
        {
            return false;
        }

        error = complete;
        return true;
    }
}
