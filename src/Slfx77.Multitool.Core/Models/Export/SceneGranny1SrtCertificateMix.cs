// SPDX-License-Identifier: 0BSD

using Bound = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;
using Node = Slfx77.Multitool.Core.Models.Export.SceneScalarTaylorNode;
using static Slfx77.Multitool.Core.Models.Export.SceneGranny1SrtCertificateArithmetic;

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Retains repeated-input correlation in the native quadratic coefficient (u+v)-v*u.</summary>
internal static class SceneGranny1SrtCertificateMix
{
    /// <summary>Intersects the scalar coefficient bound with its exact bilinear perturbation identity.</summary>
    /// <param name="first">Ideal u and all preceding errors, including its native Float32 store.</param>
    /// <param name="second">Ideal v and all preceding caller-time and binary64 errors.</param>
    /// <param name="original">The original stored coefficient's unchanged Taylor data and finite error allowance.</param>
    /// <returns>The same reference and derivatives with a no-larger error, or the original optional-proof fallback.</returns>
    /// <remarks>
    ///     For m(u,v)=u+v-v*u, the exact change is (1-v)*du+(1-u)*dv-du*dv.
    ///     Enclose the first two coefficients over their complete ideal domains and retain the cross term once.
    ///     The inputs may have either sign, lie outside [0,1], or have mutually correlated errors; independent absolute
    ///     perturbation bounds remain valid. Native execution still performs its original add, multiply and subtract
    ///     followed by one Float32 store. Their binary64 rounding is evaluated separately on complete actual input
    ///     boxes with zero incoming error, so upstream errors are not charged twice. The qualified final store encloses
    ///     this total pre-store error against the equivalent ideal reference 1-(1-u)*(1-v). No execution is reassociated,
    ///     no source sampling or budget changes, and no sampled residual participates in the proof. Work is constant.
    /// </remarks>
    internal static Node Refine(Node first, Node second, Node original)
    {
        try
        {
            first.RequireFinite();
            second.RequireFinite();
            var actualFirst = Runtime(first);
            var actualSecond = Runtime(second);
            var arithmetic = Subtract(Add(actualFirst, actualSecond), Multiply(actualSecond, actualFirst));
            var firstFactor = Bound.Exact(1) - second.Value;
            var secondFactor = Bound.Exact(1) - first.Value;
            var firstError = Bound.Exact(first.Error);
            var secondError = Bound.Exact(second.Error);
            var carried = (Bound.Exact(firstFactor.Magnitude()) * firstError +
                           Bound.Exact(secondFactor.Magnitude()) * secondError + firstError * secondError +
                           Bound.Exact(arithmetic.Error)).High;
            var reference = Bound.Exact(1) - secondFactor * firstFactor;
            var stored = Store(new Node(reference, Bound.Exact(0), Bound.Exact(0), carried));
            return new Node(original.Value, original.First, original.Second, Math.Min(original.Error, stored.Error));
        }
        catch (NotSupportedException)
        {
            return original;
        }
    }

    /// <summary>Retains every upstream perturbation in the input domain while excluding it from rounding-only noise.</summary>
    /// <param name="input">An ideal coefficient and its complete preceding runtime error.</param>
    /// <returns>The full actual input box with zero error for original-operation rounding evaluation.</returns>
    private static Node Runtime(Node input)
    {
        return new Node(Node.Enclose(input.LowInclusive, input.HighInclusive),
            Bound.Exact(0), Bound.Exact(0), 0);
    }
}
