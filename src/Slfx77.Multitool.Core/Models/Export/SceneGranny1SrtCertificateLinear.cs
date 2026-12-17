// SPDX-License-Identifier: 0BSD

using Bound = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;
using Node = Slfx77.Multitool.Core.Models.Export.SceneScalarTaylorNode;
using static Slfx77.Multitool.Core.Models.Export.SceneGranny1SrtCertificateArithmetic;

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Retains the shared coefficient's correlation through the native degree-one numeric expression.</summary>
internal static class SceneGranny1SrtCertificateLinear
{
    /// <summary>Intersects the original scalar error with an independent operation-ordered degree-one bound.</summary>
    /// <param name="amount">The exact-real coefficient and its caller-time, subtraction and division error.</param>
    /// <param name="first">The exact Float32 preceding control, widened to binary64.</param>
    /// <param name="last">The exact Float32 selected control, widened to binary64.</param>
    /// <param name="original">The existing reference, derivatives and complete independently propagated error.</param>
    /// <returns>The unchanged Taylor reference and derivatives with no larger runtime-error bound.</returns>
    /// <remarks>
    ///     Let u be the ideal coefficient, r its actual binary64 result, and A/B the retained controls. The exact-real
    ///     expression evaluated at r differs from the ideal at u by (B-A)*(r-u), including extrapolation and padding.
    ///     The one subtraction, two products and sum of the actual (1-r)*A+r*B schedule are charged separately with
    ///     the existing binary64 arithmetic. Their input has zero error because its interval already encloses every r;
    ///     this keeps those rounding charges distinct from the single correlated coefficient perturbation.
    ///     The final Float32 store uses the correlated ideal affine hull plus both preceding errors. No arithmetic is
    ///     reassociated in the source sampler, no controls are normalized, and no sampled residual enters the proof.
    ///     Work and auxiliary storage are constant. A nonfinite alternative retains the original finite certificate.
    /// </remarks>
    internal static Node Refine(Node amount, double first, double last, Node original)
    {
        try
        {
            var actualAmount = new Node(Node.Enclose(amount.LowInclusive, amount.HighInclusive),
                Bound.Exact(0), Bound.Exact(0), 0);
            var arithmetic = Add(Multiply(Subtract(Node.Constant(1), actualAmount), Node.Constant(first)),
                Multiply(actualAmount, Node.Constant(last)));
            var difference = Bound.Exact(last) - Bound.Exact(first);
            var carried = (Bound.Exact(difference.Magnitude()) * Bound.Exact(amount.Error) +
                           Bound.Exact(arithmetic.Error)).High;
            var reference = Bound.Exact(first) + difference * amount.Value;
            // Use the same complete-input spacing and unique-image proof as quadratic curves.
            // A constant linear channel can otherwise retain a fictitious relative store error.
            var stored = Store(new Node(reference, Bound.Exact(0), Bound.Exact(0), carried));
            return new Node(original.Value, original.First, original.Second, Math.Min(original.Error, stored.Error));
        }
        catch (NotSupportedException)
        {
            return original;
        }
    }
}
