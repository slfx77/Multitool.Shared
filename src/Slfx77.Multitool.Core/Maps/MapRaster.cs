using Slfx77.Multitool.Core.Media;

namespace Slfx77.Multitool.Core.Maps;

/// <summary>A normalized image placed across a positive map rectangle.</summary>
/// <remarks>
///     Pixels remain borrowed from the image producer; the workflow retains its source lease until presentation
///     retires.
/// </remarks>
public sealed class MapRaster
{
    /// <summary>Admits bounded RGBA pixels and their map placement without copying the pixel payload.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The placement is uninitialized or image exceeds the map byte budget.</exception>
    public MapRaster(DecodedImage image, MapRectangle bounds)
    {
        ArgumentNullException.ThrowIfNull(image);
        MapValidation.Rectangle(bounds, nameof(bounds));
        if (image.Pixels.Length > MapLimits.MaximumRasterBytes) throw new ArgumentOutOfRangeException(nameof(image));
        Image = image;
        Bounds = bounds;
    }

    /// <summary>Gets the borrowed normalized image; no implicit resampling is performed.</summary>
    public DecodedImage Image { get; }

    /// <summary>Gets the image's axis-aligned placement in map units.</summary>
    public MapRectangle Bounds { get; }
}
