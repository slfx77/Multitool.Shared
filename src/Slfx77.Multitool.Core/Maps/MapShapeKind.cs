namespace Slfx77.Multitool.Core.Maps;

/// <summary>Portable vector primitives drawn in map coordinates.</summary>
public enum MapShapeKind
{
    /// <summary>An open sequence of at least two points.</summary>
    Polyline,

    /// <summary>A closed sequence of at least three points.</summary>
    Polygon,

    /// <summary>An axis-aligned rectangle defined by two opposite corners.</summary>
    Rectangle,

    /// <summary>An axis-aligned ellipse bounded by two opposite corners.</summary>
    Ellipse
}
