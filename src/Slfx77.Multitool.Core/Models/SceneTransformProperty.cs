namespace Slfx77.Multitool.Core.Models;

/// <summary>The exact local transform component targeted by an animation channel.</summary>
public enum SceneTransformProperty
{
    /// <summary>Three-component local translation.</summary>
    Translation,

    /// <summary>Four-component XYZW unit quaternion rotation.</summary>
    Rotation,

    /// <summary>Three-component local scale, including zero and negative values.</summary>
    Scale
}
