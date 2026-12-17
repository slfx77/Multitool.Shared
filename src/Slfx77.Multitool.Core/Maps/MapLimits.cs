namespace Slfx77.Multitool.Core.Maps;

/// <summary>Admission limits for one portable map document and its copied presentation metadata.</summary>
public static class MapLimits
{
    /// <summary>Maximum ordered layers in one document.</summary>
    public const int MaximumLayers = 128;

    /// <summary>Maximum raster placements in one document.</summary>
    public const int MaximumRasters = 65_536;

    /// <summary>Maximum vector shapes in one document.</summary>
    public const int MaximumShapes = 100_000;

    /// <summary>Maximum copied vector points in one document or shape.</summary>
    public const int MaximumPoints = 1_000_000;

    /// <summary>Maximum aggregate RGBA raster bytes, conservatively charging each placement.</summary>
    public const long MaximumRasterBytes = 256L * 1024 * 1024;

    /// <summary>Maximum properties retained for one inspection result.</summary>
    public const int MaximumProperties = 4096;

    /// <summary>Maximum categories in one legend.</summary>
    public const int MaximumCategories = 4096;

    /// <summary>Maximum materialized markers in one document, across all of its layers.</summary>
    /// <remarks>
    ///     Larger point sets, such as every placed reference of a worldspace, stay in the adapter and are queried by
    ///     viewport through <see cref="IMapMarkerSource" /> instead of being copied here.
    /// </remarks>
    public const int MaximumMarkers = 262_144;

    /// <summary>Maximum UTF-16 characters in one marker, legend or world identifier, content key or label.</summary>
    /// <remarks>Applies to the marker, legend and world contracts only; existing layer identifiers are unchanged.</remarks>
    public const int MaximumTextLength = 4096;
}
