namespace Slfx77.Multitool.Core.Models;

/// <summary>Identifies a declared texture layer's purpose without inferring its equations or channels.</summary>
/// <remarks>A role is source interpretation, not a promise that any particular renderer or writer supports it.</remarks>
public enum SceneTextureLayerRole
{
    /// <summary>A base surface color layer.</summary>
    BaseColor,

    /// <summary>A normal-vector layer whose channel interpretation is supplied separately.</summary>
    Normal,

    /// <summary>A scalar specular response layer.</summary>
    Specular,

    /// <summary>A specular response color layer.</summary>
    SpecularColor,

    /// <summary>An emissive or glow contribution.</summary>
    Glow,

    /// <summary>A depth or displacement input for parallax presentation.</summary>
    Parallax,

    /// <summary>An environment reflection input.</summary>
    Environment,

    /// <summary>A mask controlling an environment contribution.</summary>
    EnvironmentMask,

    /// <summary>A fine surface-detail contribution.</summary>
    Detail,

    /// <summary>A darkening contribution.</summary>
    Dark,

    /// <summary>A decal contribution.</summary>
    Decal,

    /// <summary>Authored lighting stored in a texture.</summary>
    LightMap,

    /// <summary>A surface occlusion contribution.</summary>
    Occlusion,

    /// <summary>A packed metallic and roughness input with explicitly declared channels.</summary>
    MetallicRoughness,

    /// <summary>A surface transmission input, projected through its red channel when the declared equation permits modulation.</summary>
    Transmission,

    /// <summary>A clearcoat intensity input, projected through its linear red channel when its equation permits modulation.</summary>
    Clearcoat,

    /// <summary>A clearcoat roughness input, projected through its linear green channel when its equation permits modulation.</summary>
    ClearcoatRoughness,

    /// <summary>An independent clearcoat normal-vector input; the base-material normal is not substituted.</summary>
    ClearcoatNormal
}
