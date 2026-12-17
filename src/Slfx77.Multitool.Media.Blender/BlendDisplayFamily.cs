// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Media.Blender;

/// <summary>
///     The display-blend family of an affine color equation, read from its compiled RGB terms (display-blend design
///     4.2).
/// </summary>
/// <remarks>
///     The package writes each member in lowercase (<c>exact</c>, <c>additive</c>, <c>multiplicative</c>,
///     <c>over</c>, <c>other</c>), the family names of <c>display_blend_constants.json</c>.
/// </remarks>
internal enum BlendDisplayFamily
{
    /// <summary>
    ///     Gamebryo's display result is affine in the linear destination: T identically 0, or E identically 0 and T
    ///     identically 1, on every RGB component.
    /// </summary>
    Exact,

    /// <summary>T identically 1 and E nonnegative over the source domain (SRC_ALPHA/ONE, ONE/ONE, SRC_COLOR/ONE).</summary>
    Additive,

    /// <summary>E identically 0 and T within [0, 1] over the source domain (ZERO/SRC_COLOR, ZERO/INV_SRC_ALPHA).</summary>
    Multiplicative,

    /// <summary>E = S·Sa and T = 1 - Sa (SRC_ALPHA/INV_SRC_ALPHA).</summary>
    Over,

    /// <summary>
    ///     Any other affine equation: the two tabulated FNV pairs (SRC_COLOR/SRC_COLOR, SRC_ALPHA/SRC_COLOR), or an
    ///     untabulated equation drawn by the candidate fit with the smallest plan-time grid-measured bound.
    /// </summary>
    Other
}
