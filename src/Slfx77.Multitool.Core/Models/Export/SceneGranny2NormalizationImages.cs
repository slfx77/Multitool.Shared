// SPDX-License-Identifier: 0BSD

using Bound = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;
using Domain = Slfx77.Multitool.Core.Models.Export.SceneGranny2DomainInterval;
using Node = Slfx77.Multitool.Core.Models.Export.SceneScalarTaylorNode;
using static Slfx77.Multitool.Core.Models.Export.SceneGranny2ImageRefinement;

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Retains repeated stored-norm correlation in the already admitted native polynomial pose finalizer.</summary>
/// <remarks>The source still evaluates its original six ordered operations. This optional constant-time proof
/// intersects their factor image with an equivalent polynomial centered at norm one, plus the original
/// execution's rounding allowance. A complete stored-norm domain of at most 256 values can further contract
/// that image using the same native factor kernel. It neither imposes a unit quaternion nor changes branch thresholds.</remarks>
internal static class SceneGranny2NormalizationImages
{
    /// <summary>Refines a polynomial normalization factor using the same actual stored norm in every occurrence.</summary>
    /// <param name="original">The admitted original factor image with its proved native output grid.</param>
    /// <param name="storedNorm">The actual Float32 norm image restricted to the eligible polynomial branch.</param>
    /// <param name="precision">The source operation precision used by all six original operations.</param>
    /// <param name="token">Cancels before refinement, each enumerated norm and final publication.</param>
    /// <returns>A no-wider factor image with unchanged grid, or the original when the optional proof is unavailable.</returns>
    /// <exception cref="OperationCanceledException">Refinement is canceled without publishing a partial image.</exception>
    /// <remarks>The caller retains original branch selection and domain admission, and skips this refinement
    /// for singleton time requests and singleton selected norms. The reference input is the actual stored norm, so its earlier norm-sum
    /// and storage errors are already represented by its image and must not be charged a second time. Complete
    /// enumeration is capped by the existing 256-value image limit and belongs to the enclosing source-cell charge;
    /// it uses constant scratch space. Larger or unavailable domains retain the centered-polynomial proof.</remarks>
    internal static Domain Polynomial(Domain original, Domain storedNorm, SceneGranny2Precision precision,
        CancellationToken token = default)
    {
        token.ThrowIfCancellationRequested();
        Domain refined;
        try
        {
            var factor = NativePolynomialFactor(ExactImage(storedNorm.Range), precision);
            // ((12-s*(3-s)^2)*(3-s))/16 = 1-d/2+3*d^2/8-5*d^3/16+d^4/16, d=s-1.
            // Only the exact-real reference changes; factor.Error retains every original rounded operation.
            var reference = PolynomialReference(storedNorm.Range);
            refined = Intersect(original, reference, factor.Error);
        }
        catch (NotSupportedException)
        {
            token.ThrowIfCancellationRequested();
            return original;
        }
        return StoredNormImage(refined, storedNorm, precision, token);
    }

    /// <summary>Retains the six original ordered native factor operations and every supplied norm error.</summary>
    /// <param name="storedNorm">The already admitted stored norm, with its reference and prior execution error.</param>
    /// <param name="precision">The unchanged PC24 or PC53 operation policy.</param>
    /// <returns>The retained factor graph without adding a Float32 store.</returns>
    /// <exception cref="NotSupportedException">An optional operation has no finite enclosure.</exception>
    /// <remarks>The caller owns original domain and polynomial-branch admission. Work and storage are O(1).
    /// Seeding with an actual stored image charges only the factor operations; supplying a norm graph also
    /// carries that graph's earlier arithmetic and store errors through the same six operations.</remarks>
    internal static Node NativePolynomialFactor(Node storedNorm, SceneGranny2Precision precision)
    {
        var residual = Round(Node.Constant(3).Subtract(storedNorm), precision);
        var squared = Round(residual.Multiply(residual), precision);
        var weighted = Round(squared.Multiply(storedNorm), precision);
        var remainder = Round(Node.Constant(12).Subtract(weighted), precision);
        var product = Round(remainder.Multiply(residual), precision);
        return Round(product.Multiply(Node.Constant(.0625)), precision);
    }

    /// <summary>Encloses the exact-real native factor polynomial centered at squared norm one.</summary>
    /// <param name="norm">The squared-norm reference interval, before any separately charged runtime error.</param>
    /// <returns>The outward polynomial reference image.</returns>
    /// <remarks>This O(1) expression is algebraically identical to the unrounded six-operation factor.
    /// It supplies no native rounding allowance, branch selection, unit projection or source-domain admission.</remarks>
    internal static Bound PolynomialReference(Bound norm)
    {
        var delta = norm - Bound.Exact(1);
        return Bound.Exact(1) + delta * (Bound.Exact(-.5) + delta *
            (Bound.Exact(.375) + delta * (Bound.Exact(-.3125) + delta * Bound.Exact(.0625))));
    }

    /// <summary>Intersects the completed factor proof with every native result in one bounded stored-norm domain.</summary>
    /// <param name="original">The completed centered-polynomial factor image and its original proved grid.</param>
    /// <param name="storedNorm">The complete selected Float32 norm range, with no inferred or sampled values.</param>
    /// <param name="precision">The unchanged native operation precision.</param>
    /// <param name="token">Cancels preflight, each scalar execution and publication.</param>
    /// <returns>The no-wider factor image, retaining the original proof when complete enumeration is unavailable.</returns>
    /// <exception cref="OperationCanceledException">No partial enumeration result is published.</exception>
    /// <remarks>All domain values are evaluated, including values not reachable from the original quaternion.
    /// This superset needs no quaternion/time correlation. Returned factors remain retained binary64 values;
    /// no new Float32 store, source-domain assumption or output-grid inference is introduced.</remarks>
    private static Domain StoredNormImage(Domain original, Domain storedNorm, SceneGranny2Precision precision,
        CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (!double.IsFinite(original.Low) || !double.IsFinite(original.High) || original.Low > original.High ||
            !(storedNorm.Low < storedNorm.High) || storedNorm.Low < .9f || storedNorm.High > 1.1f ||
            !SceneStoredFloatDomain.TryCreate(storedNorm.Range, SceneStoredQuaternionDomain.MaximumTuples,
                false, out var start, out var count)) return original;
        var low = double.PositiveInfinity;
        var high = double.NegativeInfinity;
        try
        {
            var arithmetic = new SceneGrannyCurveArithmetic(precision == SceneGranny2Precision.Pc24);
            for (var index = 0; index < count; index++)
            {
                token.ThrowIfCancellationRequested();
                var norm = SceneStoredFloatDomain.FromOrdered(start + (uint)index);
                var value = SceneGranny2PoseMath.PolynomialNormalizationFactor(norm, arithmetic);
                if (!double.IsFinite(value))
                {
                    token.ThrowIfCancellationRequested();
                    return original;
                }
                low = Math.Min(low, value);
                high = Math.Max(high, value);
            }
        }
        catch (ArithmeticException)
        {
            token.ThrowIfCancellationRequested();
            return original;
        }
        // Strict comparisons retain the preceding proof's endpoint bits on ties.
        low = low > original.Low ? low : original.Low;
        high = high < original.High ? high : original.High;
        token.ThrowIfCancellationRequested();
        if (low > high) return original;
        return new Domain(Bound.FromBounds(low, high), original.QuantumExponent);
    }
}
