// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Models;

/// <summary>
///     Shares original Granny 2 noncycling time admission and inclusive knot ownership across numeric and quaternion
///     curves.
/// </summary>
internal static class SceneGranny2CurveWindow
{
    /// <summary>
    ///     Validates the explicit sampling domain and selects the original upper control without synthesizing terminal
    ///     knots.
    /// </summary>
    /// <param name="curve">An already owned, nonempty finite source curve.</param>
    /// <param name="seconds">Finite source time; a singleton accepts any finite value.</param>
    /// <param name="precision">The explicitly supported operation precision.</param>
    /// <returns>Zero for a singleton, otherwise the first equal-or-later knot among indices one through the last.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Time or precision is outside the qualified source domain.</exception>
    /// <remarks>Lookup costs O(log(control count)) time and O(1) auxiliary space.</remarks>
    internal static int Select(SceneGrannyCurve curve, float seconds, SceneGranny2Precision precision)
    {
        if (!float.IsFinite(seconds))
        {
            throw new ArgumentOutOfRangeException(nameof(seconds));
        }

        if (!Enum.IsDefined(precision))
        {
            throw new ArgumentOutOfRangeException(nameof(precision));
        }

        if (curve.ControlPointCount == 1)
        {
            return 0;
        }

        var times = curve.Times;
        if (seconds < times[0] || seconds > times[^1])
        {
            throw new ArgumentOutOfRangeException(nameof(seconds),
                "Noncycling Granny 2 time must remain within the original knots.");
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

        return lower;
    }
}
