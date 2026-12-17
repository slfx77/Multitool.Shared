// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Media.Images;

/// <summary>Header metadata for the first image, independent of pixel decoding and material opacity.</summary>
/// <param name="Format">Content-identified ordinary raster format.</param>
/// <param name="Width">Positive declared first-image width.</param>
/// <param name="Height">Positive declared first-image height.</param>
/// <param name="BitsPerPixel">
///     The source format's identification bit depth, or zero when unspecified; not the RGBA working
///     representation.
/// </param>
/// <param name="Transparency">A header declaration where available; no pixel-usage conclusion is implied.</param>
public sealed record ImageHeaderInfo(
    string Format,
    int Width,
    int Height,
    int BitsPerPixel,
    ImageHeaderTransparency Transparency);

/// <summary>Transparency declarations available from image identification without decoding samples.</summary>
public enum ImageHeaderTransparency
{
    /// <summary>The identification metadata does not establish an alpha mechanism.</summary>
    Unspecified,

    /// <summary>The inspected metadata declares no transparency mechanism.</summary>
    None,

    /// <summary>A color key or fully transparent palette entry is declared.</summary>
    ColorKey,

    /// <summary>An alpha channel or intermediate palette opacity is declared.</summary>
    AlphaChannel
}
