// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Media.Blender;

/// <summary>
///     A lit-route curve: the importer draws <c>E = m(As) · L</c> (the lit closure L through two Mix Shader factors,
///     <c>min(m, 1)</c> and <c>clamp(m - 1, 0, 1)</c>, so m reaches 2) plus a Transparent BSDF of <c>tau(As)</c>. Mirrors
///     <c>display_blend_math.lit_terms</c> in BMT <c>tools/scripts/gate1a/blender</c>.
/// </summary>
/// <param name="Form">The curve's form.</param>
/// <param name="P">The exponent of the power, scaled-power and linear forms.</param>
/// <param name="S">The scaled-power form's scale of <c>As^p</c>.</param>
/// <param name="Mmax">The scaled-power form's cap on m, at most 2.</param>
/// <param name="Tmax">The scaled-power form's cap on tau.</param>
/// <param name="Q">The scaled-power form's scale of <c>As^r</c> in tau.</param>
/// <param name="R">The scaled-power form's exponent in tau.</param>
/// <param name="M">The constant form's m, or the linear form's base of m at a source alpha of zero.</param>
/// <param name="Tau">The constant form's tau, or the linear form's base of tau at a source alpha of zero.</param>
/// <param name="MAlpha">The linear form's source-alpha coefficient of m's base.</param>
/// <param name="TauAlpha">The linear form's source-alpha coefficient of tau's base.</param>
/// <param name="Bound">
///     The lit display error bound per channel in normalized [0, 1] units, relative to Blender's own lit
///     color.
/// </param>
/// <param name="BoundKind">
///     Where <paramref name="Bound" /> comes from: exact by construction (replace), pinned from the
///     constants file (the tabulated curves), or grid-measured at plan time (the linear form, whose exponent the same
///     measurement chooses).
/// </param>
/// <param name="Worst">
///     Where the bound was found (the supremum for a pinned bound, the largest grid error for a grid-measured
///     one), as text for the fidelity row; null for an exact curve.
/// </param>
/// <remarks>Parameters a form does not use are null, so record equality compares exactly what the importer draws.</remarks>
internal sealed record BlendDisplayLitCurve(
    BlendDisplayLitForm Form,
    double? P,
    double? S,
    double? Mmax,
    double? Tmax,
    double? Q,
    double? R,
    double? M,
    double? Tau,
    double? MAlpha,
    double? TauAlpha,
    double Bound,
    BlendDisplayBoundKind BoundKind,
    string? Worst)
{
    /// <summary>Creates the tabulated power form.</summary>
    /// <param name="p">The exponent.</param>
    /// <param name="bound">The normalized pinned lit bound.</param>
    /// <param name="worst">Where the bound's supremum was found.</param>
    /// <returns>The curve.</returns>
    public static BlendDisplayLitCurve Power(double p, double bound, string worst)
    {
        return new BlendDisplayLitCurve(BlendDisplayLitForm.Power, p, null, null, null, null, null, null, null, null,
            null, bound,
            BlendDisplayBoundKind.Pinned, worst);
    }

    /// <summary>Creates the tabulated scaled-power form.</summary>
    /// <param name="s">The scale of <c>As^p</c>.</param>
    /// <param name="p">The exponent in m.</param>
    /// <param name="mmax">The cap on m.</param>
    /// <param name="q">The scale of <c>As^r</c> in tau.</param>
    /// <param name="r">The exponent in tau.</param>
    /// <param name="tmax">The cap on tau.</param>
    /// <param name="bound">The normalized pinned lit bound.</param>
    /// <param name="worst">Where the bound's supremum was found.</param>
    /// <returns>The curve.</returns>
    public static BlendDisplayLitCurve ScaledPower(double s, double p, double mmax, double q, double r, double tmax,
        double bound,
        string worst)
    {
        return new BlendDisplayLitCurve(BlendDisplayLitForm.ScaledPower, p, s, mmax, tmax, q, r, null, null, null, null,
            bound,
            BlendDisplayBoundKind.Pinned, worst);
    }

    /// <summary>Creates the tabulated constant form with a pinned bound.</summary>
    /// <param name="m">The Mix factor, at most 2.</param>
    /// <param name="tau">The transmission.</param>
    /// <param name="bound">The normalized pinned lit bound.</param>
    /// <param name="worst">Where the bound's supremum was found.</param>
    /// <returns>The curve.</returns>
    public static BlendDisplayLitCurve Constant(double m, double tau, double bound, string worst)
    {
        return new BlendDisplayLitCurve(BlendDisplayLitForm.Constant, null, null, null, null, null, null, m, tau, null,
            null, bound,
            BlendDisplayBoundKind.Pinned, worst);
    }

    /// <summary>Creates the constant form that reproduces the lit display color exactly (m 1, tau 0: replace).</summary>
    /// <returns>The curve, bound zero by construction.</returns>
    public static BlendDisplayLitCurve ExactReplace()
    {
        return new BlendDisplayLitCurve(BlendDisplayLitForm.Constant, null, null, null, null, null, null, 1, 0, null,
            null, 0,
            BlendDisplayBoundKind.Exact, null);
    }

    /// <summary>
    ///     Creates the generic linear form, <c>m = (m + mAlpha As)^p</c> and <c>tau = (tau + tauAlpha As)^p</c>, with
    ///     its grid-measured bound.
    /// </summary>
    /// <param name="m">The base of m at a source alpha of zero.</param>
    /// <param name="mAlpha">The source-alpha coefficient of m's base.</param>
    /// <param name="tau">The base of tau at a source alpha of zero.</param>
    /// <param name="tauAlpha">The source-alpha coefficient of tau's base.</param>
    /// <param name="p">The exponent both bases are raised to, positive.</param>
    /// <param name="bound">The normalized grid-measured lit bound.</param>
    /// <param name="worst">Where the largest grid error was found.</param>
    /// <returns>The curve.</returns>
    public static BlendDisplayLitCurve Linear(double m, double mAlpha, double tau, double tauAlpha, double p,
        double bound, string worst)
    {
        return new BlendDisplayLitCurve(BlendDisplayLitForm.Linear, p, null, null, null, null, null, m, tau, mAlpha,
            tauAlpha, bound,
            BlendDisplayBoundKind.GridMeasured,
            worst);
    }

    /// <summary>Evaluates m and tau at a source alpha, clamped to [0, 1] as the importer clamps it.</summary>
    /// <param name="alpha">The source alpha.</param>
    /// <returns>The Mix factor m and the transmission tau.</returns>
    /// <exception cref="InvalidOperationException">A parameter the form needs is missing.</exception>
    public (double M, double Tau) Terms(double alpha)
    {
        var a = Math.Clamp(alpha, 0, 1);
        return Form switch
        {
            BlendDisplayLitForm.Power => (Math.Pow(a, Require(P)), Math.Pow(1 - a, Require(P))),
            BlendDisplayLitForm.ScaledPower => (Math.Min(Require(Mmax), Require(S) * Math.Pow(a, Require(P))),
                Math.Min(Require(Tmax), 1 + Require(Q) * Math.Pow(a, Require(R)))),
            BlendDisplayLitForm.Linear => (Raise(Require(M) + Require(MAlpha) * a, Require(P)),
                Raise(Require(Tau) + Require(TauAlpha) * a, Require(P))),
            _ => (Require(M), Require(Tau))
        };
    }

    /// <summary>
    ///     A linear form's base raised to its exponent, <c>max(base, 0)^p</c>; an exponent of one is the base itself,
    ///     as the importer's <c>_pow_f</c> leaves it (the base is nonnegative over the alpha range by construction).
    /// </summary>
    /// <param name="value">The base.</param>
    /// <param name="exponent">The exponent.</param>
    /// <returns>The raised value.</returns>
    private static double Raise(double value, double exponent)
    {
        var baseValue = Math.Max(value, 0);
        return exponent == 1 ? baseValue : Math.Pow(baseValue, exponent);
    }

    /// <summary>
    ///     The lit display error of the curve at one point: Blender's Standard-view value of
    ///     <c>m(As) · lin(Ld) + tau(As) · lin(Cd)</c> against Gamebryo's <c>clamp(k0 + k1 · Cd)</c> with the lit display color
    ///     Ld as the source color (the lit route is blind to the lit color, so its bound holds for every Ld in [0, 1]).
    /// </summary>
    /// <param name="emission">The component's compiled source term, giving k0 from the lit display color.</param>
    /// <param name="transmission">The component's compiled destination factor, giving k1.</param>
    /// <param name="point">
    ///     The lit display color (in <see cref="BlendDisplayPoint.SourceColor" />), the source alpha and the
    ///     destination, all display-encoded.
    /// </param>
    /// <returns>The absolute display error in normalized [0, 1] units.</returns>
    public double Error(BlendGraphTerm emission, BlendGraphTerm transmission, BlendDisplayPoint point)
    {
        var (m, tau) = Terms(point.SourceAlpha);
        var k0 = emission.Evaluate(point.SourceColor, point.SourceAlpha);
        var k1 = transmission.Evaluate(point.SourceColor, point.SourceAlpha);
        return Math.Abs(BlendDisplaySrgb.Display(m * BlendDisplaySrgb.Decode(point.SourceColor) +
                                                 tau * BlendDisplaySrgb.Decode(point.Destination))
                        - Math.Clamp(k0 + k1 * point.Destination, 0, 1));
    }

    /// <summary>Reads a parameter the form requires.</summary>
    /// <param name="value">The optional parameter.</param>
    /// <returns>Its value.</returns>
    /// <exception cref="InvalidOperationException">The parameter is missing.</exception>
    private double Require(double? value)
    {
        return value ??
               throw new InvalidOperationException(
                   FormattableString.Invariant($"The {Form} lit curve is missing a parameter."));
    }
}
