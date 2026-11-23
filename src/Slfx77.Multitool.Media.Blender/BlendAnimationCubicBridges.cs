// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>Emits a cubic span too narrow for a native Float32 handle as a LINEAR span inside the cubic buffer.</summary>
/// <remarks>
///     Clock retiming keeps both sides of a Loop wrap (and any other change of value at one instant) as two keys a few
///     Float32 frames apart (<c>docs/scene-animation-clock-lowering.md</c>). Blender stores handle positions as Float32
///     frames, so a handle one third of such a span away collapses onto its key or reaches its neighbor, and no cubic
///     shape
///     exists to retain; Core's <c>RetimeSegments</c> already emits these adjacent-Float32 bridges as LINEAR inside cubic
///     buffers for matrix clocks, and this applies the same rule to every other channel. Both endpoint keys stay exact;
///     the
///     span holds at most a few representable frames, all at the discontinuity the source itself carries, where the clock
///     lowering already lets a sample fall on either side. The test is the same Float32 handle arithmetic
///     <see cref="BlendAnimationNativeCurve" /> refuses on, applied only to the time coordinate: a span whose handle keeps
///     its time but loses a nonzero value displacement is zeroed and reported by
///     <see cref="BlendAnimationNativeOrdinates" />.
/// </remarks>
internal static class BlendAnimationCubicBridges
{
    /// <summary>Returns the segment policies with every handle-collapsing cubic span made LINEAR.</summary>
    /// <param name="times">The native key times in seconds.</param>
    /// <param name="interpolation">The curve's native policy; only CUBICSPLINE curves change.</param>
    /// <param name="segments">The existing outgoing per-interval policies, or null for a uniform curve.</param>
    /// <param name="token">Cancels the traversal.</param>
    /// <returns>The unchanged policies when no span collapses, otherwise a new array with the bridges LINEAR.</returns>
    internal static IReadOnlyList<SceneInterpolation>? Bridge(IReadOnlyList<float> times,
        SceneInterpolation interpolation,
        IReadOnlyList<SceneInterpolation>? segments, CancellationToken token)
    {
        if (interpolation != SceneInterpolation.CubicSpline)
        {
            return segments;
        }

        SceneInterpolation[]? result = null;
        for (var key = 0; key + 1 < times.Count; key++)
        {
            if ((key & 1023) == 0)
            {
                token.ThrowIfCancellationRequested();
            }

            if (segments is not null && segments[key] != SceneInterpolation.CubicSpline)
            {
                continue;
            }

            if (!Collapses(times[key], times[key + 1]))
            {
                continue;
            }

            result ??= segments?.ToArray() ??
                       Enumerable.Repeat(SceneInterpolation.CubicSpline, times.Count - 1).ToArray();
            result[key] = SceneInterpolation.Linear;
        }

        return result ?? segments;
    }

    /// <summary>Whether either handle of the span collapses in Float32 frames, by the validator's own arithmetic.</summary>
    /// <param name="start">The span's first key time in seconds.</param>
    /// <param name="stop">The span's second key time in seconds.</param>
    /// <returns>True when the outgoing handle lands on its key or reaches the next key, or the incoming handle does the same.</returns>
    internal static bool Collapses(float start, float stop)
    {
        var frame = start * BlendAnimationAdmission.FramesPerSecond;
        var next = stop * BlendAnimationAdmission.FramesPerSecond;
        var third = ((double)stop - start) / 3 * BlendAnimationAdmission.FramesPerSecond;
        var outgoing = (float)(frame + third);
        var incoming = (float)(next - third);
#pragma warning disable S1244 // Exact equality mirrors the validator's collapsed-handle test.
        return !float.IsFinite(outgoing) || !float.IsFinite(incoming) || outgoing == frame || outgoing >= next ||
               incoming == next || incoming <= frame;
#pragma warning restore S1244
    }
}
