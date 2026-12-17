namespace Slfx77.Multitool.Core.Models;

/// <summary>Identifies a stated source coordinate-system orientation without inferring it from direction vectors.</summary>
public enum SceneHandedness
{
    /// <summary>The source orientation has not been established.</summary>
    Unknown = 0,

    /// <summary>The source uses a right-handed coordinate system.</summary>
    RightHanded = 1,

    /// <summary>The source uses a left-handed coordinate system.</summary>
    LeftHanded = 2
}
