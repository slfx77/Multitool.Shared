// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Models;

/// <summary>How generated per-vertex texture coordinates are interpolated across a triangle.</summary>
public enum SceneTextureCoordinateInterpolation
{
    /// <summary>Linear in screen space, without perspective correction (HLSL noperspective; the PS2 GS with FST set).</summary>
    ScreenLinear = 0,

    /// <summary>Perspective-correct interpolation, the ordinary rasterizer default.</summary>
    PerspectiveCorrect = 1
}
