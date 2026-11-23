// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>Keeps native quaternion key signs continuous across adjacent-Float32 LINEAR bridges.</summary>
/// <remarks>
///     <para>
///         Clock retiming keeps both sides of a Loop wrap as two keys one Float32 step apart, and
///         <see cref="BlendAnimationCubicBridges" /> emits that span LINEAR. When the source quaternion reaches the
///         equivalent
///         orientation with the opposite sign by the end of its cycle (a rotor turning a full circle ends at -q), the two
///         keys of
///         the bridge have a negative dot product, and component-LINEAR interpolation between q and -q passes through a
///         zero-length quaternion. The importer's native amplitude proof and its hemisphere rule refuse such a package.
///     </para>
///     <para>
///         Where a LINEAR span has no representable Float32 frame strictly between its keys and a negative dot product,
///         the
///         sign of the later key and every key after it is reversed: the value and, in a cubic buffer, both tangents. Each
///         bridge
///         is decided on the unflipped values, so successive bridges alternate: a clip playing several Loop cycles of such
///         a rotor
///         negates every other cycle, and a sign latched at the first bridge would leave the second one between q and -q.
///         Negating a quaternion keeps its orientation, and every span after a bridge has both endpoints (and the tangents
///         it
///         uses) negated, so its normalized curve is unchanged. The bridge itself changes from the long way to the short
///         way,
///         but Blender evaluates F-curves at Float32 frames and no Float32 frame lies inside it, so no pose the action
///         itself
///         evaluates changes (the action alone at full influence, as the importer assigns it). NLA blending at partial
///         influence
///         (influence below one, blend in or out) and Combine mode's quaternion power mix the keys against the lower stack
///         and so
///         depend on key signs, as they already depend on the raw source signs. Spans whose interior is representable are
///         never
///         flipped: a cubic or LINEAR span of a raw ComponentPolynomial curve with a negative dot product is authored
///         content (it
///         travels the long way on purpose) and keeps its signs, and STEP spans need no continuity.
///     </para>
///     <para>The dot product is the importer's own arithmetic: the four exact Float32 products summed in order in double.</para>
/// </remarks>
internal static class BlendAnimationQuaternionSigns
{
    /// <summary>
    ///     Whether <see cref="BlendAnimationCurves.Lower" /> continues this channel's key signs, and so whether its
    ///     sign-continuity fidelity row is computed; both use this one predicate.
    /// </summary>
    /// <param name="curve">A source channel.</param>
    /// <returns>True for every keyed quaternion rotation except Gamebryo Squad.</returns>
    /// <remarks>
    ///     <para>
    ///         The source interpolation is not consulted: a STEP source lowers to STEP spans, which never change the running
    ///         sign, so <see cref="Count" /> is zero there without a separate guard.
    ///     </para>
    ///     <para>
    ///         Constant channels lower to a single held key and have no span. Gamebryo Squad is excluded because its keys
    ///         already satisfy the rule: <see cref="BlendAnimationGamebryoSquadCurves.RequireNative" /> refuses, on the
    ///         source-time
    ///         keys and again on the retimed keys, any LINEAR interval whose exact dot product is not positive, so a Squad
    ///         bridge
    ///         never has a negative dot, and the row would otherwise re-run the Squad certificate for a count that is zero.
    ///         The
    ///         admission domain check still runs the importer's hemisphere rule on the packaged Squad keys.
    ///     </para>
    /// </remarks>
    internal static bool Applies(BlendAnimationCurve curve)
    {
        return curve.Property == "Rotation" &&
               curve.State == SceneAnimationChannelState.Keyed && !BlendAnimationGamebryoSquadCurves.IsSquad(curve);
    }

    /// <summary>
    ///     Returns the values with the sign of every key after each negative-dot adjacent-Float32 LINEAR bridge
    ///     reversed, so keys after an odd number of such bridges are negated.
    /// </summary>
    /// <param name="times">The native key times in seconds.</param>
    /// <param name="values">Four XYZW components per key, or in/value/out triples of four for CUBICSPLINE.</param>
    /// <param name="interpolation">The native uniform policy.</param>
    /// <param name="segments">Optional outgoing per-interval policies of a cubic buffer.</param>
    /// <param name="token">Cancels the key traversal before any buffer is returned.</param>
    /// <returns>The original buffer when no sign changes, otherwise a new privately owned buffer; the input is never modified.</returns>
    /// <exception cref="ArgumentException">The value count does not match four components per key in the declared layout.</exception>
    internal static IReadOnlyList<float> Continue(IReadOnlyList<float> times, IReadOnlyList<float> values,
        SceneInterpolation interpolation, IReadOnlyList<SceneInterpolation>? segments, CancellationToken token)
    {
        var stride = Stride(times, values, interpolation);
        float[]? result = null;
        var negate = false;
        for (var key = 1; key < times.Count; key++)
        {
            if ((key & 1023) == 0)
            {
                token.ThrowIfCancellationRequested();
            }

            if (Changes(times, values, interpolation, segments, key, stride))
            {
                negate = !negate;
            }

            if (!negate)
            {
                continue;
            }

            result ??= values.ToArray();
            for (var index = key * stride; index < (key + 1) * stride; index++)
            {
                result[index] = -values[index];
            }
        }

        token.ThrowIfCancellationRequested();
        return result ?? values;
    }

    /// <summary>Counts the bridges at which <see cref="Continue" /> changes the running sign, without allocating.</summary>
    /// <param name="times">The native key times in seconds.</param>
    /// <param name="values">Four XYZW components per key, or in/value/out triples of four for CUBICSPLINE.</param>
    /// <param name="interpolation">The native uniform policy.</param>
    /// <param name="segments">Optional outgoing per-interval policies of a cubic buffer.</param>
    /// <param name="token">Cancels the key traversal.</param>
    /// <returns>The number of adjacent-Float32 LINEAR spans whose keys have a negative dot product.</returns>
    /// <exception cref="ArgumentException">The value count does not match four components per key in the declared layout.</exception>
    internal static int Count(IReadOnlyList<float> times, IReadOnlyList<float> values, SceneInterpolation interpolation,
        IReadOnlyList<SceneInterpolation>? segments, CancellationToken token)
    {
        var stride = Stride(times, values, interpolation);
        var count = 0;
        for (var key = 1; key < times.Count; key++)
        {
            if ((key & 1023) == 0)
            {
                token.ThrowIfCancellationRequested();
            }

            if (Changes(times, values, interpolation, segments, key, stride))
            {
                count++;
            }
        }

        return count;
    }

    /// <summary>
    ///     Whether no Float32 native frame lies strictly between two key times, so Blender never evaluates inside the
    ///     span.
    /// </summary>
    /// <param name="start">The span's first key time in seconds.</param>
    /// <param name="stop">The span's second key time in seconds.</param>
    /// <returns>True when the next Float32 frame after the first key's frame is at or beyond the second key's frame.</returns>
    /// <remarks>
    ///     Frames are seconds times the power-of-two <see cref="BlendAnimationAdmission.FramesPerSecond" />, an exact
    ///     scaling, so this is the same test in seconds. A Loop-wrap pair from <c>SceneClockKeyList</c> is always adjacent.
    /// </remarks>
    internal static bool Adjacent(float start, float stop)
    {
        return MathF.BitIncrement(start * BlendAnimationAdmission.FramesPerSecond) >=
               stop * BlendAnimationAdmission.FramesPerSecond;
    }

    /// <summary>The importer's dot product of two stored keys: exact Float32 products summed in component order in double.</summary>
    /// <param name="values">The key-major buffer.</param>
    /// <param name="first">The offset of the first key's X component.</param>
    /// <param name="second">The offset of the second key's X component.</param>
    /// <returns>The rounded double dot product.</returns>
    internal static double Dot(IReadOnlyList<float> values, int first, int second)
    {
        var dot = 0d;
        for (var component = 0; component < 4; component++)
        {
            dot += (double)values[first + component] * values[second + component];
        }

        return dot;
    }

    /// <summary>Whether the span ending at <paramref name="key" /> is a negative-dot adjacent-Float32 LINEAR bridge.</summary>
    private static bool Changes(IReadOnlyList<float> times, IReadOnlyList<float> values,
        SceneInterpolation interpolation,
        IReadOnlyList<SceneInterpolation>? segments, int key, int stride)
    {
        var policy = segments is null ? interpolation : segments[key - 1];
        if (policy != SceneInterpolation.Linear || !Adjacent(times[key - 1], times[key]))
        {
            return false;
        }

        var offset = stride == 12 ? 4 : 0;
        return Dot(values, (key - 1) * stride + offset, key * stride + offset) < 0;
    }

    /// <summary>Returns the per-key component count after checking the buffer layout.</summary>
    private static int Stride(IReadOnlyList<float> times, IReadOnlyList<float> values, SceneInterpolation interpolation)
    {
        var stride = interpolation == SceneInterpolation.CubicSpline ? 12 : 4;
        if ((long)times.Count * stride != values.Count)
        {
            throw new ArgumentException(
                "A native quaternion channel requires four components per key in its declared layout.", nameof(values));
        }

        return stride;
    }
}
