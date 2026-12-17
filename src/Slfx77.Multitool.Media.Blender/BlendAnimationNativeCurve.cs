// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>Checks native Float32 F-curve storage and shape-key range before publishing a package.</summary>
internal static class BlendAnimationNativeCurve
{
    /// <summary>Checks already converted buffers, allowing admission to count and validate the same derived keys.</summary>
    /// <param name="source">The original curve carrying its component width and binding family.</param>
    /// <param name="times">The actual native key times after conversion.</param>
    /// <param name="values">The actual native values and optional cubic derivatives.</param>
    /// <param name="interpolation">The native interpolation policy.</param>
    /// <param name="segments">Optional outgoing per-interval policies sharing the curve's value layout.</param>
    /// <param name="token">Cancels each key traversal.</param>
    /// <exception cref="NotSupportedException">Native controls collapse, overflow or exceed the shape-key hard domain.</exception>
    internal static void Validate(BlendAnimationCurve source, IReadOnlyList<float> times,
        IReadOnlyList<float> values, SceneInterpolation interpolation,
        IReadOnlyList<SceneInterpolation>? segments, CancellationToken token)
    {
        var cubic = interpolation == SceneInterpolation.CubicSpline;
        var width = source.Width;
        var morph = source.Property == "MorphWeights";
        for (var key = 0; key < times.Count; key++)
        {
            token.ThrowIfCancellationRequested();
            var frame = times[key] * BlendAnimationAdmission.FramesPerSecond;
            if (frame < 0 || !float.IsFinite(frame))
            {
                throw new NotSupportedException("An unclocked Blender key must have finite nonnegative seconds.");
            }

            for (var component = 0; component < width; component++)
            {
                if ((component & 1023) == 0)
                {
                    token.ThrowIfCancellationRequested();
                }

                var offset = (key * (cubic ? 3 : 1) + (cubic ? 1 : 0)) * width + component;
                var value = values[offset];
                RequireValue(value, morph);
                if (!cubic)
                {
                    continue;
                }

                if (key > 0 && (segments is null || segments[key - 1] == SceneInterpolation.CubicSpline))
                {
                    RequireHandle(frame, value, values[offset - width],
                        -((double)times[key] - times[key - 1]) / 3,
                        times[key - 1] * BlendAnimationAdmission.FramesPerSecond, morph);
                }

                if (key + 1 < times.Count && (segments is null || segments[key] == SceneInterpolation.CubicSpline))
                {
                    RequireHandle(frame, value, values[offset + width],
                        ((double)times[key + 1] - times[key]) / 3,
                        times[key + 1] * BlendAnimationAdmission.FramesPerSecond, morph);
                }
            }
        }
    }

    /// <summary>
    ///     Refuses a collapsed native handle; the writer bridges and zeroes erased handles before validation, so a
    ///     collapse reaching this check is a broken writer contract.
    /// </summary>
    /// <remarks>
    ///     An internal assertion of the writer contract: <see cref="BlendAnimationCubicBridges" /> makes every span whose
    ///     handle time collapses LINEAR, and <see cref="BlendAnimationNativeOrdinates" /> writes a zero derivative, reported
    ///     by a
    ///     <c>native-ordinates</c> row, wherever the Float32 handle ordinate would round onto its key. Both run inside
    ///     <see cref="BlendAnimationCurves.LowerNative" /> before validation, so reaching either collapse clause here means
    ///     the
    ///     writer broke that contract; nonfinite and shape-key-domain handle values remain ordinary refusals.
    /// </remarks>
    private static void RequireHandle(float frame, float value, float derivative, double seconds, float neighbor,
        bool morph)
    {
        var x = (float)(frame + seconds * BlendAnimationAdmission.FramesPerSecond);
        var y = (float)(value + derivative * seconds);
#pragma warning disable S1244 // Exact equality detects an erased nonzero source handle displacement.
        if (!float.IsFinite(x) || x == frame || (seconds > 0 ? x >= neighbor : x <= neighbor) ||
            (derivative != 0 && y == value))
        {
            throw new NotSupportedException(FormattableString.Invariant(
                $"A source cubic handle cannot retain its nonzero displacement in native Float32 coordinates (frame {frame:R}, neighbor {neighbor:R}, value {value:R}, derivative {derivative:R}, seconds {seconds:R}, handle {x:R}/{y:R})."));
        }
#pragma warning restore S1244
        RequireValue(y, morph);
    }

    /// <summary>Uses the convex hull of cubic controls to keep the complete weight curve inside native hard bounds.</summary>
    private static void RequireValue(float value, bool morph)
    {
        if (!float.IsFinite(value) || (morph && value is < -10 or > 10))
        {
            throw new NotSupportedException(
                "A Blender numeric key or handle is nonfinite or outside the shape-key hard domain [-10, 10].");
        }
    }
}
