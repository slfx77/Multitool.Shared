// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Media.Blender;

/// <summary>One compiled per-component term of the Blender blend graph as a polynomial in the source color.</summary>
/// <param name="Constant">The constant contribution.</param>
/// <param name="SourceColor">The coefficient of the source component.</param>
/// <param name="SourceAlpha">The coefficient of the source alpha.</param>
/// <param name="SourceColorSquared">The coefficient of the source component squared.</param>
/// <param name="SourceColorAlpha">The coefficient of the source component times the source alpha.</param>
/// <remarks>
///     For an affine blend equation the source term (E terms) and the destination factor (T terms) of every component
///     have this shape. The display-space fit (<see cref="BlendDisplayApproximation" />) evaluates them on display-encoded
///     values: <c>k0 = E(Cs, As)</c>, <c>k1 = T(Cs, As)</c>.
/// </remarks>
internal readonly record struct BlendGraphTerm(
    double Constant,
    double SourceColor,
    double SourceAlpha,
    double SourceColorSquared,
    double SourceColorAlpha)
{
    /// <summary>The term that contributes nothing.</summary>
    public static BlendGraphTerm Zero => default;

    /// <summary>Evaluates the term for one source component and the source alpha.</summary>
    /// <param name="sourceComponent">The source value of the evaluated component.</param>
    /// <param name="sourceAlpha">The source alpha; equal to the component when alpha is evaluated.</param>
    /// <returns>The unclamped term value in double precision.</returns>
    public double Evaluate(double sourceComponent, double sourceAlpha)
    {
        return Constant + SourceColor * sourceComponent + SourceAlpha * sourceAlpha +
               SourceColorSquared * sourceComponent * sourceComponent +
               SourceColorAlpha * sourceComponent * sourceAlpha;
    }

    /// <summary>The term's range over a color component: the source and the source alpha each anywhere in [0, 1].</summary>
    /// <remarks>
    ///     The term is affine in the alpha, so the alpha endpoints suffice; at each, the quadratic in the source is
    ///     checked at both ends and at its one stationary point.
    /// </remarks>
    /// <returns>The minimum and maximum over the unit square.</returns>
    public (double Minimum, double Maximum) ColorRange()
    {
        var zero = QuadraticRange(Constant, SourceColor, SourceColorSquared);
        var one = QuadraticRange(Constant + SourceAlpha, SourceColor + SourceColorAlpha, SourceColorSquared);
        return (Math.Min(zero.Minimum, one.Minimum), Math.Max(zero.Maximum, one.Maximum));
    }

    /// <summary>Checks the ends and the single stationary point of a quadratic on the unit interval.</summary>
    /// <param name="constant">The constant coefficient.</param>
    /// <param name="linear">The linear coefficient.</param>
    /// <param name="quadratic">The quadratic coefficient.</param>
    /// <returns>The minimum and maximum, including an interior extremum when present.</returns>
    private static (double Minimum, double Maximum) QuadraticRange(double constant, double linear, double quadratic)
    {
        var atOne = constant + linear + quadratic;
        var minimum = Math.Min(constant, atOne);
        var maximum = Math.Max(constant, atOne);
        if (quadratic != 0)
        {
            var stationary = -linear / (2 * quadratic);
            if (stationary is > 0 and < 1)
            {
                var value = constant + stationary * (linear + stationary * quadratic);
                minimum = Math.Min(minimum, value);
                maximum = Math.Max(maximum, value);
            }
        }

        return (minimum, maximum);
    }
}
