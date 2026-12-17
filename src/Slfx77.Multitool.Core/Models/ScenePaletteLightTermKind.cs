// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Models;

/// <summary>Names the arithmetic of one light term; Shared names none of the games whose rules it expresses.</summary>
public enum ScenePaletteLightTermKind
{
    /// <summary>
    ///     A row from the octagonal distance to each light, stepped by the light's half radius over 13, with an
    ///     inner-side penalty; the minimum over lights.
    /// </summary>
    OctagonalStepRow,

    /// <summary>
    ///     A row ramping from the half radius to the radius of each light by octagonal distance; the minimum over lights,
    ///     capped.
    /// </summary>
    OctagonalRampRow,

    /// <summary>
    ///     Intensity less slope times squared distance in float32 for each light within range, summed then truncated or
    ///     truncated per light.
    /// </summary>
    QuadraticFalloff,

    /// <summary>Minus the floored view depth times a numerator, floor-divided by a denominator.</summary>
    ViewDepthLinear,

    /// <summary>A bonus by the Chebyshev distance in grid cells between the camera's cell and a per-triangle cell.</summary>
    ChebyshevGridBonus
}
