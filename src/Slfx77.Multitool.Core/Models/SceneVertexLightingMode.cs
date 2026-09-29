namespace Slfx77.Multitool.Core.Models;

/// <summary>Declares which vertex-color lighting terms are active, independently of the color source.</summary>
public enum SceneVertexLightingMode
{
    /// <summary>Only the emissive contribution is active.</summary>
    Emissive,

    /// <summary>Emissive, ambient and diffuse contributions are active.</summary>
    EmissiveAmbientDiffuse
}
