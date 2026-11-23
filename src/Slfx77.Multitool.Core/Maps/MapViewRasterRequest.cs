// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Maps;

/// <summary>Asks a view-dependent raster source to render one map area at one size with the view's current filters.</summary>
public sealed class MapViewRasterRequest
{
    /// <summary>Copies the request so later edits to the caller's sets cannot change it.</summary>
    /// <param name="area">The map area to render, usually the viewport plus a margin.</param>
    /// <param name="pixelWidth">Positive output width in pixels.</param>
    /// <param name="pixelHeight">Positive output height in pixels.</param>
    /// <param name="visibleLayers">The visible layer identities, so the source can omit hidden content such as water.</param>
    /// <param name="visibleCategories">The visible category identities, or null when categories are not filtered.</param>
    /// <param name="includeDisabled">Whether disabled objects are shown.</param>
    /// <exception cref="ArgumentNullException">The layer set is null.</exception>
    /// <exception cref="ArgumentException">A set holds a blank identity.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The area is uninitialized, the size is invalid or a set is too large.</exception>
    public MapViewRasterRequest(MapRectangle area, int pixelWidth, int pixelHeight, IReadOnlySet<string> visibleLayers,
        IReadOnlySet<string>? visibleCategories = null, bool includeDisabled = false)
    {
        MapValidation.Rectangle(area, nameof(area));
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(pixelWidth);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(pixelHeight);
        if ((long)pixelWidth * pixelHeight > MapLimits.MaximumRasterBytes / 4)
        {
            throw new ArgumentOutOfRangeException(nameof(pixelHeight), "The view raster exceeds the map byte limit.");
        }

        Area = area;
        PixelWidth = pixelWidth;
        PixelHeight = pixelHeight;
        VisibleLayers = MapValidation.IdentitySet(visibleLayers, MapLimits.MaximumLayers, nameof(visibleLayers));
        VisibleCategories = visibleCategories is null
            ? null
            : MapValidation.IdentitySet(visibleCategories, MapLimits.MaximumCategories, nameof(visibleCategories));
        IncludeDisabled = includeDisabled;
    }

    /// <summary>Gets the map area to render.</summary>
    public MapRectangle Area { get; }

    /// <summary>Gets the output width in pixels.</summary>
    public int PixelWidth { get; }

    /// <summary>Gets the output height in pixels.</summary>
    public int PixelHeight { get; }

    /// <summary>Gets the copied visible layer identities.</summary>
    public IReadOnlySet<string> VisibleLayers { get; }

    /// <summary>Gets the copied visible category identities, or null when categories are not filtered.</summary>
    public IReadOnlySet<string>? VisibleCategories { get; }

    /// <summary>Gets whether disabled objects are shown.</summary>
    public bool IncludeDisabled { get; }
}
