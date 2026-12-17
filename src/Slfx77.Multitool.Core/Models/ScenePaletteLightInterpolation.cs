// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Models;

/// <summary>How a Vertex-evaluated light value reaches the pixel.</summary>
public enum ScenePaletteLightInterpolation
{
    /// <summary>Linear in screen space (noperspective centroid), as a software span walker interpolates.</summary>
    ScreenLinear,

    /// <summary>Perspective-correct (centroid), linear over the triangle in object space.</summary>
    Perspective
}
