namespace Slfx77.Multitool.Media.Images;

/// <summary>Selects an explicit S3TC block layout and its color or alpha interpretation.</summary>
public enum S3tcFormat
{
    /// <summary>Eight-byte BC1 blocks always use four opaque colors, regardless of endpoint ordering.</summary>
    Bc1FourColor,

    /// <summary>
    ///     Eight-byte BC1 blocks use a transparent fourth entry when the first RGB565 endpoint is not greater than the
    ///     second.
    /// </summary>
    Bc1PunchThroughAlpha,

    /// <summary>Sixteen-byte BC2 blocks combine four opaque palette colors with explicit four-bit alpha values.</summary>
    Bc2,

    /// <summary>Sixteen-byte BC3 blocks combine four opaque palette colors with an interpolated eight-entry alpha palette.</summary>
    Bc3
}
