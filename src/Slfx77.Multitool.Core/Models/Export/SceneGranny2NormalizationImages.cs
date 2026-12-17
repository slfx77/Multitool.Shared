// SPDX-License-Identifier: 0BSD

using Bound = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;
using Domain = Slfx77.Multitool.Core.Models.Export.SceneGranny2DomainInterval;
using Node = Slfx77.Multitool.Core.Models.Export.SceneScalarTaylorNode;
using static Slfx77.Multitool.Core.Models.Export.SceneGranny2ImageRefinement;

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Retains repeated stored-norm correlation in the already admitted native polynomial pose finalizer.</summary>
/// <remarks>
///     The source still evaluates its original six ordered operations. This optional bounded proof
///     intersects their factor image with an equivalent polynomial centered at norm one, plus the original
///     execution's rounding allowance. A complete stored-norm domain of at most 256 values can further contract
///     that image or its paired native-versus-polynomial error using the same native factor kernel. Work is O(K)
///     for K at most 256, with O(1) scratch space. No unit quaternion or changed branch threshold is assumed.
/// </remarks>
internal static class SceneGranny2NormalizationImages
{
    /// <summary>Refines a polynomial normalization factor using the same actual stored norm in every occurrence.</summary>
    /// <param name="original">The admitted original factor image with its proved native output grid.</param>
    /// <param name="storedNorm">The actual Float32 norm image restricted to the eligible polynomial branch.</param>
    /// <param name="precision">The source operation precision used by all six original operations.</param>
    /// <param name="token">Cancels before refinement, each enumerated norm and final publication.</param>
    /// <returns>A no-wider factor image with unchanged grid, or the original when the optional proof is unavailable.</returns>
    /// <exception cref="OperationCanceledException">Refinement is canceled without publishing a partial image.</exception>
    /// <remarks>
    ///     The caller retains original branch selection and domain admission, and skips this refinement
    ///     for singleton time requests and singleton selected norms. The reference input is the actual stored norm, so its
    ///     earlier norm-sum
    ///     and storage errors are already represented by its image and must not be charged a second time. Complete
    ///     enumeration is capped by the existing 256-value image limit and belongs to the enclosing source-cell charge;
    ///     it uses constant scratch space. Larger or unavailable domains retain the centered-polynomial proof.
    /// </remarks>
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
    /// <remarks>
    ///     The caller owns original domain and polynomial-branch admission. Work and storage are O(1).
    ///     Seeding with an actual stored image charges only the factor operations; supplying a norm graph also
    ///     carries that graph's earlier arithmetic and store errors through the same six operations.
    /// </remarks>
    internal static Node NativePolynomialFactor(Node storedNorm, SceneGranny2Precision precision)
    {
        var residual = Round(Node.Constant(3).Subtract(storedNorm), precision);
        var squared = Round(residual.Multiply(residual), precision);
        var weighted = Round(squared.Multiply(storedNorm), precision);
        var remainder = Round(Node.Constant(12).Subtract(weighted), precision);
        var product = Round(remainder.Multiply(residual), precision);
        return Round(product.Multiply(Node.Constant(.0625)), precision);
    }

    /// <summary>Caps an admitted native factor's error using paired stored-norm execution and polynomial transport.</summary>
    /// <param name="storedNorm">The original stored norm graph, including all prior norm and store error.</param>
    /// <param name="originalFactor">The completed six-operation factor graph for exactly that stored norm.</param>
    /// <param name="precision">The unchanged native PC24 or PC53 operation policy.</param>
    /// <param name="token">Cancels preflight, every complete-domain value and final publication.</param>
    /// <returns>The original reference and derivatives with a no-larger error, or the original when refinement is unavailable.</returns>
    /// <exception cref="OperationCanceledException">No partial enumeration result is returned.</exception>
    /// <remarks>
    ///     Original finite-domain and branch admission must finish first. Monotone Float32 endpoint
    ///     conversion encloses every already-stored norm in the widened node; every value in that complete image,
    ///     including a singleton, is evaluated by the original native kernel. Its paired deviation from P(s) is
    ///     added to max|P'| times the incoming stored-norm error, with P' enclosed over the hull of the reference
    ///     and stored images. This retains correlation of repeated norm uses without changing the factor's smooth
    ///     reference. More than 256 values, a branch crossing or unavailable finite evidence keeps the old error.
    ///     Work is O(K) for K at most 256, with O(1) scratch and no persistent cache or new source-work allowance.
    /// </remarks>
    internal static Node RefinePolynomialFactor(Node storedNorm, Node originalFactor,
        SceneGranny2Precision precision, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (!storedNorm.IsFinite || !originalFactor.IsFinite ||
            precision is not (SceneGranny2Precision.Pc24 or SceneGranny2Precision.Pc53))
        {
            return originalFactor;
        }

        var low = (float)storedNorm.LowInclusive;
        var high = (float)storedNorm.HighInclusive;
        if (!(low >= .9f && high <= 1.1f))
        {
            return originalFactor;
        }

        var storedRange = Bound.FromBounds(low, high);
        if (!TryStoredNormEvidence(storedRange, precision, true, token, out _, out var pairedError))
        {
            return originalFactor;
        }

        var hull = Bound.FromBounds(Math.Min(storedNorm.Value.Low, storedRange.Low),
            Math.Max(storedNorm.Value.High, storedRange.High));
        var derivative = PolynomialDerivative(hull).Magnitude();
        var error = (Bound.Exact(pairedError) + Bound.Exact(derivative) * Bound.Exact(storedNorm.Error)).High;
        token.ThrowIfCancellationRequested();
        return double.IsFinite(error)
            ? new Node(originalFactor.Value, originalFactor.First, originalFactor.Second,
                Math.Min(originalFactor.Error, error))
            : originalFactor;
    }

    /// <summary>Encloses the exact-real native factor polynomial centered at squared norm one.</summary>
    /// <param name="norm">The squared-norm reference interval, before any separately charged runtime error.</param>
    /// <returns>The outward polynomial reference image.</returns>
    /// <remarks>
    ///     This O(1) expression is algebraically identical to the unrounded six-operation factor.
    ///     It supplies no native rounding allowance, branch selection, unit projection or source-domain admission.
    /// </remarks>
    internal static Bound PolynomialReference(Bound norm)
    {
        var delta = norm - Bound.Exact(1);
        return Bound.Exact(1) + delta * (Bound.Exact(-.5) + delta *
            (Bound.Exact(.375) + delta * (Bound.Exact(-.3125) + delta * Bound.Exact(.0625))));
    }

    /// <summary>Encloses the exact derivative of the centered factor polynomial with respect to squared norm.</summary>
    /// <param name="norm">The complete squared-norm reference or transport interval.</param>
    /// <returns>The outward image of -.5 + .75d - .9375d-squared + .25d-cubed, where d is norm minus one.</returns>
    /// <remarks>The same O(1) derivative bounds component gradients and transport of already charged norm error.</remarks>
    internal static Bound PolynomialDerivative(Bound norm)
    {
        var delta = norm - Bound.Exact(1);
        return Bound.Exact(-.5) + delta * (Bound.Exact(.75) + delta *
            (Bound.Exact(-.9375) + delta * Bound.Exact(.25)));
    }

    /// <summary>Intersects the completed factor proof with every native result in one bounded stored-norm domain.</summary>
    /// <param name="original">The completed centered-polynomial factor image and its original proved grid.</param>
    /// <param name="storedNorm">The complete selected Float32 norm range, with no inferred or sampled values.</param>
    /// <param name="precision">The unchanged native operation precision.</param>
    /// <param name="token">Cancels preflight, each scalar execution and publication.</param>
    /// <returns>The no-wider factor image, retaining the original proof when complete enumeration is unavailable.</returns>
    /// <exception cref="OperationCanceledException">No partial enumeration result is published.</exception>
    /// <remarks>
    ///     All domain values are evaluated, including values not reachable from the original quaternion.
    ///     This superset needs no quaternion/time correlation. Returned factors remain retained binary64 values;
    ///     no new Float32 store, source-domain assumption or output-grid inference is introduced.
    /// </remarks>
    private static Domain StoredNormImage(Domain original, Domain storedNorm, SceneGranny2Precision precision,
        CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (!double.IsFinite(original.Low) || !double.IsFinite(original.High) || original.Low > original.High ||
            !(storedNorm.Low < storedNorm.High) ||
            !TryStoredNormEvidence(storedNorm.Range, precision, false, token, out var image, out _))
        {
            return original;
        }

        // Strict comparisons retain the preceding proof's endpoint bits on ties.
        var low = image.Low > original.Low ? image.Low : original.Low;
        var high = image.High < original.High ? image.High : original.High;
        token.ThrowIfCancellationRequested();
        if (low > high)
        {
            return original;
        }

        return new Domain(Bound.FromBounds(low, high), original.QuantumExponent);
    }

    /// <summary>Encloses every native factor and optionally its paired exact-polynomial deviation on a complete stored domain.</summary>
    /// <param name="storedNorm">A complete Float32 norm image contained in the polynomial branch.</param>
    /// <param name="precision">The unchanged native operation policy.</param>
    /// <param name="includePairedError">Whether each factor is also compared with P at that same stored norm.</param>
    /// <param name="token">Cancels preflight, each scalar evaluation and publication.</param>
    /// <param name="image">Receives the native factor hull only after complete enumeration succeeds.</param>
    /// <param name="pairedError">Receives the complete paired error when requested, otherwise zero.</param>
    /// <returns>True for finite complete evidence; false retains the caller's original proof.</returns>
    /// <exception cref="OperationCanceledException">Partial evidence is never published.</exception>
    /// <remarks>
    ///     Every stored norm is evaluated, including unreachable values; none are sampled or truncated.
    ///     The existing 256-value cap bounds O(K) work and O(1) scratch. Retained factors are never stored as Float32.
    ///     Image-only callers avoid the paired polynomial arithmetic and retain their existing singleton policy.
    /// </remarks>
    private static bool TryStoredNormEvidence(Bound storedNorm, SceneGranny2Precision precision,
        bool includePairedError,
        CancellationToken token, out Bound image, out double pairedError)
    {
        token.ThrowIfCancellationRequested();
        image = default;
        pairedError = 0;
        if (storedNorm.Low < .9f || storedNorm.High > 1.1f ||
            !SceneStoredFloatDomain.TryCreate(storedNorm, SceneStoredQuaternionDomain.MaximumTuples,
                false, out var start, out var count))
        {
            return false;
        }

        var low = double.PositiveInfinity;
        var high = double.NegativeInfinity;
        var error = 0d;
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
                    return false;
                }

                low = Math.Min(low, value);
                high = Math.Max(high, value);
                if (includePairedError)
                {
                    var difference = (Bound.Exact(value) - PolynomialReference(Bound.Exact(norm))).Magnitude();
                    if (!double.IsFinite(difference))
                    {
                        token.ThrowIfCancellationRequested();
                        return false;
                    }

                    error = Math.Max(error, difference);
                }
            }
        }
        catch (ArithmeticException)
        {
            token.ThrowIfCancellationRequested();
            return false;
        }

        token.ThrowIfCancellationRequested();
        image = Bound.FromBounds(low, high);
        pairedError = error;
        return true;
    }
}
