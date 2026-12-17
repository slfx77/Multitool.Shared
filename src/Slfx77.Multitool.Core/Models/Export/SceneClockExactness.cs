// SPDX-License-Identifier: 0BSD

using System.Diagnostics;
using System.Numerics;

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Proves that <see cref="SceneAnimationClock.Map" /> returns its real affine value on a range of Float32 inputs.</summary>
/// <remarks>
///     The proof is sufficient, never necessary: false means only that exactness is not proven, and callers keep
///     their conservative rounding bound. Inside one Loop cell, one Reverse half-cycle or the Clamp interval, Map computes
///     <c>s*f*t + c0</c> through a short chain of binary64 operations and one Float32 conversion. The product of two
///     Float32
///     values and the binary64 remainder are always exact, so only the additions and subtractions and the final conversion
///     can round, and each is exact when its exact operand is representable. For every Float32 input binade the proof
///     takes
///     each intermediate's lattice (a power of two dividing every value it takes there, because the input is a multiple of
///     the binade's spacing) and its largest magnitude (at the binade's end instants, because each intermediate is affine
///     in
///     the input). It then requires at most 53 significant bits for every binary64 intermediate and a multiple of the
///     Float32 spacing at the largest magnitude for the result. The result's lattice is taken from its closed form, which
///     keeps cancellations such as <c>start + (t - start)</c>. All arithmetic is exact: every quantity involved is an
///     integer
///     multiple of 2^-350. A Loop or Clamp whose frequency is one and whose phase and start are zero takes a constant-time
///     path.
///     A caller that proves one clock on many ranges builds its <see cref="SceneClockExactnessBasis" /> once through
///     <see cref="Basis" />, so the clock-invariant quantities are not scaled again for every range.
/// </remarks>
public static class SceneClockExactness
{
    /// <summary>The binary scale that makes every Float32 value, binary64 clock length and Float32 product an integer.</summary>
    /// <remarks>
    ///     The smallest Float32 product is a multiple of 2^-298, and its binary64 significand carries up to 52 more
    ///     trailing bits.
    /// </remarks>
    private const int Scale = 350;

    /// <summary>The lattice exponent standing for zero, which is a multiple of every power of two.</summary>
    private const long Unbounded = long.MaxValue / 4;

    /// <summary>Proves that <see cref="SceneAnimationClock.Map" /> is exactly affine on every Float32 input of a range.</summary>
    /// <param name="clock">The source clock.</param>
    /// <param name="first">The first Float32 input the clock is evaluated at.</param>
    /// <param name="last">The last Float32 input the clock is evaluated at, at least <paramref name="first" />.</param>
    /// <returns>
    ///     True only when every Float32 input t in [first, last] lies in one Loop cell k, one Reverse half-cycle k or
    ///     the closed Clamp interval, and Map(t) equals s*f*t + c0 exactly. With L the binary64 length b - a that Map itself
    ///     computes: c0 = p - k*L and s = 1 for Loop; c0 = p - 2*k*L and s = 1 on a rising Reverse half;
    ///     c0 = b + a + (2*k + 1)*L - p and s = -1 on a falling Reverse half; c0 = p and s = 1 for Clamp. False when this is
    ///     not proven, and for a zero frequency or a zero-length interval, which hold instead.
    /// </returns>
    /// <exception cref="ArgumentNullException">The clock is null.</exception>
    public static bool IsExact(SceneAnimationClock clock, float first, float last)
    {
        ArgumentNullException.ThrowIfNull(clock);
        return Admissible(clock, first, last) &&
               (IsUnitOrigin(clock, first, last) || ProveByLattice(Basis(clock), first, last));
    }

    /// <summary>
    ///     Proves the same property as <see cref="IsExact(SceneAnimationClock, float, float)" /> with a basis built
    ///     once for its clock.
    /// </summary>
    /// <param name="basis">The clock's basis from <see cref="Basis" />.</param>
    /// <param name="first">The first Float32 input the clock is evaluated at.</param>
    /// <param name="last">The last Float32 input the clock is evaluated at, at least <paramref name="first" />.</param>
    /// <returns>The same verdict as <see cref="IsExact(SceneAnimationClock, float, float)" /> for the basis clock.</returns>
    /// <exception cref="ArgumentNullException">The basis is null.</exception>
    internal static bool IsExactWithBasis(SceneClockExactnessBasis basis, float first, float last)
    {
        ArgumentNullException.ThrowIfNull(basis);
        var clock = basis.Clock;
        return Admissible(clock, first, last) &&
               (IsUnitOrigin(clock, first, last) || ProveByLattice(basis, first, last));
    }

    /// <summary>Scales a clock's range-independent proof quantities once, for proofs on many ranges.</summary>
    /// <param name="clock">The source clock.</param>
    /// <returns>The clock's phase, interval and binary64 length times 2^350, and its frequency's lowest bit.</returns>
    /// <exception cref="ArgumentNullException">The clock is null.</exception>
    internal static SceneClockExactnessBasis Basis(SceneAnimationClock clock)
    {
        ArgumentNullException.ThrowIfNull(clock);
        // Map's own binary64 length, which rounds when the interval spans more than 53 bits.
        return new SceneClockExactnessBasis(clock, Scaled(clock.PhaseSeconds), Scaled(clock.StartSeconds),
            Scaled(clock.StopSeconds),
            Scaled((double)clock.StopSeconds - clock.StartSeconds), LowestBit(Scaled(clock.Frequency)));
    }

    /// <summary>Runs the lattice proof alone, without the constant-time unit-origin path.</summary>
    /// <param name="clock">The source clock.</param>
    /// <param name="first">The first Float32 input.</param>
    /// <param name="last">The last Float32 input.</param>
    /// <returns>The lattice proof's verdict, which the unit-origin path must never exceed on the ranges it accepts.</returns>
    /// <exception cref="ArgumentNullException">The clock is null.</exception>
    internal static bool IsExactByLattice(SceneAnimationClock clock, float first, float last)
    {
        ArgumentNullException.ThrowIfNull(clock);
        return Admissible(clock, first, last) && ProveByLattice(Basis(clock), first, last);
    }

    /// <summary>Whether a finite ordered range and a moving, nondegenerate clock can be proven at all.</summary>
    private static bool Admissible(SceneAnimationClock clock, float first, float last)
    {
        return float.IsFinite(first) && float.IsFinite(last) && first <= last && !clock.Frequency.Equals(0) &&
               clock.StartSeconds < clock.StopSeconds;
    }

    /// <summary>Proves exactness on the Float32 binade lattices of an admissible range.</summary>
    private static bool ProveByLattice(SceneClockExactnessBasis basis, float first, float last)
    {
        var clock = basis.Clock;
        var phase = basis.Phase;
        var start = basis.Start;
        var stop = basis.Stop;
        var length = basis.Length;
        var productFirst = Product(clock, first);
        var productLast = Product(clock, last);
        var intermediates = new List<BigInteger>(4);
        BigInteger offset;
        var sign = 1;
        switch (clock.Cycle)
        {
            case SceneAnimationCycle.Clamp:
                // local = f*t + p is returned as it is, so only the final conversion can round.
                offset = phase;
                break;
            case SceneAnimationCycle.Loop:
            {
                var cell = FloorDivide(productFirst + phase - start, length);
                if (cell != FloorDivide(productLast + phase - start, length))
                {
                    return false;
                }

                intermediates.Add(phase);
                intermediates.Add(phase - start);
                // A negative remainder is corrected by adding the length, an addition that can itself round.
                if (cell.Sign < 0)
                {
                    intermediates.Add(phase - start - cell * length);
                }

                offset = phase - cell * length;
                break;
            }
            case SceneAnimationCycle.Reverse:
            {
                var period = length << 1;
                var cycle = FloorDivide(productFirst + phase - start, period);
                if (cycle != FloorDivide(productLast + phase - start, period))
                {
                    return false;
                }

                var unwrapped = phase - start - cycle * period;
                // Map rises while the remainder is at most the length and falls past it; both ends must agree.
                var rising = productFirst + unwrapped <= length;
                if (rising != productLast + unwrapped <= length)
                {
                    return false;
                }

                intermediates.Add(phase);
                intermediates.Add(phase - start);
                if (cycle.Sign < 0)
                {
                    intermediates.Add(unwrapped);
                }

                if (rising)
                {
                    offset = phase - cycle * period;
                }
                else
                {
                    // stop - (offset - length): the inner subtraction is a binary64 intermediate. The falling constant
                    // keeps Map's rounded length rather than assuming stop - start is exact.
                    var folded = unwrapped - length;
                    intermediates.Add(folded);
                    offset = stop - folded;
                    sign = -1;
                }

                break;
            }
            default:
                return false;
        }

        // Map clamps a Reverse or Clamp result into [a, b] and a Loop result into [a, b); a proven value must not move.
        var valueFirst = sign * productFirst + offset;
        var valueLast = sign * productLast + offset;
        var upperOpen = clock.Cycle == SceneAnimationCycle.Loop;
        if (!Inside(valueFirst, start, stop, upperOpen) || !Inside(valueLast, start, stop, upperOpen))
        {
            return false;
        }

        var frequencyBit = basis.FrequencyBit;
        var intermediateBits = new long[intermediates.Count];
        for (var index = 0; index < intermediates.Count; index++)
        {
            intermediateBits[index] = LowestBit(intermediates[index]);
        }

        var offsetBit = LowestBit(offset);

        // Negative and nonnegative inputs are walked separately, binade by binade in magnitude.
        if (first < 0 && !Walk(first, Math.Min(last, -float.Epsilon)))
        {
            return false;
        }

        return !(last >= 0) || Walk(Math.Max(first, 0), last);

        // <summary>Proves the captured clock arithmetic over every magnitude binade of one same-sign input range.</summary>
        // <param name="low">The inclusive lower Float32 input, within the already admitted clock cell.</param>
        // <param name="high">The inclusive upper Float32 input; the range must not cross from negative to nonnegative.</param>
        // <returns>True when the representability proof succeeds for every reached binade.</returns>
        // <remarks>Reuses captured lattice quantities and tests the extreme binades first; it does not enumerate input samples.</remarks>
        bool Walk(float low, float high)
        {
            var negative = high < 0;
            var small = Math.Abs(negative ? high : low);
            var large = Math.Abs(negative ? low : high);
            var lowest = Binade(small);
            var highest = Binade(large);
            // The lowest binade has the finest input lattice and the highest the largest magnitudes, so one of them
            // usually decides; the binades between follow.
            if (!Representable(lowest) || (highest != lowest && !Representable(highest)))
            {
                return false;
            }

            for (var binade = lowest + 1; binade < highest; binade++)
            {
                if (!Representable(binade))
                {
                    return false;
                }
            }

            return true;

            // <summary>Checks binary64 intermediates and the Float32 result on the reached portion of one input binade.</summary>
            // <param name="binade">The magnitude exponent, or -127 for the zero-and-subnormal binade.</param>
            // <returns>True when the endpoint magnitudes and captured lattice prove every required intermediate and result fits.</returns>
            bool Representable(int binade)
            {
                var from = Math.Max(small, BinadeStart(binade));
                var to = Math.Min(large, BinadeEnd(binade));
                var productFrom = Product(clock, negative ? -from : from);
                var productTo = Product(clock, negative ? -to : to);
                var lattice = frequencyBit + Math.Max(binade, -126) - 23;
                for (var index = 0; index < intermediates.Count; index++)
                {
                    var magnitude = BigInteger.Max(BigInteger.Abs(productFrom + intermediates[index]),
                        BigInteger.Abs(productTo + intermediates[index]));
                    if (!FitsDouble(magnitude, Math.Min(lattice, intermediateBits[index])))
                    {
                        return false;
                    }
                }

                var result = BigInteger.Max(BigInteger.Abs(sign * productFrom + offset),
                    BigInteger.Abs(sign * productTo + offset));
                return FitsSingle(result, Math.Min(lattice, offsetBit));
            }
        }
    }

    /// <summary>The constant-time proof for a unit-frequency Loop or Clamp with zero phase and start on nonnegative inputs.</summary>
    /// <remarks>
    ///     Map computes t - 0 and the remainder t - k*b exactly, and adds nothing else. For a Loop that value v lies
    ///     in [0, b) and is at most t, so its Float32 spacing divides both the spacing of t and the lowest bit of b, and
    ///     therefore v itself: v is a Float32 value, the stop guard cannot fire and the start guard returns v. A Clamp input
    ///     inside [0, b] is returned as it is.
    /// </remarks>
    private static bool IsUnitOrigin(SceneAnimationClock clock, float first, float last)
    {
        if (!clock.Frequency.Equals(1) || !clock.PhaseSeconds.Equals(0) || !clock.StartSeconds.Equals(0) || first < 0)
        {
            return false;
        }

        return clock.Cycle switch
        {
            SceneAnimationCycle.Loop => SceneClockSampling.Cell(first, clock.StopSeconds) ==
                                        SceneClockSampling.Cell(last, clock.StopSeconds),
            SceneAnimationCycle.Clamp => last <= clock.StopSeconds,
            _ => false
        };
    }

    /// <summary>Returns the exact product of the clock frequency and a Float32 input, scaled by 2^350.</summary>
    /// <remarks>
    ///     Two 24-bit significands multiply into at most 48 bits and the exponent stays within binary64's normal
    ///     range, so the binary64 product Map computes is exact.
    /// </remarks>
    private static BigInteger Product(SceneAnimationClock clock, float seconds)
    {
        return Scaled((double)clock.Frequency * seconds);
    }

    /// <summary>Returns a finite binary64 value multiplied by 2^350 as an exact integer.</summary>
    /// <exception cref="UnreachableException">The value is not a multiple of 2^-350, which no clock quantity can be.</exception>
    private static BigInteger Scaled(double value)
    {
        var (significand, exponent) = SceneClockSampling.Dyadic(value);
        var shift = exponent + Scale;
        if (shift >= 0)
        {
            return significand << shift;
        }

        var quotient = BigInteger.DivRem(significand, BigInteger.One << -shift, out var remainder);
        if (!remainder.IsZero)
        {
            throw new UnreachableException("A clock quantity is finer than the exactness scale.");
        }

        return quotient;
    }

    /// <summary>Returns the floor of an exact quotient with a positive divisor.</summary>
    private static BigInteger FloorDivide(BigInteger numerator, BigInteger denominator)
    {
        var quotient = BigInteger.DivRem(numerator, denominator, out var remainder);
        return remainder.Sign < 0 ? quotient - BigInteger.One : quotient;
    }

    /// <summary>Whether a scaled value lies in [start, stop], or in [start, stop) when the stop is excluded.</summary>
    private static bool Inside(BigInteger value, BigInteger start, BigInteger stop, bool upperOpen)
    {
        return value >= start && (upperOpen ? value < stop : value <= stop);
    }

    /// <summary>Returns the exponent of the lowest set bit of a scaled value, or <see cref="Unbounded" /> for zero.</summary>
    private static long LowestBit(BigInteger value)
    {
        return value.IsZero ? Unbounded : (long)BigInteger.TrailingZeroCount(BigInteger.Abs(value)) - Scale;
    }

    /// <summary>Whether every multiple of 2^lattice up to a scaled magnitude has a 53-bit binary64 significand.</summary>
    private static bool FitsDouble(BigInteger magnitude, long lattice)
    {
        return magnitude.IsZero || magnitude.GetBitLength() <= lattice + 53 + Scale;
    }

    /// <summary>Whether every multiple of 2^lattice up to a scaled magnitude is a finite Float32 value.</summary>
    /// <remarks>
    ///     The Float32 spacing only grows with magnitude, so a lattice as coarse as the spacing at the largest
    ///     magnitude is coarse enough for every smaller value too, subnormal values included.
    /// </remarks>
    private static bool FitsSingle(BigInteger magnitude, long lattice)
    {
        if (magnitude.IsZero)
        {
            return true;
        }

        var exponent = magnitude.GetBitLength() - 1 - Scale;
        return exponent < 128 && lattice >= Math.Max(exponent, -126) - 23;
    }

    /// <summary>Returns the Float32 binade of a magnitude: its exponent, or -127 for zero and subnormals.</summary>
    /// <remarks>The sign bit is ignored, so a negative zero is the subnormal binade too.</remarks>
    private static int Binade(float magnitude)
    {
        return ((BitConverter.SingleToInt32Bits(magnitude) & int.MaxValue) >> 23) - 127;
    }

    /// <summary>Returns the smallest Float32 value of a binade, zero for the subnormal binade.</summary>
    private static float BinadeStart(int binade)
    {
        return BitConverter.Int32BitsToSingle((binade + 127) << 23);
    }

    /// <summary>Returns the largest Float32 value of a binade.</summary>
    private static float BinadeEnd(int binade)
    {
        return BitConverter.Int32BitsToSingle(((binade + 128) << 23) - 1);
    }
}
