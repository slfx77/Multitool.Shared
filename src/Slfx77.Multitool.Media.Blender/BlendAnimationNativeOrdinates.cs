// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>Writes a zero derivative where Blender's Float32 cubic handle ordinate rounds onto its own key.</summary>
/// <remarks>
///     <para>
///         Blender stores each FREE handle as a Float32 (frame, value) pair. For a cubic span of Δ seconds the ordinate of
///         a
///         key's handle is the key plus derivative × Δ/3; when that displacement is at most half the Float32 spacing of
///         the key in
///         its direction (see <see cref="MaximumSpacingRatio" /> for the tie), the stored ordinate is the key itself
///         whatever
///         derivative is supplied. No writer can store anything closer to the exact handle, so this pass does not refuse:
///         it writes
///         those derivatives as zero, and admission reports each affected curve with a <c>native-ordinates</c> row. The
///         saved
///         Blender curve is numerically identical either way (a signed zero may differ); only the package derivative and
///         the
///         former refusal change.
///     </para>
///     <para>
///         The selection is <see cref="BlendAnimationNativeCurve" />'s own handle arithmetic, operation for operation: per
///         active CUBICSPLINE span (after <see cref="BlendAnimationCubicBridges" />), the outgoing handle of key k and the
///         incoming
///         handle of key k+1, with seconds = ±((double)t[k+1] - t[k]) / 3, are erased when derivative != 0 and
///         (float)(value + derivative × seconds) == value. Inactive spans (STEP, LINEAR bridges) keep their derivatives,
///         as the
///         validator ignores them.
///     </para>
///     <para>
///         Clocked matrix curves are flattened earlier by <see cref="BlendAnimationMatrixNativePrecision" /> with the same
///         predicate and charged to their 1e-6 matrix budget (reported in their clock-retiming row), so this pass finds
///         nothing
///         further there. That budget is the one remaining refusal path for an erased ordinate: when the charge pushes a
///         clocked
///         matrix curve's aggregate over 1e-6 the whole document still refuses, where this pass would zero and report the
///         same
///         ordinate. It predates this pass and is left for an owner decision. Every other channel, including unclocked
///         matrix
///         curves, is flattened here without a budget: each removed displacement is bounded by
///         <see cref="MaximumSpacingRatio" />
///         of its key's Float32 spacing.
///     </para>
///     <para>
///         Copy-on-write: borrowed source buffers (plain CubicSpline curves) are never mutated, and a curve without an
///         erased
///         ordinate returns its input reference unchanged, so packages without one stay byte-identical.
///     </para>
/// </remarks>
internal static class BlendAnimationNativeOrdinates
{
    /// <summary>
    ///     The largest removed displacement, in units of its key's Float32 spacing in the displacement's direction:
    ///     one half plus 2^-29.
    /// </summary>
    /// <remarks>
    ///     An erased ordinate lies within half a Float32 spacing of its key once rounded to Float32, but the validator
    ///     first rounds the sum to binary64, whose spacing near the key is 2^-29 of the Float32 spacing. A displacement up to
    ///     half of that, 2^-30 of the spacing, above one half can therefore round in binary64 to exactly the Float32 midpoint,
    ///     and
    ///     ties-to-even then returns a key with an even mantissa (value 1.0 at ratio 0.5 + 8.9e-10 is erased). The product
    ///     rounding (2^-53 relative) and this pass's outward interval arithmetic add far less than the remaining 2^-30, so
    ///     0.5 + 2^-29 is never exceeded under IEEE round-to-nearest.
    /// </remarks>
    internal const double MaximumSpacingRatio = 0.5 + 1.0 / (1 << 29);

    /// <summary>Returns the value buffer with every erased active cubic handle derivative written as zero.</summary>
    /// <param name="times">The native key times in seconds, after clock retiming.</param>
    /// <param name="values">
    ///     Key-major values; for CUBICSPLINE each key holds incoming derivatives, values, outgoing
    ///     derivatives.
    /// </param>
    /// <param name="width">The curve's component width.</param>
    /// <param name="interpolation">The curve's native policy; only CUBICSPLINE curves can change.</param>
    /// <param name="segments">The outgoing per-interval policies after the cubic bridges, or null for a uniform curve.</param>
    /// <param name="token">Cancels the traversal every 1,024 spans.</param>
    /// <returns>The input reference and empty evidence when nothing is erased; otherwise a new buffer and its evidence.</returns>
    /// <exception cref="NotSupportedException">
    ///     A zeroed ordinate's displacement exceeds <see cref="MaximumSpacingRatio" /> of
    ///     its key's spacing. This cannot happen under IEEE round-to-nearest and guards a future predicate change.
    /// </exception>
    internal static (IReadOnlyList<float> Values, BlendNativeOrdinateEvidence Evidence) Flatten(
        IReadOnlyList<float> times, IReadOnlyList<float> values, int width, SceneInterpolation interpolation,
        IReadOnlyList<SceneInterpolation>? segments, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (interpolation != SceneInterpolation.CubicSpline)
        {
            return (values, default);
        }

        float[]? result = null;
        var count = 0;
        double maximumRatio = 0, maximumDisplacement = 0;
        float worstSeconds = 0;
        for (var span = 0; span + 1 < times.Count; span++)
        {
            if ((span & 1023) == 0)
            {
                token.ThrowIfCancellationRequested();
            }

            if (segments is not null && segments[span] != SceneInterpolation.CubicSpline)
            {
                continue;
            }

            var outgoing = ((double)times[span + 1] - times[span]) / 3;
            var incoming = -((double)times[span + 1] - times[span]) / 3;
            for (var component = 0; component < width; component++)
            {
                Visit(span, span, span * 3 + 2, component, outgoing);
                Visit(span, span + 1, (span + 1) * 3, component, incoming);
            }
        }

        return result is null
            ? (values, default)
            : (result, new BlendNativeOrdinateEvidence(count, maximumRatio, maximumDisplacement, worstSeconds));

        // Zeroes one handle's derivative when the validator's arithmetic erases it, charging its displacement first.
        // <summary>Zeros one erased cubic-handle derivative in a lazy copy after bounding its displacement relative to key spacing.</summary>
        // <param name="start">The active span's first key index in the captured time list.</param>
        // <param name="key">The endpoint key whose value anchors this handle.</param>
        // <param name="row">The incoming or outgoing derivative row in the key-major cubic buffer.</param>
        // <param name="component">The component within the captured curve width.</param>
        // <param name="seconds">The signed one-third-span handle offset used by the native ordinate predicate.</param>
        // <remarks>Nonfinite keys and unerased handles are unchanged. Accepted erasures update count and maximum-error evidence; source values remain borrowed and unmodified.</remarks>
        // <exception cref="NotSupportedException">The erased displacement exceeds the permitted key-spacing ratio.</exception>
        void Visit(int start, int key, int row, int component, double seconds)
        {
            var value = values[(key * 3 + 1) * width + component];
            var derivativeIndex = row * width + component;
            var derivative = values[derivativeIndex];
            // A nonfinite key is the validator's own refusal (RequireValue), reported there with its own diagnostic.
            if (!float.IsFinite(value) || !Erased(value, derivative, seconds))
            {
                return;
            }

            var displacement = Displacement(times[start], times[start + 1], derivative);
            var ratio = (displacement / SceneClockInterval.Exact(Spacing(value, derivative > 0 == seconds > 0)))
                .Magnitude();
            if (!(ratio <= MaximumSpacingRatio))
            {
                throw new NotSupportedException(
                    "An erased native Bezier ordinate exceeds half its key's Float32 spacing plus the binary64 tie allowance.");
            }

            result ??= values.ToArray();
            result[derivativeIndex] = 0;
            count++;
            maximumRatio = Math.Max(maximumRatio, ratio);
            var magnitude = displacement.Magnitude();
            if (magnitude > maximumDisplacement)
            {
                maximumDisplacement = magnitude;
                worstSeconds = times[key];
            }
        }
    }

    /// <summary>The validator's erased-ordinate clause: a nonzero derivative whose Float32 handle ordinate equals its key.</summary>
    /// <param name="value">The Float32 key value.</param>
    /// <param name="derivative">The Float32 derivative per second on that side of the key.</param>
    /// <param name="seconds">The signed binary64 handle offset in seconds, ±((double)t[k+1] - t[k]) / 3.</param>
    /// <returns>True when <c>derivative != 0 &amp;&amp; (float)(value + derivative * seconds) == value</c>.</returns>
    internal static bool Erased(float value, float derivative, double seconds)
    {
#pragma warning disable S1244 // Exact equality mirrors BlendAnimationNativeCurve's erased-ordinate test.
        return derivative != 0 && (float)(value + derivative * seconds) == value;
#pragma warning restore S1244
    }

    /// <summary>Encloses the removed Bezier control displacement, derivative × (t1 - t0) / 3, over the exact Float32 times.</summary>
    private static SceneClockInterval Displacement(float start, float stop, float derivative)
    {
        return SceneClockInterval.Exact(derivative) *
               (SceneClockInterval.Exact(stop) - SceneClockInterval.Exact(start)) /
               SceneClockInterval.Exact(3);
    }

    /// <summary>The exact binary64 gap from a Float32 key to its neighbor in the displacement's direction.</summary>
    /// <param name="value">The finite Float32 key.</param>
    /// <param name="upward">Whether the displacement is positive.</param>
    /// <returns>The positive gap; at ±float.MaxValue toward infinity, the equal gap on the finite side.</returns>
    internal static double Spacing(float value, bool upward)
    {
        var neighbor = upward ? MathF.BitIncrement(value) : MathF.BitDecrement(value);
        if (!float.IsFinite(neighbor))
        {
            neighbor = upward ? MathF.BitDecrement(value) : MathF.BitIncrement(value);
        }

        return Math.Abs((double)neighbor - value);
    }
}
