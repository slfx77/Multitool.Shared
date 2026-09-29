namespace Slfx77.Multitool.Core.Models;

/// <summary>Identifies which material terms receive source vertex RGB.</summary>
public enum SceneVertexColorSource
{
    /// <summary>Vertex RGB does not modulate a material term; alpha interpretation is independent.</summary>
    Ignore,

    /// <summary>Vertex RGB supplies the emissive term.</summary>
    Emissive,

    /// <summary>Vertex RGB supplies the ambient and diffuse terms.</summary>
    AmbientDiffuse
}
