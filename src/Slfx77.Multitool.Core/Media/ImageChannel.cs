// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Media;

/// <summary>Selects a display interpretation of unchanged straight-alpha RGBA pixels.</summary>
public enum ImageChannel
{
    /// <summary>Shows the original color and transparency.</summary>
    Rgba,

    /// <summary>Shows original color as opaque, including RGB hidden by zero alpha.</summary>
    Rgb,

    /// <summary>Shows the red component as opaque grayscale.</summary>
    Red,

    /// <summary>Shows the green component as opaque grayscale.</summary>
    Green,

    /// <summary>Shows the blue component as opaque grayscale.</summary>
    Blue,

    /// <summary>Shows alpha coverage as opaque grayscale.</summary>
    Alpha
}
