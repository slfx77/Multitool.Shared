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
}
