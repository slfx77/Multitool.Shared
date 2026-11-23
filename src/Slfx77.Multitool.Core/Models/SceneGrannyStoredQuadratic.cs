// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Models;

/// <summary>Computes the observed Granny quadratic weights with explicit dt, u and mix memory stores.</summary>
internal static class SceneGrannyStoredQuadratic
{
    /// <summary>Evaluates the common coefficient sequence after the caller resolves its revision-specific knot window.</summary>
    /// <param name="time">Stored Float32 evaluation time.</param>
    /// <param name="earlier">Knot preceding the previous knot.</param>
    /// <param name="previous">The previous knot.</param>
    /// <param name="current">The selected knot.</param>
    /// <param name="next">The following knot, including explicit boundary padding.</param>
    /// <param name="arithmetic">The source operation precision.</param>
    /// <returns>Ordered weights for the earlier, previous and current controls.</returns>
    /// <exception cref="ArithmeticException">A required divisor is zero or an intermediate is nonfinite.</exception>
    internal static (double Earlier, double Previous, double Current) Calculate(float time,
        double earlier, double previous, double current, double next, SceneGrannyCurveArithmetic arithmetic)
    {
        double delta = SceneGrannyCurveArithmetic.Store(arithmetic.Subtract(time, previous));
        double u = SceneGrannyCurveArithmetic.Store(arithmetic.Divide(delta, arithmetic.Subtract(current, previous)));
        var v = arithmetic.Divide(arithmetic.Subtract(time, earlier), arithmetic.Subtract(current, earlier));
        double mix =
            SceneGrannyCurveArithmetic.Store(arithmetic.Subtract(arithmetic.Add(u, v), arithmetic.Multiply(v, u)));
        var final = arithmetic.Multiply(arithmetic.Divide(delta, arithmetic.Subtract(next, previous)), u);
        return (arithmetic.Subtract(1, mix), arithmetic.Subtract(mix, final), final);
    }
}
