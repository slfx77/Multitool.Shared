// SPDX-License-Identifier: 0BSD

using System.Diagnostics.CodeAnalysis;
using B = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;
using A = Slfx77.Multitool.Core.Models.Export.SceneTrsBoundArithmetic;

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Shared finite interpolation images for stored ordinary vector channels.</summary>
public static class SceneTrsVectorBounds
{
    /// <summary>Bounds both qualified Float32 Lerp schedules around the same exact-time affine reference.</summary>
    /// <param name="first">Finite original first stored component.</param>
    /// <param name="last">Finite final stored component.</param>
    /// <param name="fractionError">The previously admitted nonnegative stored-time fraction error.</param>
    /// <returns>Complete absolute deviation for weighted, difference-form and fused interpolation.</returns>
    /// <exception cref="NotSupportedException">A required operation may leave the finite Float32 profile.</exception>
    /// <remarks>
    ///     The rounded fraction remains in zero through one. The same fraction occurs in both weighted
    ///     terms; only the complement and executed arithmetic receive independent rounding allowances.
    ///     Equal signed-unit controls retain their exact stored result after the original finite checks:
    ///     difference-form interpolation has zero delta; weighted interpolation has exact unit products.
    ///     For a stored fraction at least one half the complement is exact by Sterbenz's lemma. Below
    ///     one half its rounding deviation is at most 2^-25, inside the unit's nearest-even rounding
    ///     cell, including the lower midpoint which rounds to the even unit. Fused evaluation removes
    ///     intermediate rounding without changing that result. Arbitrary equal controls are not exact.
    /// </remarks>
    [SuppressMessage("Sonar", "S1244", Justification =
        "Only exactly equal signed-unit controls prove zero interpolation error; a tolerance would erase real motion or rounding.")]
    public static double DestinationError(float first, float last, double fractionError)
    {
        if (first.Equals(0f) && last.Equals(0f))
        {
            return 0;
        }

        var a = Math.Abs((double)first);
        var b = Math.Abs((double)last);
        var magnitude = Math.Max(a, b);
        var difference = (B.Exact(last) - B.Exact(first)).Magnitude();
        var timing = A.Multiply(difference, fractionError);
        var complement = A.Multiply(a, A.Round(1));
        var weighted = A.Add(timing, A.Add(complement, A.Add(A.Round(A.Add(a, complement)), A.Round(b))));
        weighted = A.Add(weighted, A.Round(A.Add(magnitude, weighted)));
        var differenceError = A.Round(difference);
        var additive = A.Add(timing, A.Add(differenceError, A.Round(A.Add(difference, differenceError))));
        additive = A.Add(additive, A.Round(A.Add(magnitude, additive)));
        var original = Math.Max(weighted, additive);
        return first.Equals(last) && Math.Abs(first).Equals(1f) ? 0 : original;
    }

    /// <summary>Encloses source weighted binary64 interpolation and its final Float32 store around an exact reference.</summary>
    /// <param name="first">Original first stored component.</param>
    /// <param name="last">Original final stored component.</param>
    /// <param name="amount">Exact stored-time fraction interval.</param>
    /// <returns>Common reference, complete source error and source image before optional refinement.</returns>
    /// <exception cref="NotSupportedException">The finite Float32 arithmetic profile cannot be established.</exception>
    public static (B Reference, double Error, B Image) EncloseSource(float first, float last, B amount)
    {
        var magnitude = Math.Max(Math.Abs((double)first), Math.Abs((double)last));
        var reference = B.Exact(first) + (B.Exact(last) - B.Exact(first)) * amount;
        // Retained Float32 operands, binary64 differences/division, weighted products/sum and one Float32 store.
        var arithmetic = A.Multiply(magnitude, 32d / 9007199254740992);
        var error = A.Add(arithmetic, A.Round(A.Add(magnitude, arithmetic)));
        return (reference, error, reference + B.Around(0, error));
    }

    /// <summary>Retains the actual stored interpolation image for one explicitly selected arithmetic profile.</summary>
    /// <param name="keys">Original increasing stored key times.</param>
    /// <param name="window">Inclusive stored-time subdomain on the unchanged key interval.</param>
    /// <param name="values">Original endpoint components.</param>
    /// <param name="binary64">True for source binary64 weighted interpolation; false for Float32 Lerp schedules.</param>
    /// <param name="image">Receives the complete finite stored image or default on failure.</param>
    /// <returns>Whether every intermediate has an admitted image.</returns>
    public static bool TryImage((float First, float Last) keys, (float First, float Last) window,
        (float First, float Last) values, bool binary64, out B image)
    {
        image = default;
        if (!float.IsFinite(keys.First) || !float.IsFinite(keys.Last) || keys.First >= keys.Last ||
            !float.IsFinite(window.First) || !float.IsFinite(window.Last) || window.First > window.Last ||
            window.First < keys.First || window.Last > keys.Last ||
            !float.IsFinite(values.First) || !float.IsFinite(values.Last))
        {
            return false;
        }

        try
        {
            var numerator = B.FromBounds(window.First, window.Last) - B.Exact(keys.First);
            var denominator = B.Exact(keys.Last) - B.Exact(keys.First);
            var first = B.Exact(values.First);
            var last = B.Exact(values.Last);
            if (binary64)
            {
                var amount = UnitDomain(numerator / denominator);
                var stored = Store((B.Exact(1) - amount) * first + amount * last);
                image = SceneTrsWeightedInterpolationImages.Refine(stored, amount, values.First, values.Last, true);
            }
            else
            {
                var amount = UnitDomain(Store(Store(numerator) / Store(denominator)));
                var weighted = Store(Optional(Optional(B.Exact(1) - amount) * first) + Optional(amount * last));
                var difference = Store(first + Optional(Optional(last - first) * amount));
                weighted = SceneTrsWeightedInterpolationImages.Refine(weighted, amount, values.First, values.Last,
                    false);
                image = Hull(weighted, difference);
            }

            return true;
        }
        catch (NotSupportedException)
        {
            return false;
        }
    }

    /// <summary>Intersects a rounded fraction with its independently known bracketed-time domain.</summary>
    /// <param name="amount">An enclosure of the rounded quotient of monotone nonnegative time differences.</param>
    /// <returns>The same actual fraction enclosed within zero and one, including both endpoints.</returns>
    private static B UnitDomain(B amount)
    {
        return B.FromBounds(Math.Max(0, amount.Low), Math.Min(1, amount.High));
    }

    /// <summary>Retains a rounded intermediate and the unrounded value permitted by fused evaluation.</summary>
    /// <param name="value">The complete pre-store interval.</param>
    /// <returns>Both legal execution images.</returns>
    private static B Optional(B value)
    {
        return Hull(value, Store(value));
    }

    /// <summary>Reuses the finite, gradual-underflow, round-to-nearest Float32 image operation.</summary>
    /// <param name="value">The complete real input to a mandatory store.</param>
    /// <returns>Monotone stored endpoints, without a symmetric rounding allowance.</returns>
    /// <exception cref="NotSupportedException">The input or stored endpoints are nonfinite.</exception>
    private static B Store(B value)
    {
        return SceneTrsQuaternionImages.Store(value);
    }

    /// <summary>Contains two qualified execution alternatives without widening their retained endpoints.</summary>
    /// <param name="first">The first actual image.</param>
    /// <param name="second">The alternative image.</param>
    /// <returns>The smallest closed interval containing both alternatives.</returns>
    private static B Hull(B first, B second)
    {
        return B.FromBounds(Math.Min(first.Low, second.Low), Math.Max(first.High, second.High));
    }
}
