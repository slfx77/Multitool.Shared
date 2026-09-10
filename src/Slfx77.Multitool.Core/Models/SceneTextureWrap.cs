namespace Slfx77.Multitool.Core.Models;

/// <summary>Texture-coordinate wrapping without changing encoded pixels.</summary>
public enum SceneTextureWrap
{
    /// <summary>Repeat outside the unit interval.</summary>
    Repeat,

    /// <summary>Clamp to the outermost texels.</summary>
    ClampToEdge,

    /// <summary>Repeat with alternate mirrored tiles.</summary>
    MirroredRepeat
}
