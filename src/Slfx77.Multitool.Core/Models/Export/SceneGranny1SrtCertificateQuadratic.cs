// SPDX-License-Identifier: 0BSD

using Bound = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;
using Node = Slfx77.Multitool.Core.Models.Export.SceneScalarTaylorNode;
using static Slfx77.Multitool.Core.Models.Export.SceneGranny1SrtCertificateArithmetic;

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Retains coefficient correlation through the qualified three-control numeric expression.</summary>
internal static class SceneGranny1SrtCertificateQuadratic
{
    /// <summary>
    ///     Intersects the existing bound with one that charges shared coefficient errors only against control
    ///     differences.
    /// </summary>
    /// <param name="mix">The ideal mixed coefficient and its complete preceding runtime error.</param>
    /// <param name="current">The ideal selected-control coefficient and its preceding runtime error.</param>
    /// <param name="first">The exact earlier Float32 control widened to binary64.</param>
    /// <param name="middle">The exact preceding Float32 control widened to binary64.</param>
    /// <param name="last">The exact selected Float32 control widened to binary64.</param>
    /// <param name="original">The finite original expression, derivatives and independent error bound.</param>
    /// <returns>The original reference and derivatives with no larger complete runtime error.</returns>
    /// <remarks>
    ///     The real expression (1-m)*A+(m-c)*B+c*C equals A+m*(B-A)+c*(C-B). Thus perturbations
    ///     in the two shared coefficients scale their corresponding control differences, even during extrapolation.
    ///     The actual sampler still executes its original two subtractions, three products and two sums in binary64,
    ///     followed by one Float32 store. Their rounding is independently enclosed over complete runtime coefficient
    ///     intervals; the proof does not reassociate execution, replace source controls or infer accuracy from samples.
    ///     Work and storage are constant. An inadmissible alternate enclosure retains the original finite bound.
    /// </remarks>
    internal static Node Refine(Node mix, Node current, double first, double middle, double last, Node original)
    {
        try
        {
            var actualMix = Runtime(mix);
            var actualCurrent = Runtime(current);
            var arithmetic = Add(Add(Multiply(Subtract(Node.Constant(1), actualMix), Node.Constant(first)),
                    Multiply(Subtract(actualMix, actualCurrent), Node.Constant(middle))),
                Multiply(actualCurrent, Node.Constant(last)));
            var firstDifference = Bound.Exact(middle) - Bound.Exact(first);
            var lastDifference = Bound.Exact(last) - Bound.Exact(middle);
            var carried = (Bound.Exact(firstDifference.Magnitude()) * Bound.Exact(mix.Error) +
                           Bound.Exact(lastDifference.Magnitude()) * Bound.Exact(current.Error) +
                           Bound.Exact(arithmetic.Error)).High;
            var reference = Bound.Exact(first) + firstDifference * mix.Value + lastDifference * current.Value;
            var stored = Store(new Node(reference, Bound.Exact(0), Bound.Exact(0), carried));
            return new Node(original.Value, original.First, original.Second, Math.Min(original.Error, stored.Error));
        }
        catch (NotSupportedException)
        {
            return original;
        }
    }

    /// <summary>
    ///     Encloses actual coefficient values while leaving their already charged deviation outside rounding-only
    ///     evaluation.
    /// </summary>
    /// <param name="coefficient">A coefficient with complete upstream runtime error.</param>
    /// <returns>A zero-error constant envelope containing every possible runtime coefficient.</returns>
    private static Node Runtime(Node coefficient)
    {
        return new Node(Node.Enclose(coefficient.LowInclusive, coefficient.HighInclusive),
            Bound.Exact(0), Bound.Exact(0), 0);
    }
}
