// SPDX-License-Identifier: 0BSD

using System.Numerics;

namespace Slfx77.Multitool.Core.Models;

/// <summary>Samples reader-derived quaternion inner points using the verified RE-24 Float32 engine operations.</summary>
/// <remarks>
///     Public since the SA6 GLB certificate (2026-09-26): the Media writer emits every derived key from this
///     sampler's own Float32 output and its tests compare the certificate against it. The PC Float32 policy is the
///     verified Blow
///     FastNormalize. The Xbox 360 estimate policy samples the unit-normalization center (2026-09-27): the same RE-24
///     operation
///     order with each FastNormalize factor replaced by the exactly rounded <c>1f / MathF.Sqrt(s)</c>, which is the Xbox
///     360
///     formula <c>q * vrsqrtefp128(dot(q, q))</c> with a perfect estimate. The hardware estimate only rescales each nested
///     result,
///     so it can move the orientation through the outer blend alone; certified conversion charges that as a separate term.
/// </remarks>
public static class SceneGamebryoSquad
{
    /// <summary>Samples three normalized interpolations, retaining raw key and inner-point signs and amplitude.</summary>
    /// <param name="track">A structurally validated keyed rotation with incoming/key/outgoing quaternion triples.</param>
    /// <param name="seconds">Finite source time after the clip and controller clocks.</param>
    /// <param name="token">Cancels before and between nested interpolations.</param>
    /// <returns>
    ///     The engine's FastNormalized result for the PC policy, the unit-normalization center for the Xbox 360 estimate
    ///     policy, or the raw held key outside the interval and for a single key.
    /// </returns>
    /// <exception cref="NotSupportedException">The track declares no known normalization policy.</exception>
    /// <exception cref="ArithmeticException">Float32 time arithmetic or interpolation produces an undefined quaternion.</exception>
    /// <remarks>
    ///     Time is O(log keys), auxiliary space O(1). Exact internal key times end the preceding segment.
    ///     The caller performs Shared's final normalized-orientation publication; no source keys are rewritten.
    /// </remarks>
    public static Quaternion Sample(SceneTransformTrack track, float seconds, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var center = track.GamebryoSquadPolicy switch
        {
            SceneGamebryoSquadPolicy.PcFloat32 => false,
            SceneGamebryoSquadPolicy.Xbox360Estimate => true,
            _ => throw new NotSupportedException(
                "Gamebryo Squad requires an explicit known nested normalization policy.")
        };
        var times = track.Times;
        if (times.Count == 1 || seconds < times[0])
        {
            return Read(track.Values, 4);
        }

        if (seconds > times[^1])
        {
            return Read(track.Values, (times.Count - 1) * 12 + 4);
        }

        var lower = 1;
        var upper = times.Count - 1;
        while (lower < upper)
        {
            var middle = lower + (upper - lower) / 2;
            if (times[middle] < seconds)
            {
                lower = middle + 1;
            }
            else
            {
                upper = middle;
            }
        }

        var first = (lower - 1) * 12;
        var second = lower * 12;
        var numerator = seconds - times[lower - 1];
        var duration = times[lower] - times[lower - 1];
        var amount = numerator / duration;
        if (!float.IsFinite(numerator) || !float.IsFinite(duration) || !float.IsFinite(amount))
        {
            throw new ArithmeticException("Gamebryo Squad time arithmetic is not finite.");
        }

        var endpoints = Interpolate(Read(track.Values, first + 4), Read(track.Values, second + 4), amount, center);
        token.ThrowIfCancellationRequested();
        var controls = Interpolate(Read(track.Values, first + 8), Read(track.Values, second), amount, center);
        token.ThrowIfCancellationRequested();
        var weight = 2f * amount * (1f - amount);
        var result = Interpolate(endpoints, controls, weight, center);
        token.ThrowIfCancellationRequested();
        return result;
    }

    /// <summary>Applies counter-warped nlerp and the policy's normalization at one nested engine interpolation.</summary>
    /// <param name="first">The first source-signed quaternion, including its original amplitude.</param>
    /// <param name="second">The second quaternion without any shortest-path flip.</param>
    /// <param name="amount">The Float32 segment or outer SQUAD weight.</param>
    /// <param name="center">
    ///     True for the Xbox 360 unit-normalization center <c>1f / MathF.Sqrt(s)</c>, two correctly rounded
    ///     Float32 operations; false for the PC Blow FastNormalize.
    /// </param>
    /// <returns>A finite nonzero normalized quaternion.</returns>
    /// <exception cref="ArithmeticException">The counter-warp or normalization overflows or collapses to zero.</exception>
    private static Quaternion Interpolate(Quaternion first, Quaternion second, float amount, bool center)
    {
        var value = SceneGamebryoRotation.InterpolateComponents(first, second, amount);
        var squared = value.X * value.X + value.Y * value.Y + value.Z * value.Z + value.W * value.W;
        if (!float.IsFinite(squared) || squared == 0)
        {
            throw new ArithmeticException("Gamebryo Squad produced an undefined nested quaternion.");
        }

        var factor = center ? 1f / MathF.Sqrt(squared) : BlowFactor(squared);
        var result = new Quaternion(value.X * factor, factor * value.Y, value.Z * factor, factor * value.W);
        if (!float.IsFinite(result.X) || !float.IsFinite(result.Y) || !float.IsFinite(result.Z) ||
            !float.IsFinite(result.W) ||
            result == default)
        {
            throw new ArithmeticException("Gamebryo Squad FastNormalize produced an undefined quaternion.");
        }

        return result;
    }

    /// <summary>Evaluates the PC Blow FastNormalize factor with its zero, one or two threshold-gated refinements.</summary>
    /// <param name="squared">The positive finite squared length.</param>
    /// <returns>The Float32 reciprocal-length factor in the RE-24 operation order.</returns>
    private static float BlowFactor(float squared)
    {
        var factor = Step(squared);
        if (!(squared > 0.9152119755744934f))
        {
            factor *= Step(factor * factor * squared);
            if (!(squared > 0.6521196961402893f))
            {
                factor *= Step(factor * factor * squared);
            }
        }

        return factor;
    }

    /// <summary>Evaluates the engine's initialized Blow reciprocal-length approximation in Float32 order.</summary>
    /// <param name="squared">The original or refinement squared length.</param>
    /// <returns>The unrefined scale, with RE-24 constants N, F and A.</returns>
    private static float Step(float squared)
    {
        return (squared - 0.9590659737586975f) * -0.5325155854225159f + 1.0214351415634155f;
    }

    /// <summary>Reads one XYZW quaternion without normalizing it or altering source signs.</summary>
    /// <param name="values">Validated complete quaternion triples.</param>
    /// <param name="offset">The first component of the exact key or inner point.</param>
    /// <returns>The retained quaternion value.</returns>
    private static Quaternion Read(IReadOnlyList<float> values, int offset)
    {
        return new Quaternion(values[offset], values[offset + 1], values[offset + 2], values[offset + 3]);
    }
}
