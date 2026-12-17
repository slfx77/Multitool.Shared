// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Media.Blender;

/// <summary>
///     The form of a lit-route curve: the Mix factor <c>m(As)</c> scaling the lit closure and the transmission
///     <c>tau(As)</c>, both blind to the lit color.
/// </summary>
/// <remarks>
///     The package writes each member as the token <c>display_blend_math.lit_terms</c> and the importer read
///     (<c>power</c>, <c>scaled-power</c>, <c>constant</c>, <c>linear</c>).
/// </remarks>
internal enum BlendDisplayLitForm
{
    /// <summary><c>m = As^p</c>, <c>tau = (1 - As)^p</c> (source-alpha over).</summary>
    Power,

    /// <summary><c>m = min(mmax, s As^p)</c>, <c>tau = min(tmax, 1 + q As^r)</c> (source-alpha additive).</summary>
    ScaledPower,

    /// <summary>Constant <c>m</c> and <c>tau</c> (additive with a unit source factor, or replace).</summary>
    Constant,

    /// <summary>
    ///     <c>m = (m + mAlpha As)^p</c>, <c>tau = (tau + tauAlpha As)^p</c>: the generic lit route (display-blend design
    ///     3.5, <c>m = s(As)^p</c>, <c>tau = t(As)^p</c>), whose bases are the equation's own uniform source scale and
    ///     source-alpha transmission (linear in the source alpha, hence the token) and whose exponent is chosen per equation
    ///     by
    ///     its grid-measured lit bound, for every lit-scaled equation outside the tabulated curves.
    /// </summary>
    Linear
}
