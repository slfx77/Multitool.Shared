// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Models;

/// <summary>
///     How one texel of a PlayStation texture draws, carried in the decoded image's alpha: the zero CLUT key is not
///     drawn, an ordinary entry draws solid and an entry whose STP bit is set takes the surface's blend.
/// </summary>
/// <remarks>The values are the alpha codes; <see cref="ScenePs1GpuProgram.ClassifyTexel" /> reads them per surface.</remarks>
public enum ScenePs1GpuTexelClass
{
    /// <summary>The zero CLUT key (alpha 0): not drawn.</summary>
    Transparent = 0,

    /// <summary>
    ///     An ordinary entry (alpha 253; on a surface without a blend rate a portable image's opaque 255 reads the
    ///     same): drawn solid, also on a semi-transparent surface.
    /// </summary>
    Solid = 253,

    /// <summary>An entry whose STP bit is set (alpha 254): blended by the surface's rate, solid on an opaque surface.</summary>
    SemiTransparent = 254
}
