using Slfx77.Multitool.Core.Media;

namespace Slfx77.Multitool.Core.Maps;

/// <summary>A normalized image placed across a positive map rectangle.</summary>
/// <remarks>
///     Pixels remain borrowed from the image producer; the workflow retains its source lease until presentation
///     retires. <see cref="Alpha" /> says what the pixel bytes mean; it defaults to the straight alpha
///     <see cref="DecodedImage" /> states.
/// </remarks>
public sealed class MapRaster
{
    private readonly MapRasterAlpha _alpha;

    /// <summary>Admits bounded RGBA pixels and their map placement without copying the pixel payload.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The placement is uninitialized or image exceeds the map byte budget.</exception>
    public MapRaster(DecodedImage image, MapRectangle bounds)
    {
        ArgumentNullException.ThrowIfNull(image);
        MapValidation.Rectangle(bounds, nameof(bounds));
        if (image.Pixels.Length > MapLimits.MaximumRasterBytes)
        {
            throw new ArgumentOutOfRangeException(nameof(image));
        }

        Image = image;
        Bounds = bounds;
    }

    /// <summary>Gets the borrowed normalized image; no implicit resampling is performed.</summary>
    public DecodedImage Image { get; }

    /// <summary>Gets the image's axis-aligned placement in map units.</summary>
    public MapRectangle Bounds { get; }

    /// <summary>Gets what the image's bytes mean for alpha; default <see cref="MapRasterAlpha.Straight" />.</summary>
    /// <remarks>
    ///     The declaration overrides <see cref="DecodedImage" />'s straight-alpha statement for this raster.
    ///     <see cref="MapRasterAlpha.Premultiplied" /> and <see cref="MapRasterAlpha.Opaque" /> rasters are uploaded with
    ///     their bytes as they are, as premultiplied R8G8B8A8 straight from the producer's array, so a producer that
    ///     already holds such pixels spares the view a conversion on its UI thread; a straight raster is premultiplied
    ///     and swizzled first, as before this declaration existed. Admission and its byte budget do not depend on it.
    /// </remarks>
    /// <exception cref="ArgumentOutOfRangeException">The value is not a defined mode.</exception>
    public MapRasterAlpha Alpha
    {
        get => _alpha;
        init => _alpha = Enum.IsDefined(value) ? value : throw new ArgumentOutOfRangeException(nameof(Alpha));
    }
}
