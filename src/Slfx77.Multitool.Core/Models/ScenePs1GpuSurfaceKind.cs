// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Models;

/// <summary>Which arithmetic a PS1 GPU program draws its surface with; one document holds one kind.</summary>
/// <remarks>
///     Both kinds draw through the PS1 GPU route with the same root signature, pipeline state, draw steps and corner
///     streams; they differ in the vertex inputs and the shader arithmetic. Ported from owned NeversoftMultitool code
///     (PsxV3StaticShader for packets, PsxV6StaticShader for display surfaces); see ScenePs1Gpu.NOTICE.md.
/// </remarks>
public enum ScenePs1GpuSurfaceKind
{
    /// <summary>
    ///     The PlayStation's packet arithmetic: the packet colour and primitive flag streams, 128-neutral modulation of
    ///     5-bit texels, the texel classes, the blend rates, the dither and the ordering table.
    /// </summary>
    Packet = 0,

    /// <summary>
    ///     A revision-6 (PC and Dreamcast) surface: the portable linear COLOR_0 (or a corner source's colour) converted to
    ///     display values per corner and interpolated perspective-correct, multiplied by the texel in display values and
    ///     stored through the sRGB target; Opaque or Mask coverage by the material's cutoff, no quantizing, no dither, no
    ///     blend rate and no ordering.
    /// </summary>
    Display = 1
}
