using System.Numerics;
using System.Text.Json.Serialization;

namespace Slfx77.Multitool.Core.Models;

/// <summary>A surface retaining portable factors and optional exact source render state.</summary>
/// <remarks>
///     Texture bindings and factors retain the adapter's interpretation without synthesizing maps or
///     inferring a lighting model from factor values. Unlit presentation takes precedence over
///     <see cref="LightingModel" />. Emissive texture RGB uses sRGB encoding; its factor is linear.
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

    /// <summary>RGBA factor applied to vertex and texture color; legacy consumers require linear unit-range values.</summary>
    public Vector4 BaseColor { get; }

    /// <summary>The exact image and sampler binding, if any.</summary>
    public SceneTextureBinding? Texture { get; }

    /// <summary>The already prepared portable alpha behavior.</summary>
    public SceneAlphaMode AlphaMode { get; }

    /// <summary>The alpha-test threshold used by mask surfaces.</summary>
    public float AlphaCutoff { get; }

    /// <summary>
    ///     The alpha test of a Blend, Additive or Subtractive surface: a fragment whose effective alpha is below it is
    ///     discarded before blending, and a fragment at it blends. Null tests nothing, as before.
    /// </summary>
    /// <remarks>
    ///     Effective alpha is material times vertex times filtered base-texture alpha, the product a mask compares. It
    ///     applies to the drawn color and to inspection alike. Must be null for Opaque and Mask, finite and within [0,1].
    ///     Omitted from model dumps when null, so documents without it dump as before.
    /// </remarks>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public float? BlendAlphaCutoff { get; init; }

    /// <summary>How a Mask surface's cutoff resolves at multisampled color targets; Smoothed is today's picture.</summary>
    /// <remarks>
    ///     Declared by the adapter for a source whose hardware alpha test keeps every covered sample at and above the
    ///     cutoff; <see cref="SceneMaterialSummary.Derive" /> never sets it. Exact is valid only for Mask. Omitted from
    ///     model dumps when Smoothed, so documents without it dump as before.
    /// </remarks>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public SceneMaskEdge MaskEdge { get; init; } = SceneMaskEdge.Smoothed;

    /// <summary>Whether both triangle faces are visible.</summary>
    public bool DoubleSided { get; }

    /// <summary>Whether lighting has already been baked into the surface.</summary>
    public bool Unlit { get; }

    /// <summary>The explicit lighting model, defaulting to existing Lambert behavior; ignored when unlit.</summary>
    public SceneLightingModel LightingModel { get; init; } = SceneLightingModel.Lambert;

    /// <summary>Scoped source metadata as immutable JSON.</summary>
    public string? ExtrasJson { get; }

    /// <summary>Optional exact source scalar values and ordered layers from which Shared derives portable fields.</summary>
    /// <remarks>
    ///     Legacy adapters may supply both forms; structural validation checks their agreement.
    ///     Current renderers and exporters reject source materials until explicit writer lowering.
    /// </remarks>
    public SceneMaterialSource? Source { get; init; }

    /// <summary>The source layer sequence, or no layers for an existing portable material.</summary>
    public IReadOnlyList<SceneTextureLayer> Layers => Source?.Layers ?? Array.Empty<SceneTextureLayer>();

    /// <summary>Original glossiness, independent of the derived portable roughness factor.</summary>
    public float? Glossiness => Source?.Glossiness;

    /// <summary>Original linear specular color, independent of its portable factor.</summary>
    public Vector3? SpecularColor => Source?.SpecularColor;

    /// <summary>The source normal-map green convention and supporting evidence, without changing pixels.</summary>
    public SceneNormalGreenConvention? NormalGreen => Source?.NormalGreen;

    /// <summary>Optional exact source render state, independent of the existing portable material fields.</summary>
    /// <remarks>
    ///     Structural validation retains this state; legacy validation rejects it until an explicit
    ///     material-summary/lowering step establishes consumer support. No native property kind is interpreted here.
    /// </remarks>
    public SceneRenderState? RenderState { get; init; }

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

    /// <summary>
    ///     The dielectric index of refraction: finite values at least one, or zero for the glTF effective-infinity
    ///     convention.
    /// </summary>
    /// <remarks>
    ///     The default 1.5 preserves ordinary glTF dielectric response. Zero does not describe a vacuum or remove
    ///     reflection.
    /// </remarks>
    public float IndexOfRefraction { get; init; } = 1.5f;

    /// <summary>The fraction of light transmitted through the surface, in [0,1]; zero disables this contribution.</summary>
    /// <remarks>This is surface transmission, independent of alpha coverage and without an implied volume or thickness.</remarks>
    public float TransmissionFactor { get; init; }

    /// <summary>
    ///     The linear transmission multiplier read from the red channel; other channels are ignored and an absent map
    ///     supplies one.
    /// </summary>
    public SceneTextureBinding? TransmissionTexture { get; init; }

    /// <summary>The intensity of the independent clearcoat layer, in [0,1]; zero disables its contribution.</summary>
    public float ClearcoatFactor { get; init; }

    /// <summary>The clearcoat roughness multiplier, in [0,1], independent of the base material's roughness.</summary>
    public float ClearcoatRoughnessFactor { get; init; }

    /// <summary>The linear clearcoat intensity multiplier in the red channel; an absent texture supplies one.</summary>
    public SceneTextureBinding? ClearcoatTexture { get; init; }

    /// <summary>The linear clearcoat roughness multiplier in the green channel; an absent texture supplies one.</summary>
    public SceneTextureBinding? ClearcoatRoughnessTexture { get; init; }

    /// <summary>The clearcoat's independent linear tangent-space normal map, if any.</summary>
    /// <remarks>An absent map uses the surface normal without inheriting the base material's normal texture.</remarks>
    public SceneTextureBinding? ClearcoatNormalTexture { get; init; }

    /// <summary>The finite multiplier applied to the clearcoat normal map's tangent-plane components.</summary>
    public float ClearcoatNormalScale { get; init; } = 1f;

    /// <summary>Whether any portable clearcoat value differs from an absent layer's defaults.</summary>
    /// <remarks>Map declarations remain present even when their factor is zero; source extension presence is separate.</remarks>
#pragma warning disable S1244 // Authored defaults are exact sentinels; a tolerance would erase a declared material value.
    public bool HasClearcoat => ClearcoatFactor != 0f || ClearcoatRoughnessFactor != 0f ||
                                !ClearcoatNormalScale.Equals(1f) || ClearcoatTexture is not null ||
                                ClearcoatRoughnessTexture is not null || ClearcoatNormalTexture is not null;
#pragma warning restore S1244

    /// <summary>The specular strength binding, if any, read from the alpha channel as `KHR_materials_specular` defines.</summary>
    public SceneTextureBinding? SpecularTexture { get; init; }

    /// <summary>Specular strength multiplier.</summary>
    public float SpecularFactor { get; init; } = 1f;

    /// <summary>
    ///     The dielectric specular color's sRGB RGB texture; alpha is ignored and its image, sampler and UV domain are
    ///     independent of strength.
    /// </summary>
    public SceneTextureBinding? SpecularColorTexture { get; init; }

    /// <summary>
    ///     Finite nonnegative linear RGB multipliers for dielectric specular color; values above one are retained without
    ///     clamping.
    /// </summary>
    public Vector3 SpecularColorFactor { get; init; } = Vector3.One;

    /// <summary>The ambient-occlusion binding, if any, read from the red channel.</summary>
    public SceneTextureBinding? OcclusionTexture { get; init; }

    /// <summary>How strongly occlusion is applied.</summary>
    public float OcclusionStrength { get; init; } = 1f;

    /// <summary>The emissive sRGB texture binding, if any; alpha is ignored and a missing texture supplies white RGB.</summary>
    public SceneTextureBinding? EmissiveTexture { get; init; }

    /// <summary>
    ///     Finite source RGB emission multipliers, defaulting to no emitted light; legacy consumers require linear values
    ///     in [0,1].
    /// </summary>
    public Vector3 EmissiveFactor { get; init; } = Vector3.Zero;

    /// <summary>
    ///     Finite nonnegative multiplier applied to linear emission after its RGB factor and texture; values above one
    ///     retain HDR emission.
    /// </summary>
    public float EmissiveStrength { get; init; } = 1f;

    /// <summary>Whether this surface carries any map that only a lit shading model can consume.</summary>
    /// <remarks>
    ///     An unlit surface has no lighting channels in the supported export path.
    ///     <see cref="SceneValidation.Validate" /> rejects these maps, active specular color, emission, nondefault emission
    ///     strength, nonzero transmission, clearcoat and nondefault index of refraction on an unlit material to prevent
    ///     silently
    ///     discarding them.
    /// </remarks>
    public bool HasLightingMaps => NormalTexture is not null || MetallicRoughnessTexture is not null
                                                             || TransmissionTexture is not null
                                                             || ClearcoatTexture is not null
                                                             || ClearcoatRoughnessTexture is not null
                                                             || ClearcoatNormalTexture is not null
                                                             || SpecularTexture is not null
                                                             || SpecularColorTexture is not null
                                                             || OcclusionTexture is not null
                                                             || EmissiveTexture is not null;

    /// <summary>Creates one material through Shared's deterministic source-to-summary implementation.</summary>
    /// <param name="name">The source label, independent of material identity.</param>
    /// <param name="source">Owned exact scalar values and layer programs; never modified.</param>
    /// <param name="renderState">Optional exact blend, test and raster state.</param>
    /// <param name="extrasJson">Optional object-shaped source metadata.</param>
    /// <returns>
    ///     A material retaining the source and derived fields; derivation issues are available through
    ///     <see cref="SceneMaterialSummary.Derive" />.
    /// </returns>
    /// <exception cref="ArgumentNullException">The label or source is null.</exception>
    /// <exception cref="ArgumentException">Metadata is not an object.</exception>
    /// <exception cref="System.Text.Json.JsonException">Metadata is malformed JSON.</exception>
    public static SceneMaterial FromSource(string name, SceneMaterialSource source,
        SceneRenderState? renderState = null, string? extrasJson = null)
    {
        return SceneMaterialSummary.Derive(name, source, renderState, extrasJson).Material;
    }
}
