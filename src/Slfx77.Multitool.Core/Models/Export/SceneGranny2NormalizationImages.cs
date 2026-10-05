// SPDX-License-Identifier: 0BSD

using Bound = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;
using Domain = Slfx77.Multitool.Core.Models.Export.SceneGranny2DomainInterval;
using Node = Slfx77.Multitool.Core.Models.Export.SceneScalarTaylorNode;
using static Slfx77.Multitool.Core.Models.Export.SceneGranny2ImageRefinement;

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Retains repeated stored-norm correlation in the already admitted native polynomial pose finalizer.</summary>
/// <remarks>The source still evaluates its original six ordered operations. This optional constant-time proof
/// intersects their factor image with an equivalent polynomial centered at norm one, plus the original
/// execution's rounding allowance. It neither imposes a unit quaternion nor changes branch thresholds.</remarks>
internal static class SceneGranny2NormalizationImages
{
    /// <summary>Refines a polynomial normalization factor using the same actual stored norm in every occurrence.</summary>
    /// <param name="original">The admitted original factor image with its proved native output grid.</param>
    /// <param name="storedNorm">The actual Float32 norm image restricted to the eligible polynomial branch.</param>
    /// <param name="precision">The source operation precision used by all six original operations.</param>
    /// <returns>A no-wider factor image with unchanged grid, or the original when the optional proof is unavailable.</returns>
    /// <remarks>The caller retains original branch selection and domain admission, and skips this refinement
    /// for singleton time requests and singleton selected norms. The reference input is the actual stored norm, so its earlier norm-sum
    /// and storage errors are already represented by its image and must not be charged a second time.</remarks>
    internal static Domain Polynomial(Domain original, Domain storedNorm, SceneGranny2Precision precision)
    {
        try
        {
            var norm = ExactImage(storedNorm.Range);
            var residual = Round(Node.Constant(3).Subtract(norm), precision);
            var squared = Round(residual.Multiply(residual), precision);
            var weighted = Round(squared.Multiply(norm), precision);
            var remainder = Round(Node.Constant(12).Subtract(weighted), precision);
            var product = Round(remainder.Multiply(residual), precision);
            var factor = Round(product.Multiply(Node.Constant(.0625)), precision);
            var delta = storedNorm.Range - Bound.Exact(1);
            // ((12-s*(3-s)^2)*(3-s))/16 = 1-d/2+3*d^2/8-5*d^3/16+d^4/16, d=s-1.
            // Only the exact-real reference changes; factor.Error retains every original rounded operation.
            var reference = Bound.Exact(1) + delta * (Bound.Exact(-.5) + delta *
                (Bound.Exact(.375) + delta * (Bound.Exact(-.3125) + delta * Bound.Exact(.0625))));
            return Intersect(original, reference, factor.Error);
        }
        catch (NotSupportedException)
        {
            return original;
        }
    }
}
