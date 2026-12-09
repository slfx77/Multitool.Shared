using System.Collections.ObjectModel;
using System.Numerics;
using System.Text.Json.Serialization;

namespace Slfx77.Multitool.Core.Models;

/// <summary>Retains exact reader-declared material factors and ordered texture layers before portable lowering.</summary>
/// <remarks>
///     Absent optional values stay undeclared. Finite signed, HDR, and out-of-range factors remain
///     unchanged; this storage contract does not normalize colors, derive roughness, multiply emission,
///     infer a lighting model, or establish renderer support. Render state is retained separately by SceneMaterial.
///     An optional layer stack replaces the texture program with complete surfaces mixed by masked blends; an optional
///     palette light program declares how a classic software renderer lit and decoded the base texture's indices
///     (drawn only by a palette light route). Copies made through <see cref="WithLayers" /> and
///     <see cref="MapBindings" /> keep every member, init-only ones included.
/// </remarks>
public sealed class SceneMaterialSource
{
    /// <summary>The maximum number of source layer occurrences retained by one material.</summary>
    public const int MaximumLayers = 256;

    /// <summary>Snapshots a bounded ordered layer sequence and retains exact finite source factors.</summary>
    /// <param name="baseColor">The source RGBA factor, without clamping or color-space conversion.</param>
    /// <param name="unlit">The explicit source unlit declaration, independent of retained lighting inputs.</param>
    /// <param name="lightingModel">The reader-declared lighting model, retained even when unlit.</param>
    /// <param name="layers">Optional ordered layer occurrences; null supplies an empty layer list.</param>
    /// <param name="ambientColor">Optional exact ambient RGB factor.</param>
    /// <param name="specularColor">Optional exact specular RGB factor.</param>
    /// <param name="glossiness">Optional source glossiness, without conversion to roughness.</param>
    /// <param name="emissiveColor">Optional exact emission RGB factor, separate from its multiplier.</param>
    /// <param name="emissiveMultiplier">Optional exact emission multiplier, not applied to the RGB factor.</param>
    /// <param name="indexOfRefraction">Optional exact source index of refraction, without portable-domain restrictions.</param>
    /// <param name="metallicFactor">Optional exact metalness factor.</param>
    /// <param name="roughnessFactor">Optional exact roughness factor, independent of glossiness.</param>
    /// <param name="specularFactor">Optional exact scalar specular factor, separate from its RGB factor.</param>
    /// <param name="normalScale">Optional exact normal perturbation scale.</param>
    /// <param name="occlusionStrength">Optional exact occlusion strength.</param>
    /// <param name="normalGreen">Optional declared normal-channel convention and supporting evidence.</param>
    /// <param name="requiredPreparation">
    ///     Unresolved reader interpretation retained for inspection; writers must reject it
    ///     until source preparation resolves the requirement.
    /// </param>
    /// <param name="transmissionFactor">
    ///     Optional exact surface transmission factor, independent of base-color alpha and
    ///     refraction.
    /// </param>
    /// <param name="clearcoatFactor">Optional exact clearcoat intensity, independent of the base material.</param>
    /// <param name="clearcoatRoughnessFactor">Optional exact clearcoat roughness, independent of base roughness.</param>
    /// <param name="clearcoatNormalScale">Optional exact clearcoat normal perturbation scale.</param>
    /// <exception cref="ArgumentOutOfRangeException">
    ///     A numeric component is nonfinite, the lighting model
    ///     is undefined, or the layer count exceeds MaximumLayers.
    /// </exception>
    /// <exception cref="ArgumentException">The layer sequence contains a null occurrence.</exception>
    public SceneMaterialSource(Vector4 baseColor, bool unlit, SceneLightingModel lightingModel,
        IEnumerable<SceneTextureLayer>? layers = null, Vector3? ambientColor = null,
        Vector3? specularColor = null, float? glossiness = null, Vector3? emissiveColor = null,
        float? emissiveMultiplier = null, float? indexOfRefraction = null, float? metallicFactor = null,
        float? roughnessFactor = null, float? specularFactor = null, float? normalScale = null,
        float? occlusionStrength = null, SceneNormalGreenConvention? normalGreen = null,
        SceneMaterialPreparationRequirement? requiredPreparation = null, float? transmissionFactor = null,
        float? clearcoatFactor = null, float? clearcoatRoughnessFactor = null, float? clearcoatNormalScale = null)
    {
        SceneBlendTerm.ValidateColor(baseColor, nameof(baseColor));
        if (!Enum.IsDefined(lightingModel))
        {
            throw new ArgumentOutOfRangeException(nameof(lightingModel));
        }

        ValidateColor(ambientColor, nameof(ambientColor));
        ValidateColor(specularColor, nameof(specularColor));
        ValidateColor(emissiveColor, nameof(emissiveColor));
        ValidateScalar(glossiness, nameof(glossiness));
        ValidateScalar(emissiveMultiplier, nameof(emissiveMultiplier));
        ValidateScalar(indexOfRefraction, nameof(indexOfRefraction));
        ValidateScalar(metallicFactor, nameof(metallicFactor));
        ValidateScalar(roughnessFactor, nameof(roughnessFactor));
        ValidateScalar(specularFactor, nameof(specularFactor));
        ValidateScalar(normalScale, nameof(normalScale));
        ValidateScalar(occlusionStrength, nameof(occlusionStrength));
        ValidateScalar(transmissionFactor, nameof(transmissionFactor));
        ValidateScalar(clearcoatFactor, nameof(clearcoatFactor));
        ValidateScalar(clearcoatRoughnessFactor, nameof(clearcoatRoughnessFactor));
        ValidateScalar(clearcoatNormalScale, nameof(clearcoatNormalScale));
        BaseColor = baseColor;
        Unlit = unlit;
        LightingModel = lightingModel;
        Layers = CopyLayers(layers);
        AmbientColor = ambientColor;
        SpecularColor = specularColor;
        Glossiness = glossiness;
        EmissiveColor = emissiveColor;
        EmissiveMultiplier = emissiveMultiplier;
        IndexOfRefraction = indexOfRefraction;
        MetallicFactor = metallicFactor;
        RoughnessFactor = roughnessFactor;
        SpecularFactor = specularFactor;
        NormalScale = normalScale;
        OcclusionStrength = occlusionStrength;
        NormalGreen = normalGreen;
        RequiredPreparation = requiredPreparation;
        TransmissionFactor = transmissionFactor;
        ClearcoatFactor = clearcoatFactor;
        ClearcoatRoughnessFactor = clearcoatRoughnessFactor;
        ClearcoatNormalScale = clearcoatNormalScale;
    }

    /// <summary>Copies every member of an existing source, init-only ones included, with another texture program.</summary>
    /// <param name="source">The source whose other members are kept.</param>
    /// <param name="layers">The already owned and bounded replacement texture program.</param>
    private SceneMaterialSource(SceneMaterialSource source, ReadOnlyCollection<SceneTextureLayer> layers)
    {
        BaseColor = source.BaseColor;
        Unlit = source.Unlit;
        LightingModel = source.LightingModel;
        Layers = layers;
        AmbientColor = source.AmbientColor;
        SpecularColor = source.SpecularColor;
        Glossiness = source.Glossiness;
        EmissiveColor = source.EmissiveColor;
        EmissiveMultiplier = source.EmissiveMultiplier;
        IndexOfRefraction = source.IndexOfRefraction;
        MetallicFactor = source.MetallicFactor;
        RoughnessFactor = source.RoughnessFactor;
        SpecularFactor = source.SpecularFactor;
        NormalScale = source.NormalScale;
        OcclusionStrength = source.OcclusionStrength;
        NormalGreen = source.NormalGreen;
        RequiredPreparation = source.RequiredPreparation;
        TransmissionFactor = source.TransmissionFactor;
        ClearcoatFactor = source.ClearcoatFactor;
        ClearcoatRoughnessFactor = source.ClearcoatRoughnessFactor;
        ClearcoatNormalScale = source.ClearcoatNormalScale;
        LayerStack = source.LayerStack;
        PaletteLight = source.PaletteLight;
        Ps1Gpu = source.Ps1Gpu;
    }

    /// <summary>The exact source RGBA factor.</summary>
    public Vector4 BaseColor { get; }

    /// <summary>The explicit unlit declaration, which does not remove retained lighting inputs.</summary>
    public bool Unlit { get; }

    /// <summary>The explicit source lighting model, retained independently of scalar values.</summary>
    public SceneLightingModel LightingModel { get; }

    /// <summary>The owned ordered layer occurrences, including repeated roles and bindings.</summary>
    public IReadOnlyList<SceneTextureLayer> Layers { get; }

    /// <summary>The exact ambient RGB factor, or null when undeclared.</summary>
    public Vector3? AmbientColor { get; }

    /// <summary>The exact specular RGB factor, or null when undeclared.</summary>
    public Vector3? SpecularColor { get; }

    /// <summary>The exact source glossiness, independent of roughness, or null when undeclared.</summary>
    public float? Glossiness { get; }

    /// <summary>The exact emission RGB factor, without multiplication, or null when undeclared.</summary>
    public Vector3? EmissiveColor { get; }

    /// <summary>The exact separate emission multiplier, or null when undeclared.</summary>
    public float? EmissiveMultiplier { get; }

    /// <summary>The exact source index of refraction, or null when undeclared.</summary>
    public float? IndexOfRefraction { get; }

    /// <summary>The exact source metalness factor, or null when undeclared.</summary>
    public float? MetallicFactor { get; }

    /// <summary>The exact source roughness factor, or null when undeclared.</summary>
    public float? RoughnessFactor { get; }

    /// <summary>The exact scalar specular factor, or null when undeclared.</summary>
    public float? SpecularFactor { get; }

    /// <summary>The exact source normal perturbation scale, or null when undeclared.</summary>
    public float? NormalScale { get; }

    /// <summary>The exact source occlusion strength, or null when undeclared.</summary>
    public float? OcclusionStrength { get; }

    /// <summary>The declared normal green-channel interpretation, or null when undeclared.</summary>
    public SceneNormalGreenConvention? NormalGreen { get; }

    /// <summary>
    ///     Reader work still needed to establish texture choice or material behavior, or null for a completed
    ///     interpretation.
    /// </summary>
    /// <remarks>
    ///     The ordinary summary remains inspection data while this requirement is present. Resolve it through
    ///     actual reader preparation; deleting the marker is not material preparation. Source ownership is never retained
    ///     here.
    /// </remarks>
    public SceneMaterialPreparationRequirement? RequiredPreparation { get; }

    /// <summary>
    ///     The exact surface transmission factor, or null when undeclared; independent of base-color alpha and
    ///     refraction.
    /// </summary>
    public float? TransmissionFactor { get; }

    /// <summary>The exact clearcoat intensity, or null when undeclared; independent of base-material factors.</summary>
    public float? ClearcoatFactor { get; }

    /// <summary>The exact clearcoat roughness, or null when undeclared; independent of base roughness.</summary>
    public float? ClearcoatRoughnessFactor { get; }

    /// <summary>The exact clearcoat normal perturbation scale, or null when undeclared.</summary>
    public float? ClearcoatNormalScale { get; }

    /// <summary>
    ///     An optional stack of complete surfaces mixed by masked blends, replacing the texture program; null for an
    ///     ordinary source.
    /// </summary>
    /// <remarks>
    ///     Scene validation rejects a source declaring both a texture program and a stack. The summary derives the
    ///     portable fields from layer 0 and reports every feature of the stack they cannot express under keys that start
    ///     with "layer-stack/". Omitted from model dumps when null, so documents without stacks dump as before.
    /// </remarks>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public SceneMaterialLayerStack? LayerStack { get; init; }

    /// <summary>
    ///     An optional palette light program: the light, table and decode stages a classic software renderer applied to
    ///     the base texture's palette indices; null for an ordinary source.
    /// </summary>
    /// <remarks>
    ///     The portable fields are unchanged by it: the base texture stays the palettized PNG at its default palette,
    ///     which the stock path and every writer draw. Only a palette light draw route evaluates the program. It holds no
    ///     binding, so <see cref="MapBindings" /> copies it unchanged. Omitted from model dumps when null, so documents
    ///     without programs dump as before.
    /// </remarks>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public ScenePaletteLightProgram? PaletteLight { get; init; }

    /// <summary>
    ///     An optional PlayStation GPU program: how the console's rasterizer drew the surface's packets; null for an
    ///     ordinary source.
    /// </summary>
    /// <remarks>
    ///     The portable fields are unchanged by it, so the stock path and every writer draw their fallback. Only a PS1
    ///     GPU route evaluates it (<see cref="ScenePs1GpuValidation" />). It holds no binding, so
    ///     <see cref="MapBindings" /> copies it unchanged. Omitted from model dumps when null.
    /// </remarks>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public ScenePs1GpuProgram? Ps1Gpu { get; init; }

    /// <summary>Copies every member, init-only ones included, replacing only the texture program.</summary>
    /// <param name="layers">The replacement ordered layer occurrences; null supplies an empty program.</param>
    /// <returns>The copy.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The layer count exceeds MaximumLayers.</exception>
    /// <exception cref="ArgumentException">The layer sequence contains a null occurrence.</exception>
    public SceneMaterialSource WithLayers(IEnumerable<SceneTextureLayer>? layers)
    {
        return new SceneMaterialSource(this, CopyLayers(layers));
    }

    /// <summary>Copies every member, remapping every binding in the texture program and the layer stack.</summary>
    /// <param name="map">Maps one present binding; constants and absent bindings are never passed.</param>
    /// <param name="cancellationToken">Cancels between layers.</param>
    /// <returns>The copy, with every factor, declaration, generator, vertex factor, sample clamp and program kept.</returns>
    /// <exception cref="ArgumentNullException">The map is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">A mapped binding is intrinsically invalid.</exception>
    /// <exception cref="ArgumentException">A mapped binding does not suit a generated layer.</exception>
    /// <exception cref="OperationCanceledException">The copy is canceled.</exception>
    /// <remarks>Any exception the map throws propagates unchanged.</remarks>
    public SceneMaterialSource MapBindings(Func<SceneTextureBinding, SceneTextureBinding> map,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(map);
        var layers = new List<SceneTextureLayer>(Layers.Count);
        for (var index = 0; index < Layers.Count; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var layer = Layers[index];
            layers.Add(layer.WithBinding(map(layer.Binding)));
        }

        cancellationToken.ThrowIfCancellationRequested();
        return new SceneMaterialSource(this, layers.AsReadOnly())
        {
            LayerStack = LayerStack?.MapBindings(map, cancellationToken)
        };
    }

    /// <summary>Rejects nonfinite declared RGB components without changing their magnitude or sign.</summary>
    /// <param name="value">The optional source RGB factor.</param>
    /// <param name="parameterName">The constructor parameter identified by a failure.</param>
    /// <exception cref="ArgumentOutOfRangeException">A declared component is nonfinite.</exception>
    private static void ValidateColor(Vector3? value, string parameterName)
    {
        if (value is { } color &&
            (!float.IsFinite(color.X) || !float.IsFinite(color.Y) || !float.IsFinite(color.Z)))
        {
            throw new ArgumentOutOfRangeException(parameterName, "Source color components must be finite.");
        }
    }

    /// <summary>Rejects a nonfinite declared scalar without imposing a portable material range.</summary>
    /// <param name="value">The optional source scalar.</param>
    /// <param name="parameterName">The constructor parameter identified by a failure.</param>
    /// <exception cref="ArgumentOutOfRangeException">The declared scalar is nonfinite.</exception>
    private static void ValidateScalar(float? value, string parameterName)
    {
        if (value is { } scalar && !float.IsFinite(scalar))
        {
            throw new ArgumentOutOfRangeException(parameterName, "Source material scalars must be finite.");
        }
    }

    /// <summary>Copies layer occurrences in source order while bounding storage and enumeration.</summary>
    /// <param name="layers">The optional source sequence, which is enumerated at most once.</param>
    /// <returns>An immutable list holding at most MaximumLayers immutable layer descriptors.</returns>
    /// <exception cref="ArgumentException">A layer occurrence is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The sequence supplies more than MaximumLayers occurrences.</exception>
    private static ReadOnlyCollection<SceneTextureLayer> CopyLayers(IEnumerable<SceneTextureLayer>? layers)
    {
        var copy = new List<SceneTextureLayer>();
        if (layers is null)
        {
            return copy.AsReadOnly();
        }

        foreach (var layer in layers)
        {
            if (copy.Count == MaximumLayers)
            {
                throw new ArgumentOutOfRangeException(nameof(layers),
                    "The source material has too many texture layers.");
            }

            if (layer is null)
            {
                throw new ArgumentException("Source material layers cannot contain null entries.", nameof(layers));
            }

            copy.Add(layer);
        }

        return copy.AsReadOnly();
    }
}
