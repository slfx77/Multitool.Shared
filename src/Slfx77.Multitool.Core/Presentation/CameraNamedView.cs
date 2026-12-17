namespace Slfx77.Multitool.Core.Presentation;

/// <summary>Camera orientations relative to explicit document up and front references.</summary>
public enum CameraNamedView
{
    /// <summary>Looks inward from the document's front.</summary>
    Front,

    /// <summary>Looks inward from the document's back.</summary>
    Back,

    /// <summary>Looks inward from the document's left.</summary>
    Left,

    /// <summary>Looks inward from the document's right.</summary>
    Right,

    /// <summary>Looks exactly opposite document up.</summary>
    Top,

    /// <summary>Looks exactly along document up.</summary>
    Bottom,

    /// <summary>Orthographic equal-axis foreshortening from front, right and above.</summary>
    Isometric,

    /// <summary>Orthographic 30-degree azimuth and elevation, following Bethesda's trimetric preset.</summary>
    Trimetric
}
