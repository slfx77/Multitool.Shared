// SPDX-License-Identifier: 0BSD

using B = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;
using A = Slfx77.Multitool.Core.Models.Export.SceneTrsBoundArithmetic;

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Retains the shared interpolation fraction in an independently rounded weighted sum.</summary>
/// <remarks>
///     Only optional images are refined. Original finite admission runs in the caller first. The actual
///     fraction may vary over the whole interval; no endpoint sampling or equal source/destination execution is
///     assumed. Work and auxiliary storage are constant for one lane.
/// </remarks>
public static class SceneTrsWeightedInterpolationImages
{
    /// <summary>Intersects an admitted stored image with a correlated chord and explicit operation roundoff.</summary>
    /// <param name="original">The independently admitted Float32 output image, retained on optional failure.</param>
    /// <param name="amount">The actual fraction interval between zero and one for this execution.</param>
    /// <param name="first">Exact retained first Float32 lane.</param>
    /// <param name="last">Exact retained last Float32 lane, including its sign.</param>
    /// <param name="binary64">Whether complement, products and addition use binary64 before the final Float32 store.</param>
    /// <returns>A no-wider output image retaining independent stores and fused alternatives.</returns>
    /// <remarks>
    ///     The identity c*A+r*B = A+r*(B-A)+(c-(1-r))*A preserves the shared fraction.
    ///     Complement and both product losses remain separate. Binary32 addition is covered by the final monotone
    ///     store; binary64 addition retains its own allowance before that store. A removed fused-operation store
    ///     contributes zero and is therefore inside the same symmetric allowances.
    /// </remarks>
    public static B Refine(B original, B amount, float first, float last, bool binary64)
    {
        if (!float.IsFinite(first) || !float.IsFinite(last) || amount.Low < 0 || amount.High > 1 ||
            !double.IsFinite(amount.Low) || !double.IsFinite(amount.High))
        {
            return original;
        }

        try
        {
            var a = B.Exact(first);
            var b = B.Exact(last);
            var complement = B.Exact(1) - amount;
            var complementError = Round(complement, binary64);
            var left = (complement + B.Around(0, complementError)) * a;
            var right = amount * b;
            var productError = A.Add(Round(left, binary64), Round(right, binary64));
            var error = A.Add(A.Multiply(complementError, a.Magnitude()), productError);
            if (binary64)
            {
                error = A.Add(error, Round(left + right + B.Around(0, productError), true));
            }

            var chord = a + amount * (b - a);
            var candidate = SceneTrsQuaternionImages.Store(chord + B.Around(0, error));
            var low = Math.Max(original.Low, candidate.Low);
            var high = Math.Min(original.High, candidate.High);
            return low <= high ? B.FromBounds(low, high) : original;
        }
        catch (NotSupportedException)
        {
            return original;
        }
    }

    /// <summary>Bounds one independent rounding operation without omitting gradual underflow.</summary>
    /// <param name="value">Complete pre-operation image, including previous arithmetic losses.</param>
    /// <param name="binary64">Selects binary64 arithmetic rather than a binary32 store.</param>
    /// <returns>A finite absolute radius for nearest-even rounding.</returns>
    /// <exception cref="NotSupportedException">A finite rounded result cannot be enclosed.</exception>
    private static double Round(B value, bool binary64)
    {
        var error = binary64
            ? A.Add(A.Multiply(value.Magnitude(), 1d / 9007199254740992), double.Epsilon)
            : Float32RoundingBound.MaximumError(value.Low, value.High);
        if (!double.IsFinite(error))
        {
            throw new NotSupportedException("A weighted interpolation operation is not finite.");
        }

        return error;
    }
}
