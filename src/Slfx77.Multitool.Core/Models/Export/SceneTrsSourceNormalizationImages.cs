// SPDX-License-Identifier: 0BSD

using System.Diagnostics.CodeAnalysis;
using B = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Retains a source quaternion component's dependency on its own contribution to the norm.</summary>
/// <remarks>
///     This optional image covers Core's ordered binary64 norm, divisions and final Float32 stores over a box of
///     already stored Float32 inputs. It does not change interpolation, destination sanitation or any reference.
///     The original normalization must first complete its finite admission. Work and storage are constant.
/// </remarks>
public static class SceneTrsSourceNormalizationImages
{
    private const double DoubleArithmetic = 16d / 9007199254740992;

    /// <summary>Bounds source normalization using signed extrema of x / sqrt(x*x + otherSquares).</summary>
    /// <param name="raw">Four finite stored-component intervals from the original sampler.</param>
    /// <param name="images">Receives four complete stored source images, or an empty array on an unsupported box.</param>
    /// <returns>Whether the box excludes the zero quaternion and the optional finite proof completes.</returns>
    /// <remarks>
    ///     Each finite Float32 square is exact in binary64: it needs at most 48 significant bits and every nonzero
    ///     square lies between 2^-298 and 2^256. The four-square sum is below 2^258. Thus all nonzero norm arithmetic
    ///     is normal binary64, without overflow. Three nonnegative additions incur gamma(3) &lt; 4u relative error;
    ///     square root and division each add at most u. Their combined normalized-component displacement is below
    ///     16u in absolute value because the exact normalized magnitude is at most one. This allowance is charged
    ///     before the final nearest-even Float32 store. Exact zero numerators remain exactly zero.
    /// </remarks>
    public static bool TryEnclose(IReadOnlyList<B> raw, out B[] images)
    {
        images = [];
        if (raw.Count != 4)
        {
            return false;
        }

        var excludesZero = false;
        foreach (var component in raw)
        {
            if (!StoredEndpoint(component.Low) || !StoredEndpoint(component.High) || component.Low > component.High)
            {
                return false;
            }

            excludesZero |= component.Low > 0 || component.High < 0;
        }

        if (!excludesZero)
        {
            return false;
        }

        try
        {
            var result = new B[4];
            for (var lane = 0; lane < result.Length; lane++)
            {
                var component = raw[lane];
                if (component.Low.Equals(0d) && component.High.Equals(0d))
                {
                    result[lane] = B.Exact(0);
                    continue;
                }

                var others = OtherSquares(raw, lane);
                // For fixed otherSquares >= 0 the function is nondecreasing in x. Its derivative in
                // otherSquares has sign -x, so each signed endpoint chooses the appropriate norm extremum.
                var minimum = Quotient(component.Low, component.Low < 0 ? others.Low : others.High);
                var maximum = Quotient(component.High, component.High < 0 ? others.High : others.Low);
                var exact = B.FromBounds(minimum.Low, maximum.High);
                var rounded = exact + B.Around(0, DoubleArithmetic);
                // Division by a positive norm cannot change the numerator's sign, even after storage.
                var low = component.Low >= 0 ? Math.Max(0, rounded.Low) : rounded.Low;
                var high = component.High <= 0 ? Math.Min(0, rounded.High) : rounded.High;
                result[lane] = SceneTrsQuaternionImages.Store(B.FromBounds(low, high));
            }

            images = result;
            return true;
        }
        catch (NotSupportedException)
        {
            return false;
        }
    }

    /// <summary>Checks the established input-storage premise before applying the binary64 rounding proof.</summary>
    /// <param name="value">One supplied interval endpoint.</param>
    /// <returns>Whether it is exactly a finite stored Float32 value.</returns>
    [SuppressMessage("Sonar", "S1244", Justification =
        "Exact Float32 representability is a proof premise; a tolerance would admit unstored operands with different rounding bounds.")]
    private static bool StoredEndpoint(double value)
    {
        return double.IsFinite(value) && float.IsFinite((float)value) && ((double)(float)value).Equals(value);
    }

    /// <summary>Encloses the sum of the other three squared components, including every interior zero.</summary>
    /// <param name="raw">Four admitted stored-component intervals.</param>
    /// <param name="excluded">The numerator lane whose squared occurrence remains correlated.</param>
    /// <returns>A finite nonnegative enclosure of the other squared components.</returns>
    private static B OtherSquares(IReadOnlyList<B> raw, int excluded)
    {
        var sum = B.Exact(0);
        for (var lane = 0; lane < raw.Count; lane++)
        {
            if (lane != excluded)
            {
                sum += raw[lane].Square();
            }
        }

        return B.FromBounds(Math.Max(0, sum.Low), sum.High);
    }

    /// <summary>Evaluates one exact-real signed extremum with outward binary64 arithmetic.</summary>
    /// <param name="component">The selected finite stored numerator endpoint.</param>
    /// <param name="otherSquares">The sign-selected nonnegative squared-norm endpoint.</param>
    /// <returns>An enclosure of the exact-real quotient, or exact zero for a zero numerator.</returns>
    /// <exception cref="NotSupportedException">The extremum lacks a strictly positive finite divisor.</exception>
    private static B Quotient(double component, double otherSquares)
    {
        if (component.Equals(0d))
        {
            return B.Exact(0);
        }

        var numerator = B.Exact(component);
        return numerator / (numerator.Square() + B.Exact(otherSquares)).Sqrt();
    }
}
