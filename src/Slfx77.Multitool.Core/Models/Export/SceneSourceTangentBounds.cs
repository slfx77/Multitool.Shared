// SPDX-License-Identifier: 0BSD

using Interval = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Certifies the value change when normalized source tangents become Float32 per-second derivatives.</summary>
/// <remarks>
///     Each segment's Bezier difference has zero endpoint controls and tangent-error controls divided by three.
///     Their convex hull bounds every component continuously. Quaternion results additionally bound normalization along
///     the line joining the original and converted raw curves. Work is O(keys times components), with constant scratch
///     storage.
/// </remarks>
public static class SceneSourceTangentBounds
{
    /// <summary>Bounds the actual derivative conversion without generating or retaining converted arrays.</summary>
    /// <param name="times">Validated finite, ordered source key times.</param>
    /// <param name="values">Original Hermite triples or TBC key values.</param>
    /// <param name="width">Complete component count.</param>
    /// <param name="interpolation">The original Hermite or TBC policy.</param>
    /// <param name="parameters">Original named TBC parameters when applicable.</param>
    /// <param name="endpoints">Explicit original TBC boundary tangents.</param>
    /// <param name="rotation">Whether normalized quaternion angular error is required.</param>
    /// <param name="componentError">The absolute component error, without output-unit scaling.</param>
    /// <param name="angularError">The normalized orientation error in degrees.</param>
    /// <param name="token">Cancels segment and component traversal.</param>
    /// <returns>False when derivative representation or quaternion conditioning cannot be certified.</returns>
    public static bool TryError(IReadOnlyList<float> times, IReadOnlyList<float> values, int width,
        SceneInterpolation interpolation, IReadOnlyList<SceneTbcParameters>? parameters,
        SceneTbcEndpointTangents? endpoints, bool rotation,
        out double componentError, out double angularError, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        componentError = 0;
        angularError = 0;
        var hermite = interpolation == SceneInterpolation.Hermite;
        for (var key = 0; key + 1 < times.Count; key++)
        {
            token.ThrowIfCancellationRequested();
            var errorSquared = Interval.Exact(0);
            var normSquared = Interval.Exact(0);
            var changed = false;
            for (var component = 0; component < width; component++)
            {
                if ((component & 255) == 0)
                {
                    token.ThrowIfCancellationRequested();
                }

                var first = (key * (hermite ? 3 : 1) + (hermite ? 1 : 0)) * width + component;
                var second = first + (hermite ? 3 : 1) * width;
                var outgoing = hermite
                    ? values[first + width]
                    : SceneTbcTangents.GetComponent(times,
                        values, width, parameters!, endpoints, key, component, token).Outgoing;
                var incoming = hermite
                    ? values[second - width]
                    : SceneTbcTangents.GetComponent(times,
                        values, width, parameters!, endpoints, key + 1, component, token).Incoming;
                var delta = Math.Max(TangentError(outgoing, times[key], times[key + 1]),
                    TangentError(incoming, times[key], times[key + 1]));
                if (!double.IsFinite(delta))
                {
                    return false;
                }

                var error = delta > 0 ? (Interval.Exact(delta) / Interval.Exact(3)).High : 0;
                componentError = Math.Max(componentError, error);
                changed |= error > 0;
                if (!rotation)
                {
                    continue;
                }

                errorSquared += Interval.Exact(error).Square();
                var start = Interval.Exact(values[first]);
                var stop = Interval.Exact(values[second]);
                var firstControl = start + Interval.Exact(outgoing) / Interval.Exact(3);
                var secondControl = stop - Interval.Exact(incoming) / Interval.Exact(3);
                var low = Math.Min(Math.Min(start.Low, firstControl.Low), Math.Min(secondControl.Low, stop.Low));
                var high = Math.Max(Math.Max(start.High, firstControl.High), Math.Max(secondControl.High, stop.High));
                var lowerMagnitude = low > 0 ? low : high < 0 ? -high : 0;
                normSquared += Interval.Exact(lowerMagnitude).Square();
            }

            if (!rotation || !changed)
            {
                continue;
            }

            var rawError = errorSquared.Sqrt().High;
            var sourceNorm = normSquared.Sqrt().Low;
            var pathNorm = Interval.Exact(sourceNorm) - Interval.Exact(rawError);
            if (!(pathNorm.Low > 0))
            {
                return false;
            }

            // Along x + s(y-x), norm >= |x|-|y-x|. Its normalized quaternion angle travels
            // at most twice |y-x| divided by this lower norm; the factor two converts to rotation angle.
            var degrees = Interval.Exact(2) * Interval.Exact(rawError) / pathNorm * Interval.Exact(180) /
                          Interval.Exact(Math.BitDecrement(Math.PI));
            angularError = Math.Max(angularError, Math.Min(180, degrees.High));
        }

        token.ThrowIfCancellationRequested();
        return true;
    }

    /// <summary>Encloses the restored normalized tangent error from the exact source converter's Float32 derivative.</summary>
    /// <param name="tangent">The original normalized-segment tangent.</param>
    /// <param name="start">The original first key.</param>
    /// <param name="stop">The original second key.</param>
    /// <returns>Zero for an exactly restored tangent, infinity for an unrepresentable derivative, or an outward error bound.</returns>
    private static double TangentError(float tangent, float start, float stop)
    {
        var duration = (double)stop - start;
        var derivative = (float)(tangent / duration);
#pragma warning disable S1244 // Exact zeros detect unchanged tangents and forbidden nonzero underflow.
        if (!float.IsFinite(derivative) || (tangent != 0 && derivative == 0))
        {
            return double.PositiveInfinity;
        }

        if (tangent == 0)
        {
            return 0;
        }

        var virtualStart = duration - stop;
        var residual = stop - (duration - virtualStart) + (-start - virtualStart);
        if (residual == 0 && Math.FusedMultiplyAdd(derivative, duration, -tangent) == 0)
        {
            return 0;
        }
#pragma warning restore S1244
        return (Interval.Exact(derivative) * (Interval.Exact(stop) - Interval.Exact(start)) -
                Interval.Exact(tangent)).Magnitude();
    }
}
