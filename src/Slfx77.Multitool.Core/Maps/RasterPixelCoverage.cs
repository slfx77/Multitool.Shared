// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Maps;

/// <summary>Classifies source alpha for raster inspection without retaining color or approximating opacity.</summary>
public enum RasterPixelCoverage
{
    /// <summary>Alpha is zero; the source pixel contributes no coverage.</summary>
    Transparent = 0,

    /// <summary>Alpha is from one through 254; underlying pixels may remain visible.</summary>
    Translucent = 1,

    /// <summary>Alpha is 255; the source pixel fully covers underlying pixels.</summary>
    Opaque = 2
}
