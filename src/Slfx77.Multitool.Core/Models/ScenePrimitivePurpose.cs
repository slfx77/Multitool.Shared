namespace Slfx77.Multitool.Core.Models;

/// <summary>The reader-declared purpose of geometry, independent of its visibility or material.</summary>
public enum ScenePrimitivePurpose
{
    /// <summary>Ordinary displayed surface geometry.</summary>
    Render = 0,

    /// <summary>Geometry used for collision.</summary>
    Collision,

    /// <summary>Geometry used to cast or receive a specialized shadow.</summary>
    Shadow,

    /// <summary>Geometry used to determine occlusion.</summary>
    Occluder,

    /// <summary>Authoring or runtime helper geometry.</summary>
    Helper,

    /// <summary>Geometry explicitly excluded from ordinary drawing.</summary>
    NoDraw
}
