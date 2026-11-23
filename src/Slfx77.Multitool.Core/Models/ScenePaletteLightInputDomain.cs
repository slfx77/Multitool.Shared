// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Models;

/// <summary>Where a palette light input's values come from.</summary>
public enum ScenePaletteLightInputDomain
{
    /// <summary>
    ///     A Vertex-domain attribute stream of the primitive, read per vertex (or interpolated for Float32 in Pixel
    ///     evaluation).
    /// </summary>
    Vertex,

    /// <summary>A Face-domain attribute stream of the primitive whose face list is its triangle list: one tuple per triangle.</summary>
    Face,

    /// <summary>A per-triangle stream of the drawn instance's placement record in the environment.</summary>
    PlacementFace
}
