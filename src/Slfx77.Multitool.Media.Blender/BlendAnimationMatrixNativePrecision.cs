// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>Certifies removal of matrix-clock tangent displacements erased by native Float32 ordinates.</summary>
internal static class BlendAnimationMatrixNativePrecision
{
    /// <summary>Zeroes only collapsed active cubic ordinates after charging their continuous component error.</summary>
    /// <param name="times">Validated retimed matrix seconds.</param>
    /// <param name="values">Privately owned retimed matrix buffers, never borrowed source fields.</param>
    /// <param name="interpolation">The retimed value layout and default interpolation.</param>
    /// <param name="segments">Optional outgoing policies; inactive cubic controls remain untouched.</param>
    /// <param name="precision">The fixed matrix magnitude domain and already charged source-conversion error.</param>
    /// <param name="valueError">The clock error in that same fixed domain.</param>
    /// <param name="token">Cancels both bounded passes before unpublished buffers escape.</param>
    /// <returns>The outward sum of clock error and this tangent-conversion error, excluding prior error.</returns>
    /// <remarks>
    ///     Replacing a derivative by zero changes one Bernstein control by derivative times the exact
    ///     Float32 key duration divided by three. The largest changed control bounds every component over every
    ///     complete span by the convex-hull property. This certificate excludes native time-coordinate rounding,
    ///     other native coordinate quantization, runtime evaluation and world-transform amplification. The native
    ///     validator still checks every corrected handle, including independent time-coordinate collapse.
    /// </remarks>
    /// <exception cref="NotSupportedException">The aggregate source, clock and tangent error exceeds its allowance.</exception>
    internal static double Apply(IReadOnlyList<float> times, float[] values, SceneInterpolation interpolation,
        IReadOnlyList<SceneInterpolation>? segments, SceneClockPrecision precision, double valueError,
        CancellationToken token)
    {
        return Apply(times, values, interpolation, segments, precision, valueError, token, out _);
    }

    /// <summary>Zeroes collapsed active cubic ordinates and also returns the tangent-conversion error alone.</summary>
    /// <param name="times">Validated retimed matrix seconds.</param>
    /// <param name="values">Privately owned retimed matrix buffers, never borrowed source fields.</param>
    /// <param name="interpolation">The retimed value layout and default interpolation.</param>
    /// <param name="segments">Optional outgoing policies; inactive cubic controls remain untouched.</param>
    /// <param name="precision">The fixed matrix magnitude domain and already charged source-conversion error.</param>
    /// <param name="valueError">The clock error in that same fixed domain.</param>
    /// <param name="token">Cancels both bounded passes before unpublished buffers escape.</param>
    /// <param name="nativeError">
    ///     The tangent-conversion error in the same domain, zero when no ordinate collapsed. A
    ///     caller that also carries spans admitted by a clock's time tier adds it to their value error too.
    /// </param>
    /// <param name="componentCount">Complete component width; sixteen for matrices or three for retained numeric transforms.</param>
    /// <returns>The outward sum of clock error and this tangent-conversion error, excluding prior error.</returns>
    /// <exception cref="NotSupportedException">The aggregate source, clock and tangent error exceeds its allowance.</exception>
    internal static double Apply(IReadOnlyList<float> times, float[] values, SceneInterpolation interpolation,
        IReadOnlyList<SceneInterpolation>? segments, SceneClockPrecision precision, double valueError,
        CancellationToken token, out double nativeError, int componentCount = 16)
    {
        token.ThrowIfCancellationRequested();
        if (precision.Normalized)
        {
            throw new NotSupportedException(
                "Native matrix tangent conversion requires a fixed component-error domain.");
        }

        var absoluteError = Visit(times, values, interpolation, segments, false, token, componentCount);
        nativeError = absoluteError > 0 ? Math.BitIncrement(absoluteError * precision.Factor) : 0;
        var combined = nativeError <= 0 ? valueError
            : valueError <= 0 ? nativeError
            : Math.BitIncrement(valueError + nativeError);
        if (!precision.Admits(combined))
        {
            throw new NotSupportedException(
                "Native matrix tangent conversion exceeds the aggregate source and clock component-error allowance.");
        }

        if (absoluteError > 0)
        {
            Visit(times, values, interpolation, segments, true, token, componentCount);
        }

        token.ThrowIfCancellationRequested();
        return combined;
    }

    /// <summary>Counts the maximum changed control before a separate allocation-free mutation pass.</summary>
    private static double Visit(IReadOnlyList<float> times, float[] values, SceneInterpolation interpolation,
        IReadOnlyList<SceneInterpolation>? segments, bool apply, CancellationToken token, int componentCount)
    {
        if (interpolation != SceneInterpolation.CubicSpline)
        {
            return 0;
        }

        var maximum = 0.0;
        for (var span = 0; span + 1 < times.Count; span++)
        {
            token.ThrowIfCancellationRequested();
            if (segments is not null && segments[span] != SceneInterpolation.CubicSpline)
            {
                continue;
            }

            var seconds = ((double)times[span + 1] - times[span]) / 3;
            var duration = SceneClockInterval.Exact(times[span + 1]) - SceneClockInterval.Exact(times[span]);
            var stride = componentCount * 3;
            for (var component = 0; component < componentCount; component++)
            {
                maximum = Math.Max(maximum, Control(values, span * stride + 2 * componentCount + component,
                    span * stride + componentCount + component, seconds, duration, apply));
                maximum = Math.Max(maximum, Control(values, (span + 1) * stride + component,
                    (span + 1) * stride + componentCount + component, -seconds, duration, apply));
            }
        }

        return maximum;
    }

    /// <summary>Uses the native ordinate calculation only to select a change; interval arithmetic proves its error.</summary>
    private static double Control(float[] values, int derivativeIndex, int valueIndex, double seconds,
        SceneClockInterval duration, bool apply)
    {
        var derivative = values[derivativeIndex];
        var value = values[valueIndex];
#pragma warning disable S1244 // Exact Float32 equality identifies an erased nonzero native ordinate displacement.
        if (derivative == 0 || (float)(value + derivative * seconds) != value)
        {
            return 0;
        }
#pragma warning restore S1244
        var error = (SceneClockInterval.Exact(derivative) * duration / SceneClockInterval.Exact(3)).Magnitude();
        if (apply)
        {
            values[derivativeIndex] = 0;
        }

        return error;
    }
}
