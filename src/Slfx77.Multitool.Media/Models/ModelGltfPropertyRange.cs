// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;
using Interval = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Certifies emitted property domains over complete polynomial spans rather than a finite time grid.</summary>
internal static class ModelGltfPropertyRange
{
    /// <summary>Uses endpoint values and cubic Bezier control hulls to prove the target's component bounds.</summary>
    /// <param name="curve">The complete projected and packed output curve.</param>
    /// <param name="minimum">Inclusive lower target bound, possibly negative infinity.</param>
    /// <param name="maximum">Inclusive upper target bound, possibly positive infinity.</param>
    /// <param name="token">Cancels per-key certification.</param>
    /// <exception cref="NotSupportedException">A value or polynomial control lies outside the proven domain.</exception>
    /// <remarks>An inconclusive hull is refused even if a more expensive extremum calculation could prove the curve.</remarks>
    internal static void Require(ModelGltfNumericCurve curve, double minimum, double maximum, CancellationToken token)
    {
        var cubic = curve.Interpolation == SceneInterpolation.CubicSpline;
        var stride = cubic ? 3 : 1;
        for (var key = 0; key < curve.Times.Count; key++)
        {
            token.ThrowIfCancellationRequested();
            for (var component = 0; component < curve.Width; component++)
            {
                var offset = (key * stride + (cubic ? 1 : 0)) * curve.Width + component;
                var value = curve.Values[offset];
                Check(Interval.Exact(value), minimum, maximum);
                if (!cubic || key + 1 == curve.Times.Count)
                {
                    continue;
                }

                var next = offset + 3 * curve.Width;
                var duration = (Interval.Exact(curve.Times[key + 1]) - Interval.Exact(curve.Times[key])) /
                               Interval.Exact(3);
                var outgoing = curve.Values[offset + curve.Width];
                var incoming = curve.Values[next - curve.Width];
                if (outgoing != 0)
                {
                    Check(Interval.Exact(value) + duration * Interval.Exact(outgoing), minimum, maximum);
                }

                if (incoming != 0)
                {
                    Check(Interval.Exact(curve.Values[next]) - duration * Interval.Exact(incoming), minimum, maximum);
                }
            }
        }
    }

    /// <summary>Refuses unproved bounds instead of depending on renderer clamping or numeric overflow.</summary>
    private static void Check(Interval value, double minimum, double maximum)
    {
        if (value.Low < minimum || value.High > maximum || !double.IsFinite(value.Low) ||
            !double.IsFinite(value.High) ||
            value.Low < -float.MaxValue || value.High > float.MaxValue)
        {
            throw new NotSupportedException(
                "The complete animated property cannot be certified within its finite target domain.");
        }
    }
}
