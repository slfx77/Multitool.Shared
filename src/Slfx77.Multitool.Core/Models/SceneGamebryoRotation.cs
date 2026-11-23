// SPDX-License-Identifier: 0BSD

using System.Numerics;

namespace Slfx77.Multitool.Core.Models;

/// <summary>Evaluates the verified Gamebryo counter-warp without applying a reader's sign-chain policy.</summary>
internal static class SceneGamebryoRotation
{
    /// <summary>Interpolates source components in Float32 before the common rotation sampler normalizes the result.</summary>
    /// <param name="first">The first finite quaternion, retaining the caller's amplitude and authored sign.</param>
    /// <param name="second">The next finite quaternion, without shortest-path sign substitution.</param>
    /// <param name="amount">The normalized segment position between zero and one.</param>
    /// <returns>The unnormalized counter-warped component vector; this is not FNV FastNormalize output.</returns>
    internal static Quaternion InterpolateComponents(Quaternion first, Quaternion second, float amount)
    {
        var correction = GetCorrection(first, second);
        var warped = amount <= 0.5f ? CounterWarp(amount, correction) : 1f - CounterWarp(1f - amount, correction);
        return new Quaternion(
            first.X + warped * (second.X - first.X),
            first.Y + warped * (second.Y - first.Y),
            first.Z + warped * (second.Z - first.Z),
            first.W + warped * (second.W - first.W));
    }

    /// <summary>Computes the shared Float32 coefficient used by sampling and analytic export.</summary>
    /// <param name="first">The first finite quaternion, retaining the caller's amplitude and source sign.</param>
    /// <param name="second">The second finite quaternion, without sign substitution.</param>
    /// <returns>The rounded coefficient; no source component is normalized or replaced.</returns>
    internal static float GetCorrection(Quaternion first, Quaternion second)
    {
        // RE-17's interpolation dot order is W, X, Y, Z, distinct from its reader sign-chain dot order.
        var dot = first.W * second.W + first.X * second.X + first.Y * second.Y + first.Z * second.Z;
        var attenuation = 1f - 0.8227969f * dot;
        return 0.5854922f * (attenuation * attenuation);
    }

    /// <summary>Evaluates the first half of the symmetric counter-warp with the verified Float32 operation grouping.</summary>
    /// <param name="amount">The segment position reflected into zero through one half.</param>
    /// <param name="correction">The dot-dependent counter-warp coefficient.</param>
    /// <returns>The warped first-half interpolation amount.</returns>
    private static float CounterWarp(float amount, float correction)
    {
        return amount * (correction + (1f + correction * amount * (amount + amount - 3f)));
    }
}
