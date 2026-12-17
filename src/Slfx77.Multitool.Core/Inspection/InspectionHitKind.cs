namespace Slfx77.Multitool.Core.Inspection;

/// <summary>States whether geometry, raster coverage or a qualified fallback produced a hit.</summary>
public enum InspectionHitKind
{
    /// <summary>Authored collision geometry or a provider's explicitly qualified collision soup.</summary>
    CollisionGeometry,

    /// <summary>A triangle from a complete posed scene, subject to the provider's visibility policy.</summary>
    PosedTriangle,

    /// <summary>A conservative or screen-padded bounds fallback.</summary>
    Bounds,

    /// <summary>A map marker tested under the provider's marker policy.</summary>
    MapMarker,

    /// <summary>
    ///     A provider's rasterized triangle covered the sampled pixel; wireframe coverage may lie outside its continuous
    ///     geometric edge.
    /// </summary>
    RasterizedTriangle,

    /// <summary>A source image pixel with nonzero alpha under an explicitly declared raster placement and occlusion policy.</summary>
    RasterPixel,

    /// <summary>The map grid cell under the point, chosen by a map provider when no marker or object is hit.</summary>
    MapCell
}
