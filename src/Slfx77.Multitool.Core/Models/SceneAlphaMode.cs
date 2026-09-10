namespace Slfx77.Multitool.Core.Models;

/// <summary>Portable alpha behavior already selected by the adapter.</summary>
public enum SceneAlphaMode
{
    /// <summary>Alpha does not affect visibility.</summary>
    Opaque,

    /// <summary>Alpha is tested against the material cutoff.</summary>
    Mask,

    /// <summary>Standard source-alpha blending.</summary>
    Blend
}
