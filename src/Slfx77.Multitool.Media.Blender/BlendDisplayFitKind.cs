// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Media.Blender;

/// <summary>
///     The form of a display-space blend fit: how one channel's emission E and transmission T follow from the source
///     term k0 and the destination factor k1, both evaluated on display-encoded values.
/// </summary>
/// <remarks>
///     The package writes each member as the lowercase token <c>display_blend_math.fit_terms</c> and the importer
///     read (<c>exact</c>, <c>one</c>, <c>two</c>, <c>anchored</c>).
/// </remarks>
internal enum BlendDisplayFitKind
{
    /// <summary>
    ///     <c>E = lin(clamp(k0))</c>, <c>T = k1</c>: exact where k1 is identically zero, or where k0 is identically zero
    ///     and k1 identically one.
    /// </summary>
    Exact,

    /// <summary>One node at <c>xa</c> with unit transmission: <c>T = 1</c>, <c>E = max(lin(clamp(k0 + xa)) - lin(xa), 0)</c>.</summary>
    OneNode,

    /// <summary>
    ///     Two fixed nodes <c>x1 &lt; x2</c>: <c>Y_i = lin(clamp(k0 + k1 x_i))</c>,
    ///     <c>T = clamp((Y2 - Y1) / (lin(x2) - lin(x1)), 0, tmax)</c>, <c>E = max(Y1 - T lin(x1), 0)</c>.
    /// </summary>
    TwoNode,

    /// <summary>
    ///     As <see cref="TwoNode" />, with the second node following the target's saturation point
    ///     <c>xsat = (1 - k0) / k1</c> (a safe divide, zero where k1 is zero):
    ///     <c>xs2 = max(min(x2, x1 + frac max(xsat - x1, 0)), x1 + guard)</c>.
    /// </summary>
    Anchored
}
