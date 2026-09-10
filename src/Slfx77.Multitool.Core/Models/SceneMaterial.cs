using System.Numerics;

namespace Slfx77.Multitool.Core.Models;

/// <summary>A normalized portable base-color surface after the app has applied its rendering policy.</summary>
public sealed class SceneMaterial
{
    /// <summary>Retains explicit surface values and snapshots scoped metadata.</summary>
    public SceneMaterial(string name, Vector4 baseColor, SceneTextureBinding? texture = null,
        SceneAlphaMode alphaMode = SceneAlphaMode.Opaque, float alphaCutoff = 0.5f,
        bool doubleSided = false, bool unlit = true, string? extrasJson = null)
    {
        ArgumentNullException.ThrowIfNull(name);
        Name = name;
        BaseColor = baseColor;
        Texture = texture;
        AlphaMode = alphaMode;
        AlphaCutoff = alphaCutoff;
        DoubleSided = doubleSided;
        Unlit = unlit;
        ExtrasJson = SceneCollections.Extras(extrasJson);
    }

    /// <summary>The material label.</summary>
    public string Name { get; }
    /// <summary>Linear RGBA factor applied to vertex and texture color.</summary>
    public Vector4 BaseColor { get; }
    /// <summary>The exact image and sampler binding, if any.</summary>
    public SceneTextureBinding? Texture { get; }
    /// <summary>The already prepared portable alpha behavior.</summary>
    public SceneAlphaMode AlphaMode { get; }
    /// <summary>The alpha-test threshold used by mask surfaces.</summary>
    public float AlphaCutoff { get; }
    /// <summary>Whether both triangle faces are visible.</summary>
    public bool DoubleSided { get; }
    /// <summary>Whether lighting has already been baked into the surface.</summary>
    public bool Unlit { get; }
    /// <summary>Scoped source metadata as immutable JSON.</summary>
    public string? ExtrasJson { get; }
}
