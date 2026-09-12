using System.Numerics;

namespace Slfx77.Multitool.Core.Models;

/// <summary>A normalized portable surface after the app has applied its rendering policy.</summary>
/// <remarks>
///     Base color is the only map a surface must have. The normal, metallic-roughness, specular and
///     occlusion bindings are optional and exist because real material sets carry them: a census of ten
///     retail SpeedTree materials declined every one on "maps beyond diffuse" while this model could
///     express only a base color. Each binding maps one-to-one onto a glTF channel the native writers
///     already emit, so carrying them here is transport, not interpretation - no map is synthesized,
///     converted between lighting models, or packed by this type.
/// </remarks>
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

    /// <summary>The tangent-space normal map binding, if any.</summary>
    public SceneTextureBinding? NormalTexture { get; init; }
    /// <summary>How strongly the normal map perturbs the interpolated normal.</summary>
    public float NormalScale { get; init; } = 1f;

    /// <summary>The packed metallic-roughness binding, if any; roughness in G and metalness in B.</summary>
    public SceneTextureBinding? MetallicRoughnessTexture { get; init; }
    /// <summary>Metalness multiplier, defaulting to the fully dielectric value this model has always emitted.</summary>
    public float MetallicFactor { get; init; }
    /// <summary>Roughness multiplier, defaulting to the fully rough value this model has always emitted.</summary>
    public float RoughnessFactor { get; init; } = 1f;

    /// <summary>The specular strength binding, if any, read from the alpha channel as `KHR_materials_specular` defines.</summary>
    public SceneTextureBinding? SpecularTexture { get; init; }
    /// <summary>Specular strength multiplier.</summary>
    public float SpecularFactor { get; init; } = 1f;

    /// <summary>The ambient-occlusion binding, if any, read from the red channel.</summary>
    public SceneTextureBinding? OcclusionTexture { get; init; }
    /// <summary>How strongly occlusion is applied.</summary>
    public float OcclusionStrength { get; init; } = 1f;

    /// <summary>Whether this surface carries any map that only a lit shading model can consume.</summary>
    /// <remarks>
    ///     An unlit surface has no lighting channels at all, so a normal, metallic-roughness, specular or
    ///     occlusion map on one is not merely redundant — it would be dropped in export without a word.
    ///     <see cref="SceneValidation" /> rejects that combination rather than letting it pass silently.
    /// </remarks>
    public bool HasLightingMaps => NormalTexture is not null || MetallicRoughnessTexture is not null
                                                             || SpecularTexture is not null
                                                             || OcclusionTexture is not null;
}
