// SPDX-License-Identifier: 0BSD

using Bound = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;
using Node = Slfx77.Multitool.Core.Models.Export.SceneScalarTaylorNode;
using static Slfx77.Multitool.Core.Models.Export.SceneGranny1SrtCertificateArithmetic;

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Separates a numeric lane's shared coefficient errors from its independent native reduction and store noise.</summary>
/// <param name="Reference">
///     An outward affine-identity enclosure of the same exact ideal lane, separate from the original
///     Taylor enclosure.
/// </param>
/// <param name="FirstWeight">An outward enclosure of the exact first control difference.</param>
/// <param name="SecondWeight">An outward enclosure of the second difference, or exact zero for linear sources.</param>
/// <param name="FirstError">The common amount or mix coefficient's complete upstream error.</param>
/// <param name="SecondError">The common current coefficient's error, or zero for linear sources.</param>
/// <param name="IndependentError">Only original reduction and final Float32 rounding, with coefficient errors excluded.</param>
/// <param name="IsAvailable">Whether this optional finite decomposition was proved; default retains scalar fallback.</param>
/// <remarks>
///     In exact real arithmetic the stored lane differs from its ideal reference by
///     (B-A)*deltaAmount + eta, or (B-A)*deltaMix + (C-B)*deltaCurrent + eta.
///     Each coefficient perturbation is shared across every lane. Eta includes the source's original operation order
///     over complete runtime coefficient boxes, rather than arithmetic on reassociated controls. Those boxes have zero
///     input error during this rounding-only evaluation, preventing double charging the shared coefficient errors.
///     Differences are outward intervals: subtraction of two widened Float32 controls need not itself be exact binary64.
/// </remarks>
internal readonly record struct SceneGranny1SrtCertificateCoefficientLane(
    Bound Reference,
    Bound FirstWeight,
    Bound SecondWeight,
    double FirstError,
    double SecondError,
    double IndependentError,
    bool IsAvailable)
{
    /// <summary>Separates one shared linear coefficient from the actual two-product weighted reduction.</summary>
    /// <param name="amount">The ideal amount and its complete preceding runtime error.</param>
    /// <param name="first">Exact preceding Float32 control widened to binary64.</param>
    /// <param name="last">Exact selected Float32 control widened to binary64.</param>
    /// <returns>A finite optional decomposition, or unavailable scalar fallback.</returns>
    internal static SceneGranny1SrtCertificateCoefficientLane Linear(Node amount, double first, double last)
    {
        try
        {
            amount.RequireFinite();
            var actual = Runtime(amount);
            var stored = Store(Add(Multiply(Subtract(Node.Constant(1), actual), Node.Constant(first)),
                Multiply(actual, Node.Constant(last))));
            var difference = Bound.Exact(last) - Bound.Exact(first);
            var reference = Bound.Exact(first) + difference * amount.Value;
            return Create(reference, difference, Bound.Exact(0), amount.Error, 0, stored);
        }
        catch (NotSupportedException)
        {
            return default;
        }
    }

    /// <summary>Separates shared mix/current errors from the original three-product, left-reduced quadratic expression.</summary>
    /// <param name="mix">The stored mixed coefficient and its complete preceding error.</param>
    /// <param name="current">The selected-control coefficient and its complete preceding error.</param>
    /// <param name="first">Exact earlier Float32 control widened to binary64.</param>
    /// <param name="middle">Exact preceding Float32 control widened to binary64.</param>
    /// <param name="last">Exact selected Float32 control widened to binary64.</param>
    /// <returns>A finite optional decomposition, or unavailable scalar fallback.</returns>
    internal static SceneGranny1SrtCertificateCoefficientLane Quadratic(Node mix, Node current,
        double first, double middle, double last)
    {
        try
        {
            mix.RequireFinite();
            current.RequireFinite();
            var actualMix = Runtime(mix);
            var actualCurrent = Runtime(current);
            var stored = Store(Add(Add(Multiply(Subtract(Node.Constant(1), actualMix), Node.Constant(first)),
                    Multiply(Subtract(actualMix, actualCurrent), Node.Constant(middle))),
                Multiply(actualCurrent, Node.Constant(last))));
            var firstDifference = Bound.Exact(middle) - Bound.Exact(first);
            var secondDifference = Bound.Exact(last) - Bound.Exact(middle);
            var reference = Bound.Exact(first) + firstDifference * mix.Value + secondDifference * current.Value;
            return Create(reference, firstDifference, secondDifference, mix.Error, current.Error, stored);
        }
        catch (NotSupportedException)
        {
            return default;
        }
    }

    /// <summary>Rejects any nonfinite optional descriptor before it can enter the shared trace.</summary>
    /// <param name="reference">The same ideal function enclosed using its exact affine identity.</param>
    /// <param name="firstWeight">First exact-real control-difference enclosure.</param>
    /// <param name="secondWeight">Second difference enclosure, or exact zero.</param>
    /// <param name="firstError">Finite nonnegative first coefficient error.</param>
    /// <param name="secondError">Finite nonnegative second coefficient error.</param>
    /// <param name="stored">Complete rounding-only result, including the final store.</param>
    /// <returns>The finite descriptor or an unavailable scalar fallback.</returns>
    private static SceneGranny1SrtCertificateCoefficientLane Create(Bound reference, Bound firstWeight,
        Bound secondWeight,
        double firstError, double secondError, Node stored)
    {
        var available = stored.IsFinite && stored.Error >= 0 &&
                        double.IsFinite(reference.Low) && double.IsFinite(reference.High) &&
                        reference.Low <= reference.High &&
                        double.IsFinite(firstError) && firstError >= 0 && double.IsFinite(secondError) &&
                        secondError >= 0 &&
                        double.IsFinite(firstWeight.Low) && double.IsFinite(firstWeight.High) &&
                        firstWeight.Low <= firstWeight.High &&
                        double.IsFinite(secondWeight.Low) && double.IsFinite(secondWeight.High) &&
                        secondWeight.Low <= secondWeight.High;
        return available
            ? new SceneGranny1SrtCertificateCoefficientLane(reference, firstWeight, secondWeight, firstError,
                secondError, stored.Error, true)
            : default;
    }

    /// <summary>Includes every upstream perturbation in the coefficient domain while excluding it from rounding-only noise.</summary>
    /// <param name="coefficient">An already certified ideal coefficient and complete runtime error.</param>
    /// <returns>A derivative-free, zero-error envelope of the actual coefficient.</returns>
    private static Node Runtime(Node coefficient)
    {
        return new Node(Node.Enclose(coefficient.LowInclusive, coefficient.HighInclusive),
            Bound.Exact(0), Bound.Exact(0), 0);
    }
}
