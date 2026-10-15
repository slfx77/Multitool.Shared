// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Maps;

/// <summary>What the RGBA bytes of a placed raster or a tile mean for alpha.</summary>
/// <remarks>
///     <see cref="Straight" /> is the statement <see cref="Media.DecodedImage" /> makes and the default. The other two
///     values declare the producer's bytes and override that statement for the raster that carries them: views upload
///     them as they are, while a straight raster is premultiplied first. Its code depends on no other type, so portable
///     test projects can link this file on its own.
/// </remarks>
public enum MapRasterAlpha
{
    /// <summary>Straight (unassociated) alpha, as <see cref="Media.DecodedImage" /> states; the default.</summary>
    Straight,

    /// <summary>Premultiplied (associated) alpha: each color byte is already scaled by its pixel's alpha.</summary>
    Premultiplied,

    /// <summary>Every alpha byte is 255, so the straight and premultiplied forms of each pixel are the same bytes.</summary>
    Opaque
}
