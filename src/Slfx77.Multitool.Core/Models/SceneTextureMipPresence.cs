namespace Slfx77.Multitool.Core.Models;

/// <summary>Describes the reader's aggregate knowledge of a declared texture mip level.</summary>
/// <remarks>This does not describe every cube face or array slice; those source details remain in native state.</remarks>
public enum SceneTextureMipPresence
{
    /// <summary>The source declaration has not been classified as present or missing.</summary>
    Unknown = 0,

    /// <summary>The reader identified authored data for the declared level.</summary>
    Authored = 1,

    /// <summary>The source declares the level, but its expected data is missing.</summary>
    Missing = 2
}
