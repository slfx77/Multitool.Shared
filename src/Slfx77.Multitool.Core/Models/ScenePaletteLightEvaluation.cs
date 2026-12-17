// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Models;

/// <summary>Where a palette light program evaluates its light value and row.</summary>
public enum ScenePaletteLightEvaluation
{
    /// <summary>Once per triangle, from literals, environment scalars and per-triangle inputs; no term is admitted.</summary>
    Constant,

    /// <summary>
    ///     Once per drawn instance on the CPU at its node origin plus the row's local offset, with the uncorrected
    ///     camera.
    /// </summary>
    Instance,

    /// <summary>At each vertex from per-vertex inputs, clamped there and interpolated to the pixel, then floored.</summary>
    Vertex,

    /// <summary>At every pixel from the interpolated, perspective-correct engine-frame position and per-triangle inputs.</summary>
    Pixel
}
