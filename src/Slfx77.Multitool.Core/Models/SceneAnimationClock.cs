// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Models;

/// <summary>Retains an authored frequency, phase and signed source interval without rewriting animation keys.</summary>
/// <remarks>
///     A clip clock can feed a track clock: each maps its input independently. Missing native controller clocks
///     remain absent rather than being represented by reversed sentinel ranges. Mapping has constant time and space costs.
/// </remarks>
public sealed class SceneAnimationClock
{
    /// <summary>Copies a finite ordered clock, preserving zero and negative frequencies and signed time origins.</summary>
    /// <param name="frequency">The finite multiplier applied to input seconds, including zero and negative values.</param>
    /// <param name="phaseSeconds">The finite offset added after multiplication.</param>
    /// <param name="startSeconds">The finite inclusive source start; negative values are preserved.</param>
    /// <param name="stopSeconds">The finite source stop, at least the start; equality defines a held instant.</param>
    /// <param name="cycle">The exact loop, reverse or clamp policy.</param>
    /// <exception cref="ArgumentOutOfRangeException">A value is nonfinite, the range is reversed, or the cycle is undefined.</exception>
    public SceneAnimationClock(float frequency, float phaseSeconds, float startSeconds, float stopSeconds,
        SceneAnimationCycle cycle)
    {
        if (!float.IsFinite(frequency))
        {
            throw new ArgumentOutOfRangeException(nameof(frequency));
        }

        if (!float.IsFinite(phaseSeconds))
        {
            throw new ArgumentOutOfRangeException(nameof(phaseSeconds));
        }

        if (!float.IsFinite(startSeconds))
        {
            throw new ArgumentOutOfRangeException(nameof(startSeconds));
        }

        if (!float.IsFinite(stopSeconds) || stopSeconds < startSeconds)
        {
            throw new ArgumentOutOfRangeException(nameof(stopSeconds));
        }

        if (!Enum.IsDefined(cycle))
        {
            throw new ArgumentOutOfRangeException(nameof(cycle));
        }

        Frequency = frequency;
        PhaseSeconds = phaseSeconds;
        StartSeconds = startSeconds;
        StopSeconds = stopSeconds;
        Cycle = cycle;
    }

    /// <summary>The exact finite multiplier, without imposing a playback direction or a nonzero speed.</summary>
    public float Frequency { get; }

    /// <summary>The exact finite source phase added after frequency scaling.</summary>
    public float PhaseSeconds { get; }

    /// <summary>The inclusive signed source start.</summary>
    public float StartSeconds { get; }

    /// <summary>The signed source stop; excluded for nondegenerate looping and included otherwise.</summary>
    public float StopSeconds { get; }

    /// <summary>The authored interval traversal policy.</summary>
    public SceneAnimationCycle Cycle { get; }

    /// <summary>Maps frequency × seconds + phase into the source interval without advancing mutable state.</summary>
    /// <param name="seconds">Finite input time, including signed output from an upstream clock.</param>
    /// <returns>A finite source time; a zero-length interval always returns its authored start.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The input is nonfinite.</exception>
    /// <remarks>
    ///     Double intermediates avoid Float32 product and interval overflow. Looping uses positive modulo;
    ///     if final Float32 rounding reaches the excluded stop, the preceding representable value is returned.
    ///     Reverse traversal holds neither endpoint beyond its ordinary turnaround instant. Repeated or backward calls
    ///     produce the same result and never accumulate a correction into the source clock.
    /// </remarks>
    public float Map(float seconds)
    {
        if (!float.IsFinite(seconds))
        {
            throw new ArgumentOutOfRangeException(nameof(seconds));
        }

        if (StartSeconds.Equals(StopSeconds))
        {
            return StartSeconds;
        }

        var local = (double)Frequency * seconds + PhaseSeconds;
        if (Cycle == SceneAnimationCycle.Clamp)
        {
            return (float)Math.Clamp(local, StartSeconds, StopSeconds);
        }

        var length = (double)StopSeconds - StartSeconds;
        if (Cycle == SceneAnimationCycle.Loop)
        {
            var mapped = (float)(StartSeconds + PositiveModulo(local - StartSeconds, length));
            if (mapped >= StopSeconds)
            {
                return MathF.BitDecrement(StopSeconds);
            }

            return Math.Max(StartSeconds, mapped);
        }

        var offset = PositiveModulo(local - StartSeconds, length * 2);
        var reverse = offset <= length ? StartSeconds + offset : StopSeconds - (offset - length);
        return (float)Math.Clamp(reverse, StartSeconds, StopSeconds);
    }

    /// <summary>Computes a nonnegative remainder for a finite value and positive finite modulus.</summary>
    /// <param name="value">The frequency-scaled time relative to the source start.</param>
    /// <param name="modulus">One interval for looping or two intervals for reversing.</param>
    /// <returns>The positive remainder, subject only to final double rounding at the modulus.</returns>
    private static double PositiveModulo(double value, double modulus)
    {
        var remainder = value % modulus;
        return remainder < 0 ? remainder + modulus : remainder;
    }
}
