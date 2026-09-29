// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Models;

/// <summary>Records the reader-declared source palette encoding without executing its expansion rule.</summary>
public enum ScenePaletteEncoding
{
    /// <summary>The original entry encoding has not been established.</summary>
    Unknown,

    /// <summary>Source RGB components use the six-bit VGA palette range.</summary>
    Vga6,

    /// <summary>Source entries store eight-bit red, green and blue components.</summary>
    Rgb8,

    /// <summary>Source entries declare packed five-bit RGB channels with one additional bit.</summary>
    X555,

    /// <summary>Source entries store eight-bit red, green, blue and alpha components.</summary>
    Rgba8
}
