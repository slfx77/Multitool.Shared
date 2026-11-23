// SPDX-License-Identifier: 0BSD

using System.Numerics;

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Partitions representable output instants into monotone source-clock runs.</summary>
/// <remarks>
///     Cycle identity is computed before modulo and Float32 output rounding. Equal mapped endpoint values
///     therefore cannot hide a descending wrap or a complete interior cycle. Searches use the ordered nonnegative
///     Float32 lattice and take at most 31 comparisons, independently of the elapsed duration.
/// </remarks>
public static class SceneClockSampling
{
    /// <summary>Returns the first finite Float32 instant at or after a nonnegative boundary.</summary>
    public static float First(double boundary)
    {
        var value = (float)boundary;
        return value < boundary ? MathF.BitIncrement(value) : value;
    }

    /// <summary>Returns the last Float32 instant strictly before a nonnegative boundary.</summary>
    public static float Last(double boundary)
    {
        var value = (float)boundary;
        return value < boundary ? value : MathF.BitDecrement(value);
    }

    /// <summary>Evaluates the exact nested maps used by the source pose evaluator.</summary>
    public static float Map(SceneAnimationClock? clip, SceneAnimationClock? track, float seconds)
    {
        var local = clip?.Map(seconds) ?? seconds;
        return track?.Map(local) ?? local;
    }

    /// <summary>Finds the closed source-time hull actually reached at representable output instants.</summary>
    /// <param name="clip">The optional outer clock.</param>
    /// <param name="track">The optional inner clock evaluated after the outer Float32 result.</param>
    /// <param name="durationSeconds">Finite nonnegative inclusive output endpoint.</param>
    /// <param name="maximumRanges">The bounded number of visited cycle ranges.</param>
    /// <param name="token">Cancels each range and cycle-boundary search.</param>
    /// <returns>Minimum and maximum actual mapped source seconds, including the terminal instant.</returns>
    /// <remarks>
    ///     Within each unwrapped cycle cell the composed maps are monotone, so endpoint mapping gives
    ///     its exact extrema. The returned hull may contain gaps skipped by wraps or coarse Float32 mapping;
    ///     it does not substitute the clock's entire declared interval for the reached domain.
    /// </remarks>
    /// <exception cref="ArgumentOutOfRangeException">The duration or range bound is invalid.</exception>
    /// <exception cref="NotSupportedException">The bounded cycle traversal cannot complete.</exception>
    public static (float Minimum, float Maximum) ReachedRange(SceneAnimationClock? clip,
        SceneAnimationClock? track, float durationSeconds, int maximumRanges, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (!float.IsFinite(durationSeconds) || durationSeconds < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(durationSeconds));
        }

        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maximumRanges);
        var minimum = Map(clip, track, 0);
        var maximum = minimum;
        foreach (var range in MonotoneRanges(clip, track, 0, durationSeconds, maximumRanges, token))
        {
            token.ThrowIfCancellationRequested();
            var first = Map(clip, track, range.First);
            var last = Map(clip, track, range.Last);
            minimum = Math.Min(minimum, Math.Min(first, last));
            maximum = Math.Max(maximum, Math.Max(first, last));
        }

        return (minimum, maximum);
    }

    /// <summary>Enumerates inclusive Float32 ranges within which both clock maps are monotone.</summary>
    /// <param name="clip">The optional outer clock.</param>
    /// <param name="track">The optional inner clock.</param>
    /// <param name="first">The first included output instant.</param>
    /// <param name="last">The final included output instant.</param>
    /// <param name="maximumRanges">The traversal limit, including ranges that later hold the same value.</param>
    /// <param name="token">Cancels each cycle range and each bounded bisection.</param>
    public static IEnumerable<(float First, float Last)> MonotoneRanges(SceneAnimationClock? clip,
        SceneAnimationClock? track, float first, float last, int maximumRanges, CancellationToken token)
    {
        var count = 0;
        while (first <= last)
        {
            token.ThrowIfCancellationRequested();
            var outerEnd = NextCell(clip, null, first, last, token);
            var outerLast = outerEnd is { } outerChange ? MathF.BitDecrement(outerChange) : last;
            var innerFirst = first;
            while (innerFirst <= outerLast)
            {
                token.ThrowIfCancellationRequested();
                if (++count > maximumRanges)
                {
                    throw SceneBoundResourceFailure.Create(SceneClockMap.RoundingBudgetMessage);
                }

                var innerEnd = NextCell(track, clip, innerFirst, outerLast, token);
                var innerLast = innerEnd is { } innerChange ? MathF.BitDecrement(innerChange) : outerLast;
                yield return (innerFirst, innerLast);
                if (innerEnd is not { } nextInner)
                {
                    break;
                }

                innerFirst = nextInner;
            }

            if (outerEnd is not { } nextOuter)
            {
                break;
            }

            first = nextOuter;
        }
    }

    /// <summary>Finds the first changed value in a monotone range, or null when the whole range holds.</summary>
    /// <remarks>The caller must first partition cycle boundaries with <see cref="MonotoneRanges" />.</remarks>
    public static float? NextChange<T>(float first, float last, Func<float, T> evaluate,
        CancellationToken token) where T : IEquatable<T>
    {
        token.ThrowIfCancellationRequested();
        var value = evaluate(first);
        if (evaluate(last).Equals(value))
        {
            return null;
        }

        var low = BitConverter.SingleToInt32Bits(first);
        var high = BitConverter.SingleToInt32Bits(last);
        while (high - low > 1)
        {
            var middle = low + (high - low) / 2;
            if (evaluate(BitConverter.Int32BitsToSingle(middle)).Equals(value))
            {
                low = middle;
            }
            else
            {
                high = middle;
            }
        }

        return BitConverter.Int32BitsToSingle(high);
    }

    /// <summary>Returns the exact cycle-cell ordinal of a finite binary64 local coordinate.</summary>
    /// <remarks>
    ///     Division rounded to binary64 can move a value beside a wrap into the neighboring integer quotient.
    ///     Integer division of the two dyadic operands avoids that ambiguity, including negative coordinates and large
    ///     authored phases. The quotient remains at most 2,098 bits for finite binary64 operands.
    /// </remarks>
    public static BigInteger Cell(double relative, double length)
    {
        var numerator = Dyadic(relative);
        var denominator = Dyadic(length);
        var shift = numerator.Exponent - denominator.Exponent;
        var left = numerator.Significand;
        var right = denominator.Significand;
        if (shift >= 0)
        {
            left <<= shift;
        }
        else
        {
            right <<= -shift;
        }

        var quotient = BigInteger.DivRem(left, right, out var remainder);
        return remainder.Sign < 0 ? quotient - BigInteger.One : quotient;
    }

    /// <summary>Finds the first change of an unwrapped cycle ordinal on a monotone input range.</summary>
    private static float? NextCell(SceneAnimationClock? clock, SceneAnimationClock? input,
        float first, float last, CancellationToken token)
    {
        if (clock is null || clock.Cycle == SceneAnimationCycle.Clamp ||
            clock.Frequency.Equals(0) || clock.StartSeconds.Equals(clock.StopSeconds))
        {
            return null;
        }

        return NextChange(first, last, seconds =>
        {
            var value = input?.Map(seconds) ?? seconds;
            var relative = (double)clock.Frequency * value + clock.PhaseSeconds - clock.StartSeconds;
            return Cell(relative, (double)clock.StopSeconds - clock.StartSeconds);
        }, token);
    }

    /// <summary>Decomposes a finite binary64 number into its exact signed integer and binary exponent.</summary>
    /// <param name="value">A finite binary64 value; zero decomposes as zero times 2^-1074.</param>
    /// <returns>The signed significand, including the implicit bit of a normal value, and the exponent of its unit.</returns>
    internal static (BigInteger Significand, int Exponent) Dyadic(double value)
    {
        var bits = BitConverter.DoubleToInt64Bits(value);
        var exponent = (int)((bits >> 52) & 0x7ff);
        var significand = new BigInteger(bits & 0x000fffffffffffffL);
        if (exponent != 0)
        {
            significand |= BigInteger.One << 52;
        }

        return (bits < 0 ? -significand : significand, exponent == 0 ? -1074 : exponent - 1075);
    }
}
