// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Media.Blender;

/// <summary>The structural class of a declared blend state: whether a plan-time emission plus transparent graph exists.</summary>
/// <remarks>
///     An affine state's fidelity is judged in display space by <see cref="BlendDisplayApproximation" />, never by
///     same-space algebra.
/// </remarks>
internal enum BlendGraphClass
{
    /// <summary>
    ///     Every component is affine in the destination color, so the importer draws a display-space fit of
    ///     <c>E + T·Cd</c>.
    /// </summary>
    Affine,

    /// <summary>A Min or Max operation, or a destination factor reading destination color, is not affine in the destination.</summary>
    NonAffine,

    /// <summary>A factor reads destination alpha, which the graph cannot evaluate at plan time.</summary>
    DestinationAlpha
}
