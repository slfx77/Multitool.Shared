// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Models;

/// <summary>Declares how a masked surface's cutoff resolves where the color target has several samples per pixel.</summary>
/// <remarks>
///     Declared per material by the adapter (<see cref="SceneMaterial.MaskEdge" />), never inferred from a source alpha
///     test. One-sample targets and inspection compare alpha with the cutoff exactly under either value.
/// </remarks>
public enum SceneMaskEdge
{
    /// <summary>
    ///     The renderer's display edge: partial sample coverage across one alpha-derivative width above the cutoff, with
    ///     no coverage at the cutoff itself where alpha varies. The default and today's picture.
    /// </summary>
    Smoothed = 0,

    /// <summary>
    ///     The source's alpha test: a fragment whose effective alpha (material times vertex times filtered base texture)
    ///     is at or above <see cref="SceneMaterial.AlphaCutoff" /> keeps every raster-covered sample, and a fragment below
    ///     it is discarded. Depth testing and writing are unchanged.
    /// </summary>
    Exact = 1
}
