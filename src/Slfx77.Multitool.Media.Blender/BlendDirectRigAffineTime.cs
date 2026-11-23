// SPDX-License-Identifier: 0BSD

using I = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;
using A = Slfx77.Multitool.Media.Blender.BlendDirectRigRuntimeArithmetic;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>Certifies the restricted native linear-root branch of a stored Bezier time polynomial.</summary>
/// <remarks>This is an exact coefficient certificate, not a cubic solver or a near-affine heuristic.
/// Controls must be the retained post-update frames. Every coefficient intermediate must be exactly
/// representable as normal binary32 or zero, so removing stores through contraction cannot change
/// the native branch. Other curves keep the general accepted-root enclosure.</remarks>
internal static class BlendDirectRigAffineTime
{
    /// <summary>Bounds the stored native root on a closed frame window when its entire linear branch is proved.</summary>
    internal static bool TryEnclose(float a, float b, float c, float d, float start, float stop, out I parameter)
    {
        parameter = default;
        if (!(0 <= a && a < b && b < c && c < d && float.IsFinite(d) &&
            a <= start && start <= stop && stop <= d))
        {
            return false;
        }
        var smallest = a > 0 ? a : b;
        if (smallest < A.MinimumNormal || Math.ILogB(d) - Math.ILogB(smallest) > 20)
        {
            return false;
        }

        // A common binary lattice with at most 44 significant places represents all inputs.
        // The coefficient expressions below combine at most twelve such units in magnitude;
        // fewer than 49 places therefore suffice for every intermediate. Binary64 evaluates
        // them exactly, making the subsequent binary32 round-trip checks exact proofs.
        var twiceB = 2d * b;
        var middleDifference = a - twiceB;
        var middleSum = middleDifference + c;
        var quadratic = 3d * middleSum;
        var firstDifference = (double)b - a;
        var linear = 3d * firstDifference;
        var width = (double)d - a;
        var handleDifference = (double)b - c;
        var tripleDifference = 3d * handleDifference;
        var cubic = width + tripleDifference;
        if (!Stored(twiceB) || !Stored(middleDifference) || !Stored(middleSum) || !Stored(quadratic) ||
            !Stored(firstDifference) || !Stored(linear) || !Stored(width) || !Stored(handleDifference) ||
            !Stored(tripleDifference) || !Stored(cubic) || !quadratic.Equals(0d) || !cubic.Equals(0d) || !(linear > 0))
        {
            return false;
        }

        // The ordered internal handles cannot trigger native tangent shortening. Subtraction
        // of an in-span frame is exact in binary64 (or simply negation when a is zero).
        // Monotone nearest-even endpoint stores enclose the native c0 without introducing
        // a fictitious negative root at the exact first key. Input also permits FTZ/DAZ.
        var constant = A.Input(I.FromBounds((float)((double)a - stop), (float)((double)a - start)));
        var quotient = I.FromBounds(-constant.High, -constant.Low) / I.Exact(linear);
        var stored = A.Input(I.FromBounds((float)quotient.Low, (float)quotient.High));
        if (stored.Low < -1e-10f || stored.High > 1.000001f)
        {
            return false;
        }
        parameter = stored;
        return true;
    }

    /// <summary>Rejects rounding, overflow and subnormal intermediates before assigning exact native branch ownership.</summary>
    private static bool Stored(double value) => float.IsFinite((float)value) && value.Equals((double)(float)value) &&
        (value.Equals(0d) || Math.Abs(value) >= A.MinimumNormal);
}
