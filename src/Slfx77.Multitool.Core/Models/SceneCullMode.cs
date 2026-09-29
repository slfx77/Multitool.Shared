namespace Slfx77.Multitool.Core.Models;

/// <summary>The source faces excluded from rasterization, relative to explicit front-face winding.</summary>
public enum SceneCullMode
{
    /// <summary>Keep both face orientations.</summary>
    None,

    /// <summary>Discard front-facing polygons.</summary>
    Front,

    /// <summary>Discard back-facing polygons.</summary>
    Back,

    /// <summary>Discard both face orientations.</summary>
    FrontAndBack
}
