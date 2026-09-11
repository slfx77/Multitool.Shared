namespace Slfx77.Multitool.Core.Inspection;

/// <summary>States what geometry or fallback produced a hit, without claiming exact pixel visibility.</summary>
public enum InspectionHitKind
{
    /// <summary>Authored collision geometry or a provider's explicitly qualified collision soup.</summary>
    CollisionGeometry,
    /// <summary>A triangle from a complete posed scene, subject to the provider's visibility policy.</summary>
    PosedTriangle,
    /// <summary>A conservative or screen-padded bounds fallback.</summary>
    Bounds,
    /// <summary>A map marker tested under the provider's marker policy.</summary>
    MapMarker
}
