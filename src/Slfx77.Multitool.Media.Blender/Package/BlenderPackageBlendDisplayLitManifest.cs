// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Media.Blender.Package;

/// <summary>
///     The lit-route curve a lit surface draws, member for member what <c>display_blend_math.lit_terms</c> reads:
///     <c>E = m(As) · L</c> (L the lit closure) plus a Transparent BSDF of <c>tau(As)</c>.
/// </summary>
/// <param name="Form">The form: <c>power</c>, <c>scaled-power</c>, <c>constant</c> or <c>linear</c>.</param>
/// <param name="P">The exponent (<c>power</c>, <c>scaled-power</c>, <c>linear</c>).</param>
/// <param name="S">The scale of <c>As^p</c> in m (<c>scaled-power</c>).</param>
/// <param name="Mmax">The cap on m, at most 2 (<c>scaled-power</c>).</param>
/// <param name="Tmax">The cap on tau (<c>scaled-power</c>).</param>
/// <param name="Q">The scale of <c>As^r</c> in tau (<c>scaled-power</c>).</param>
/// <param name="R">The exponent in tau (<c>scaled-power</c>).</param>
/// <param name="M">
///     The constant m, at most 2 (<c>constant</c>), or the base of m at a source alpha of zero (<c>linear</c>
///     ).
/// </param>
/// <param name="Tau">The constant tau (<c>constant</c>), or the base of tau at a source alpha of zero (<c>linear</c>).</param>
/// <param name="MAlpha">
///     The source-alpha coefficient of m's base, <c>m(As) = (m + mAlpha As)^p</c> within [0, 2] (
///     <c>linear</c>).
/// </param>
/// <param name="TauAlpha">
///     The source-alpha coefficient of tau's base, <c>tau(As) = (tau + tauAlpha As)^p</c> within [0, 1]
///     (<c>linear</c>).
/// </param>
/// <param name="Bound">
///     The lit display error bound per channel in normalized [0, 1] units, relative to Blender's own lit
///     color.
/// </param>
/// <remarks>Members a form does not use are null and omitted.</remarks>
public sealed record BlenderPackageBlendDisplayLitManifest(
    string Form,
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
    double Bound);
