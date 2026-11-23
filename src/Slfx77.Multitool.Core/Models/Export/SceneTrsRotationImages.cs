// SPDX-License-Identifier: 0BSD

using System.Diagnostics.CodeAnalysis;
using System.Numerics;
using B = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;
using A = Slfx77.Multitool.Core.Models.Export.SceneTrsBoundArithmetic;

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Encloses stored ordinary quaternion sampling and source normalization on one unchanged key branch.</summary>
/// <remarks>
///     Rounded and fused weights retain the existing four-ulp sine premise. Optional images never replace
///     the caller's finite admission. No destination sanitation or source approximation is performed.
/// </remarks>
public static class SceneTrsRotationImages
{
    /// <summary>Bounds actual raw samples using the specified time-fraction arithmetic.</summary>
    /// <param name="keys">Original finite increasing stored key seconds.</param>
    /// <param name="window">Inclusive stored playback times on this branch, before the last key.</param>
    /// <param name="first">Original first quaternion key.</param>
    /// <param name="last">Original last quaternion key before sign alignment.</param>
    /// <param name="binary32Time">Whether time differences also store to Float32; false uses source binary64 differences.</param>
    /// <param name="raw">Receives all four raw stored component images, or an empty array on failure.</param>
    /// <returns>Whether the complete branch has finite qualified sample images.</returns>
    public static bool TrySample((float First, float Last) keys, (float First, float Last) window,
        Quaternion first, Quaternion last, bool binary32Time, out B[] raw)
    {
        raw = [];
        if (!float.IsFinite(keys.First) || !float.IsFinite(keys.Last) || keys.First >= keys.Last ||
            !float.IsFinite(window.First) || !float.IsFinite(window.Last) || window.First > window.Last ||
            window.First < keys.First || window.Last >= keys.Last || !Finite(first) || !Finite(last))
        {
            return false;
        }

        var cosine = Quaternion.Dot(first, last);
        if (!float.IsFinite(cosine))
        {
            return false;
        }

        if (cosine < 0)
        {
            last = -last;
            cosine = -cosine;
        }

        try
        {
            var numerator = B.FromBounds(window.First, window.Last) - B.Exact(keys.First);
            var denominator = B.Exact(keys.Last) - B.Exact(keys.First);
            var amount = binary32Time
                ? UnitDomain(Store(Store(numerator) / Store(denominator)))
                : UnitDomain(Store(numerator / denominator));
            raw = Sample(first, last, amount, cosine);
            return true;
        }
        catch (NotSupportedException)
        {
            return false;
        }
    }

    /// <summary>Bounds source samples and their actual binary64 normalization without a destination execution.</summary>
    /// <param name="keys">Original finite increasing stored key times.</param>
    /// <param name="window">Included stored times on one unchanged interpolation branch.</param>
    /// <param name="first">Original first quaternion.</param>
    /// <param name="last">Original final quaternion before sign alignment.</param>
    /// <param name="source">Receives four normalized stored source images.</param>
    /// <param name="raw">Receives their four complete raw sample images.</param>
    /// <returns>Whether every source sample and normalization has a qualified finite image.</returns>
    public static bool TryEncloseSource((float First, float Last) keys, (float First, float Last) window,
        Quaternion first, Quaternion last, out B[] source, out B[] raw)
    {
        source = raw = [];
        if (!TrySample(keys, window, first, last, false, out var samples))
        {
            return false;
        }

        try
        {
            var normalized = NormalizeSource(samples);
            source = normalized;
            raw = samples;
            return true;
        }
        catch (NotSupportedException)
        {
            return false;
        }
    }

    /// <summary>Encloses stored weights and the mandatory quaternion result on the selected unchanged SLERP branch.</summary>
    /// <param name="first">First retained key.</param>
    /// <param name="last">Last key after exact sign alignment.</param>
    /// <param name="amount">Actual stored interpolation fraction, enclosed within zero and one.</param>
    /// <param name="cosine">The actual nonnegative stored key dot, after sign alignment.</param>
    /// <returns>Four mandatory Float32 result images covering fused and separately rounded products.</returns>
    /// <exception cref="NotSupportedException">The sine branch leaves its existing qualified constant domain.</exception>
    private static B[] Sample(Quaternion first, Quaternion last, B amount, float cosine)
    {
        var leftWeight = Store(B.Exact(1) - amount);
        var rightWeight = amount;
        if (cosine <= 1f - 1e-6f)
        {
            var omega = MathF.Acos(cosine);
            var inverseSine = 1 / MathF.Sin(omega);
            if (!float.IsFinite(omega) || !(omega > 0) || omega > Math.PI / 2 + .001 ||
                !float.IsFinite(inverseSine) || !(inverseSine > 0))
            {
                throw new NotSupportedException("Ordinary quaternion images have unqualified sine constants.");
            }

            leftWeight = SineWeight(leftWeight, omega, inverseSine);
            rightWeight = SineWeight(rightWeight, omega, inverseSine);
        }

        var a = Values(first);
        var b = Values(last);
        var result = new B[4];
        for (var lane = 0; lane < result.Length; lane++)
        {
            result[lane] = Store(Optional(leftWeight * a[lane]) + Optional(rightWeight * b[lane]));
        }

        if (cosine > 1f - 1e-6f)
        {
            for (var lane = 0; lane < result.Length; lane++)
            {
                result[lane] = SceneTrsWeightedInterpolationImages.Refine(result[lane], amount,
                    (float)a[lane].Low, (float)b[lane].Low, false);
            }
        }

        return result;
    }

    /// <summary>Bounds a stored sine weight using its actual argument domain and the unchanged four-ULP premise.</summary>
    /// <param name="amount">A stored amount or complement within zero and one.</param>
    /// <param name="omega">The qualified stored nonnegative angle.</param>
    /// <param name="inverseSine">The actual stored reciprocal-sine constant used by the sampler.</param>
    /// <returns>Every admitted Float32 sine result multiplied by the retained constant and stored again.</returns>
    /// <exception cref="NotSupportedException">An argument, sine, or product image is not finite.</exception>
    [SuppressMessage("Sonar", "S1244", Justification =
        "The reciprocal relation requires identical stored sine arguments; a tolerance would admit unequal calls.")]
    private static B SineWeight(B amount, float omega, float inverseSine)
    {
        var argument = Store(amount * B.Exact(omega));
        var sine = SceneTrsRotationBounds.SinRange(argument, omega);
        // Four ulps are at most eight unit roundoffs times the local magnitude plus four
        // minimum subnormals. A singleton argument still retains this platform allowance.
        var error = A.Add(A.Multiply(8 * A.UnitRoundoff, sine.Magnitude()), 4d * float.Epsilon);
        var storedSine = Store(sine + B.Around(0, error));
        var original = Store(storedSine * B.Exact(inverseSine));
        if (!argument.Low.Equals(omega) || !argument.High.Equals(omega) || !(storedSine.Low > 0))
        {
            return original;
        }

        // Identical stored arguments call the same deterministic MathF.Sin within this pinned
        // sampling execution. For any admitted sine result s, its reciprocal is RN32(1/s),
        // so |s * RN32(1/s) - 1| <= |s| * reciprocalRoundoff. The sine still ranges over
        // its full four-ULP allowance; no observed sine value or exact unit weight is substituted.
        // Complete the original finite proof above before intersecting this independent relation.
        try
        {
            var reciprocal = B.Exact(1) / storedSine;
            var reciprocalRoundoff = Float32RoundingBound.MaximumRoundoff(reciprocal.Low, reciprocal.High);
            if (!double.IsFinite(reciprocalRoundoff))
            {
                return original;
            }

            var radius = A.Multiply(storedSine.High, reciprocalRoundoff);
            var candidate = Store(B.Around(1, radius));
            var low = Math.Max(original.Low, candidate.Low);
            var high = Math.Min(original.High, candidate.High);
            return low <= high ? B.FromBounds(low, high) : original;
        }
        catch (NotSupportedException)
        {
            return original;
        }
    }

    /// <summary>Encloses Core's ordered binary64 norm and divisions, then stores the four results.</summary>
    /// <param name="raw">Actual stored SLERP component images.</param>
    /// <returns>Normalized source images without introducing the destination's sanitation threshold.</returns>
    /// <exception cref="NotSupportedException">The norm is not proved positive and finite.</exception>
    public static B[] NormalizeSource(B[] raw)
    {
        var squared = raw[0].Square() + raw[1].Square() + raw[2].Square() + raw[3].Square();
        var length = squared.Sqrt();
        RequireLength(length);
        var result = new B[4];
        for (var lane = 0; lane < result.Length; lane++)
        {
            result[lane] = Store(raw[lane] / length);
        }

        // Keep every original finite check and stored image before an independent dependency-aware proof.
        if (SceneTrsSourceNormalizationImages.TryEnclose(raw, out var candidate))
        {
            for (var lane = 0; lane < result.Length; lane++)
            {
                var low = Math.Max(result[lane].Low, candidate[lane].Low);
                var high = Math.Min(result[lane].High, candidate[lane].High);
                if (low <= high)
                {
                    result[lane] = B.FromBounds(low, high);
                }
            }
        }

        return result;
    }

    /// <summary>Checks an actual divisor before any normalized images can be published.</summary>
    /// <param name="length">Enclosed runtime length.</param>
    /// <exception cref="NotSupportedException">The norm may be zero, negative, or nonfinite.</exception>
    private static void RequireLength(B length)
    {
        if (!(length.Low > 0) || !double.IsFinite(length.High))
        {
            throw new NotSupportedException("An ordinary rotation has no finite positive normalization image.");
        }
    }

    /// <summary>Restricts a monotone fraction to its independently known bracketed domain.</summary>
    /// <param name="amount">Rounded quotient of nonnegative, ordered time differences.</param>
    /// <returns>The enclosed stored amount between zero and one.</returns>
    private static B UnitDomain(B amount)
    {
        return B.FromBounds(Math.Max(0, amount.Low), Math.Min(1, amount.High));
    }

    /// <summary>Allows a product store to execute or disappear through fusion.</summary>
    /// <param name="value">The pre-store interval.</param>
    /// <returns>Both execution images.</returns>
    private static B Optional(B value)
    {
        return Hull(value, Store(value));
    }

    /// <summary>Reuses the qualified monotone Float32 store with gradual underflow.</summary>
    /// <param name="value">Complete pre-store interval.</param>
    /// <returns>Actual finite stored endpoints.</returns>
    /// <exception cref="NotSupportedException">The real input or its stored result is nonfinite.</exception>
    private static B Store(B value)
    {
        return SceneTrsQuaternionImages.Store(value);
    }

    /// <summary>Contains two independently proved runtime alternatives.</summary>
    /// <param name="first">First image.</param>
    /// <param name="second">Alternative image.</param>
    /// <returns>The smallest enclosing interval without recentering.</returns>
    private static B Hull(B first, B second)
    {
        return B.FromBounds(Math.Min(first.Low, second.Low), Math.Max(first.High, second.High));
    }

    /// <summary>Copies a raw stored quaternion without normalization or new arithmetic.</summary>
    /// <param name="value">Original XYZW components.</param>
    /// <returns>Four singleton intervals.</returns>
    private static B[] Values(Quaternion value)
    {
        return [B.Exact(value.X), B.Exact(value.Y), B.Exact(value.Z), B.Exact(value.W)];
    }

    /// <summary>Rejects nonfinite input components before selecting a runtime branch.</summary>
    /// <param name="value">A retained quaternion.</param>
    /// <returns>Whether all four components are finite.</returns>
    private static bool Finite(Quaternion value)
    {
        return float.IsFinite(value.X) && float.IsFinite(value.Y) && float.IsFinite(value.Z) && float.IsFinite(value.W);
    }
}
