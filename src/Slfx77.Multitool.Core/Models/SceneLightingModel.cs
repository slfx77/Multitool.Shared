namespace Slfx77.Multitool.Core.Models;

/// <summary>The explicitly selected surface lighting model, independent of texture and scalar values.</summary>
public enum SceneLightingModel
{
    /// <summary>Retains the diffuse lighting behavior used by existing native scene adapters.</summary>
    Lambert = 0,

    /// <summary>Uses the glTF metallic-roughness physically based material model.</summary>
    MetallicRoughness = 1
}
