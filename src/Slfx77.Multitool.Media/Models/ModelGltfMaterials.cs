// SPDX-License-Identifier: 0BSD

using System.Globalization;
using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Models;

/// <summary>
///     Admits ordinary GLB materials and explicit scalar/channel conversions without treating source summaries as
///     finished rendering.
/// </summary>
/// <remarks>
///     Image decoding, document-wide lighting evidence and any source-layer/transmission implementation belong
///     to later writer stages. Unsupported conversions remain blocking even though a candidate material is inspectable.
/// </remarks>
internal static class ModelGltfMaterials
{
    /// <summary>Plans one original material without decoding samples or mutating source state.</summary>
    /// <param name="source">The original document supplying image and sampler domains.</param>
    /// <param name="materialIndex">The exact source material index.</param>
    /// <param name="cancellationToken">Cancellation observed during source feature and binding traversal.</param>
    /// <returns>Ordinary candidate fields, normal-channel preparation and uniquely keyed admission evidence.</returns>
    /// <exception cref="ArgumentNullException">The document is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The material index is outside the original document.</exception>
    /// <exception cref="NotSupportedException">The source material still requires reader preparation.</exception>
    /// <exception cref="OperationCanceledException">Cancellation is requested.</exception>
    internal static ModelGltfMaterialPlan Plan(ModelDocument source, int materialIndex,
        CancellationToken cancellationToken = default)
    {
        return PlanCore(source, materialIndex, false, false, cancellationToken);
    }

    /// <summary>Admits front-face conversion only for the writer that reverses the consuming primitive's triangle indices.</summary>
    /// <param name="source">The original document supplying material and resource domains.</param>
    /// <param name="materialIndex">The exact source material index.</param>
    /// <param name="cancellationToken">Cancels material planning.</param>
    /// <returns>A material plan whose clockwise admission requires coordinated geometry lowering.</returns>
    internal static ModelGltfMaterialPlan PlanForWriter(ModelDocument source, int materialIndex,
        CancellationToken cancellationToken = default)
    {
        return PlanCore(source, materialIndex, true, false, cancellationToken);
    }

    /// <summary>
    ///     Admits front-face conversion and, when the caller promises it, vertex alpha that is not opacity, for the writer
    ///     that lowers every consuming primitive through the document overloads of <see cref="ModelGltfPrimitives" />.
    /// </summary>
    /// <param name="source">The original document supplying material and resource domains.</param>
    /// <param name="materialIndex">The exact source material index.</param>
    /// <param name="coordinateVertexAlpha">
    ///     Whether the enclosing writer writes COLOR_0 alpha as one on every primitive consuming a material for which
    ///     <see cref="WritesUnitVertexAlpha" /> is true. Without that promise such a material stays blocking, because glTF
    ///     multiplies COLOR_0 alpha into coverage. The same coordinated primitive calls also write RGBA one for
    ///     <see cref="WritesUnitVertexRgb" />; the promise includes that ignored RGB lowering and independent alpha.
    /// </param>
    /// <param name="cancellationToken">Cancels material planning.</param>
    /// <returns>A material plan whose clockwise and vertex-alpha admission requires coordinated geometry lowering.</returns>
    internal static ModelGltfMaterialPlan PlanForWriter(ModelDocument source, int materialIndex,
        bool coordinateVertexAlpha, CancellationToken cancellationToken = default)
    {
        return PlanCore(source, materialIndex, true, coordinateVertexAlpha, cancellationToken);
    }

    /// <summary>Reports whether the admitted output material samples a base or clearcoat normal texture consuming TANGENT.</summary>
    /// <param name="source">The original document supplying the material and image domains.</param>
    /// <param name="materialIndex">The consuming primitive's material index, or null for the glTF default material.</param>
    /// <returns>
    ///     True when the material declares a normal binding whose image content is resolved; false for no material, no
    ///     normal binding, or a normal binding that planning omits because its image content is unresolved.
    /// </returns>
    /// <exception cref="ArgumentNullException">The document is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The material index is outside the document.</exception>
    internal static bool ReadsTangents(ModelDocument source, int? materialIndex)
    {
        var material = Material(source, materialIndex);
        return (material?.NormalTexture is { } normal && !Unresolved(source, normal)) ||
               (material?.ClearcoatNormalTexture is { } coatNormal && !Unresolved(source, coatNormal));
    }

    /// <summary>Requires an explicit tangent space for an emitted clearcoat normal map without a resolved base normal map.</summary>
    /// <param name="document">The source document supplying exact material and image identities.</param>
    /// <param name="primitive">Only the primitive selected for emission, without inspecting unrelated meshes.</param>
    /// <returns>A blocking explanation when the emitted coat map lacks vertex normals or tangents; otherwise null.</returns>
    internal static string? ClearcoatBasisLimitation(ModelDocument document, ScenePrimitive primitive)
    {
        ArgumentNullException.ThrowIfNull(primitive);
        var material = Material(document, primitive.MaterialIndex);
        if (material?.ClearcoatNormalTexture is not { } coatNormal || Unresolved(document, coatNormal) ||
            (material.NormalTexture is { } baseNormal && !Unresolved(document, baseNormal)))
        {
            return null;
        }

        return primitive.NormalMode != SceneNormalMode.Vertex || primitive.Tangents is null
            ? "Clearcoat normal mapping requires vertex normals and tangents, or a resolved base normal map to define its tangent space."
            : null;
    }

    /// <summary>
    ///     Reports whether the consuming material routes vertex RGB to the ordinary base color while declaring that its
    ///     vertex alpha is not opacity, so the coordinated writer writes COLOR_0 alpha as one.
    /// </summary>
    /// <param name="source">The original document supplying the material domain.</param>
    /// <param name="materialIndex">The consuming primitive's material index, or null for the glTF default material.</param>
    /// <returns>
    ///     True for supported ambient/diffuse or ignored RGB, ordinary lighting, unit scale and non-opacity alpha.
    /// </returns>
    /// <exception cref="ArgumentNullException">The document is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The material index is outside the document.</exception>
    internal static bool WritesUnitVertexAlpha(ModelDocument source, int? materialIndex)
    {
        return Material(source, materialIndex)?.RenderState?.VertexColorUse is { UseAlphaForOpacity: false } use &&
               (UnitVertexAlpha(use) || UnitVertexRgb(use));
    }

    /// <summary>Reports when the material does not read vertex RGB, independently of opacity routing.</summary>
    /// <param name="source">The original document supplying the material domain.</param>
    /// <param name="materialIndex">The consuming primitive's material, or null for the glTF default.</param>
    /// <returns>True only for Ignore, ordinary lighting and unit scale.</returns>
    /// <exception cref="ArgumentNullException">The document is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The material index is outside the document.</exception>
    internal static bool WritesUnitVertexRgb(ModelDocument source, int? materialIndex)
    {
        return Material(source, materialIndex)?.RenderState?.VertexColorUse is { } use && UnitVertexRgb(use);
    }

    /// <summary>Plans the same material rules with explicit caller promises of coordinated geometry conversion.</summary>
    /// <param name="source">The original document.</param>
    /// <param name="materialIndex">The exact material index.</param>
    /// <param name="coordinateWinding">Whether the enclosing writer converts each consuming primitive's front-face winding.</param>
    /// <param name="coordinateVertexAlpha">
    ///     Whether the enclosing writer writes unit COLOR_0 alpha for non-opacity vertex
    ///     alpha.
    /// </param>
    /// <param name="cancellationToken">Cancels source traversal.</param>
    /// <returns>The candidate material and its supported or blocking feature evidence.</returns>
    /// <exception cref="NotSupportedException">The source material still requires reader preparation.</exception>
    private static ModelGltfMaterialPlan PlanCore(ModelDocument source, int materialIndex, bool coordinateWinding,
        bool coordinateVertexAlpha, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentOutOfRangeException.ThrowIfNegative(materialIndex);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(materialIndex, source.Materials.Count);
        cancellationToken.ThrowIfCancellationRequested();
        var original = source.Materials[materialIndex];
        if (original.Source?.RequiredPreparation is { } preparation)
        {
            throw new NotSupportedException(FormattableString.Invariant(
                $"Material {materialIndex}: {preparation.Code}: {preparation.Reason}"));
        }

        var summary = ModelGltfNormalCompanion.Derive(original, out var packedSpecularLayer, out _,
            cancellationToken);
        var candidate = summary?.Material ?? original;
        var rows = new List<ModelFidelityRow>();
        var limitations = new List<ModelFidelityRow>();
        var roughness = candidate.RoughnessFactor;
        var alphaMode = candidate.AlphaMode;
        var alphaCutoff = candidate.AlphaCutoff;
        var doubleSided = candidate.DoubleSided;
        var documentLighting = original.Source is
            { Unlit: false, LightingModel: SceneLightingModel.Phong or SceneLightingModel.BlinnPhong };

        var phongSpecularColor = PhongSpecularColor(original, packedSpecularLayer, cancellationToken);
        if (phongSpecularColor is not null)
        {
            Add(rows, materialIndex, "material/source/specular-factor", ModelFidelityOutcome.Degraded,
                "material.phong-strength-to-f0-color",
                "Static Phong/Blinn-Phong strength above one is multiplied into HDR specular RGB with unit scalar weight. This approximates the source response: KHR_materials_specular clamps F0 and leaves F90 controlled by the unit scalar, so the source highlight coefficient and BRDF are not preserved. The original source document remains unchanged; the mask keeps its independent sampling.");
        }

        Add(rows, materialIndex, "material/ordinary-fields", ModelFidelityOutcome.Exact, "material.fields-retained",
            phongSpecularColor is null
                ? "Ordinary factors and independent texture sampling identities are retained. This row covers field transport, not lighting, sampled pixels or complete source rendering."
                : "Other ordinary factors and independent texture sampling identities are retained. Specular strength/color are excluded from this row and classified under material/source/specular-factor; lighting and sampled pixels remain separate.");
        var unresolved = OmitUnresolved(source, candidate, materialIndex, rows,
            cancellationToken);
        if (summary is not null)
        {
            SourceIssues(source, original, summary, materialIndex, packedSpecularLayer, unresolved, rows, limitations,
                phongSpecularColor is not null, cancellationToken);
            if (original.Source!.Glossiness is { } gloss)
            {
                if (gloss < 0)
                {
                    Block(rows, limitations, materialIndex, "material/glossiness", "material.glossiness-negative",
                        "Negative source glossiness is outside the admitted sqrt(2/(g+2)) conversion domain.");
                }
                else
                {
                    roughness = (float)Math.Sqrt(2d / (gloss + 2d));
                    if (original.Source.RoughnessFactor is { } authoredRoughness && authoredRoughness != roughness)
                    {
                        Block(rows, limitations, materialIndex, "material/glossiness",
                            "material.glossiness-roughness-conflict",
                            "Authored roughness and the glossiness-derived roughness differ; this stage cannot preserve both independent source declarations.");
                    }
                    else
                    {
                        Add(rows, materialIndex, "material/glossiness", ModelFidelityOutcome.Converted,
                            "material.glossiness-to-roughness",
                            "Nonnegative glossiness maps to Float32 roughness using sqrt(2/(g+2)). This scalar conversion does not establish equivalent specular lighting; the enclosing writer accounts for source lighting separately.");
                    }
                }
            }
        }

        var blendPlan = ModelGltfBlendPlan.TryCreate(original);
        Alpha(original, materialIndex, rows, limitations, blendPlan, ref alphaMode, ref alphaCutoff);
        Raster(original, materialIndex, rows, limitations, coordinateWinding, coordinateVertexAlpha, ref doubleSided);
        ModelGltfDeclaredRasterRows.Add(original, materialIndex, doubleSided, rows);
        var portable = Clone(candidate, null, alphaMode, alphaCutoff, doubleSided, roughness, null, null,
            cancellationToken, omittedImages: unresolved, phongSpecularColor: phongSpecularColor);
        ValidateOrdinary(source, portable, materialIndex, rows, limitations, cancellationToken);
        ModelGltfNormalMapPlan? normal = null;
        if (original.Source is not null && portable.NormalTexture is { } binding)
        {
            normal = ModelGltfNormalMaps.Plan(materialIndex, binding, original.NormalGreen,
                cancellationToken: cancellationToken);
            rows.AddRange(normal.Fidelity);
            if (!normal.IsSupported)
            {
                limitations.AddRange(normal.Fidelity.Where(row => row.Outcome == ModelFidelityOutcome.Degraded));
            }
        }

        ModelGltfScalarAlphaPlan? scalar = null;
        if (packedSpecularLayer is { } layerIndex && portable.SpecularTexture is not null)
        {
            scalar = new ModelGltfScalarAlphaPlan(materialIndex, layerIndex, original.Layers[layerIndex]);
            rows.Add(scalar.Fidelity(false));
        }

        var fidelity = new ModelFidelityReport(rows, cancellationToken).Rows;
        cancellationToken.ThrowIfCancellationRequested();
        return new ModelGltfMaterialPlan(original, materialIndex, portable, normal, documentLighting, fidelity,
            limitations.AsReadOnly(), blendPlan, scalar, phongSpecularColor is not null);
    }

    /// <summary>Admits only a static, unclamped Phong strength-to-F0-color approximation.</summary>
    /// <param name="original">The untouched source, including declarations omitted by shorter projection copies.</param>
    /// <param name="packedSpecularLayer">The occurrence already admitted for independent scalar channel routing.</param>
    /// <param name="token">Cancels each source layer check.</param>
    /// <returns>Finite nonnegative HDR color, or null to retain the existing source refusal or unit-strength behavior.</returns>
    /// <remarks>O(L) time and O(1) scratch for L layers; no pixels, live resources or source mutations are involved.</remarks>
    private static Vector3? PhongSpecularColor(SceneMaterial original, int? packedSpecularLayer,
        CancellationToken token)
    {
        if (original.Source is not
            {
                Unlit: false,
                LightingModel: SceneLightingModel.Phong or SceneLightingModel.BlinnPhong,
                SpecularFactor: { } strength
            } source ||
            !float.IsFinite(strength) || strength <= 1 || source.LayerStack is not null ||
            source.PaletteLight is not null)
        {
            return null;
        }

        var color = source.SpecularColor ?? Vector3.One;
        if (!Nonnegative(color.X) || !Nonnegative(color.Y) || !Nonnegative(color.Z))
        {
            return null;
        }

        var foundMask = false;
        for (var index = 0; index < original.Layers.Count; index++)
        {
            token.ThrowIfCancellationRequested();
            var layer = original.Layers[index];
            if (layer.Role == SceneTextureLayerRole.SpecularColor)
            {
                return null;
            }

            if (layer.Role != SceneTextureLayerRole.Specular)
            {
                continue;
            }

            if (foundMask || layer.CoordinateGenerator is not null || layer.VertexFactor is not null ||
                layer.ClampSample || layer.AlphaOp.Clamp || layer.ClampResult)
            {
                return null;
            }

            foundMask = true;
            var projected = index == packedSpecularLayer ? ModelGltfNormalCompanion.WithAlphaSelector(layer) : layer;
            if (!SceneTextureLayerProjection.TryCreate(projected, 8, out var projection) ||
                projection.GetComponent(3) != new SceneTextureLayerComponentProjection(true, 1))
            {
                return null;
            }
        }

        var result = color * strength;
        return Nonnegative(result.X) && Nonnegative(result.Y) && Nonnegative(result.Z) ? result : null;
    }

    /// <summary>Maps every admitted texture occurrence into the output graph and applies a separately prepared normal image.</summary>
    /// <param name="plan">The admitted material plan; unsupported plans cannot produce a fallback material.</param>
    /// <param name="remap">Maps each ordinary binding while retaining its intended independent sampling policy.</param>
    /// <param name="preparedNormalImageIndex">
    ///     The final output image for required normal pixel conversion, or null when none
    ///     is needed.
    /// </param>
    /// <param name="cancellationToken">Cancellation observed before and between binding remaps.</param>
    /// <param name="preparedScalarImageIndex">The independently prepared scalar-alpha image, when required.</param>
    /// <returns>A new ordinary material without source form, render-state declarations or arbitrary extras.</returns>
    /// <exception cref="ArgumentNullException">The plan or remapping function is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The prepared image index is negative.</exception>
    /// <exception cref="ArgumentException">A prepared normal image was supplied to a material without a normal binding.</exception>
    /// <exception cref="NotSupportedException">Admission failed or required normal pixel preparation is missing.</exception>
    /// <exception cref="OperationCanceledException">Cancellation is requested; no partial material is returned.</exception>
    internal static SceneMaterial Apply(ModelGltfMaterialPlan plan,
        Func<SceneTextureBinding, SceneTextureBinding> remap,
        int? preparedNormalImageIndex = null, CancellationToken cancellationToken = default,
        int? preparedScalarImageIndex = null)
    {
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentNullException.ThrowIfNull(remap);
        if (preparedNormalImageIndex < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(preparedNormalImageIndex));
        }

        if (preparedScalarImageIndex < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(preparedScalarImageIndex));
        }

        cancellationToken.ThrowIfCancellationRequested();
        if (!plan.IsSupported)
        {
            throw new NotSupportedException(string.Join("; ",
                plan.Limitations.Select(row => row.FeatureId + ": " + row.Description)));
        }

        if (preparedNormalImageIndex is not null && plan.PortableMaterial.NormalTexture is null)
        {
            throw new ArgumentException("A prepared normal image requires a normal texture binding.",
                nameof(preparedNormalImageIndex));
        }

        if (plan.NormalMapPlan?.RequiresPixelChanges == true && preparedNormalImageIndex is null)
        {
            throw new NotSupportedException("The material requires prepared normal-map pixels before application.");
        }

        if (plan.ScalarAlphaPlan is not null && preparedScalarImageIndex is null)
        {
            throw new NotSupportedException(
                "The material requires independent scalar-alpha pixels before application.");
        }

        if (preparedScalarImageIndex is not null && plan.ScalarAlphaPlan is null)
        {
            throw new ArgumentException("A prepared scalar image requires its exact scalar-alpha plan.",
                nameof(preparedScalarImageIndex));
        }

        var source = plan.PortableMaterial;
        return Clone(source, remap, source.AlphaMode, source.AlphaCutoff, source.DoubleSided,
            source.RoughnessFactor, preparedNormalImageIndex, null, cancellationToken,
            plan.NormalMapPlan?.Specular is not null, preparedScalarImageIndex: preparedScalarImageIndex);
    }

    /// <summary>
    ///     Remaps an already lowered material during final image/sampler compaction without repeating admission or normal
    ///     conversion.
    /// </summary>
    /// <param name="source">An ordinary material whose source form and render-state declarations have already been lowered.</param>
    /// <param name="remap">Maps all optional texture bindings into the final output domains.</param>
    /// <param name="cancellationToken">Cancellation observed before and between binding remaps.</param>
    /// <returns>A new material retaining every ordinary factor and each remapped sampling identity.</returns>
    /// <exception cref="ArgumentNullException">The source or remapping function is null.</exception>
    /// <exception cref="ArgumentException">The material still retains source form or render state requiring admission.</exception>
    /// <exception cref="OperationCanceledException">Cancellation is requested.</exception>
    internal static SceneMaterial Rebind(SceneMaterial source, Func<SceneTextureBinding, SceneTextureBinding> remap,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(remap);
        cancellationToken.ThrowIfCancellationRequested();
        if (source.Source is not null || source.RenderState is not null)
        {
            throw new ArgumentException("Final binding compaction requires an already lowered ordinary material.",
                nameof(source));
        }

        return Clone(source, remap, source.AlphaMode, source.AlphaCutoff, source.DoubleSided,
            source.RoughnessFactor, null, null, cancellationToken);
    }

    /// <summary>Retains the ordinary channels while selecting the explicitly degraded brightness-alpha fallback.</summary>
    /// <param name="source">The prepared source-free material.</param>
    /// <param name="texture">Its prepared brightness-alpha base texture, or null for an untextured surface.</param>
    /// <param name="cancellationToken">Cancels before copying fields.</param>
    /// <returns>A BLEND material; the caller must report the missing source blend algebra.</returns>
    internal static SceneMaterial BrightnessAlphaFallback(SceneMaterial source, SceneTextureBinding? texture,
        CancellationToken cancellationToken)
    {
        return Clone(source, null, SceneAlphaMode.Blend, source.AlphaCutoff,
            source.DoubleSided, source.RoughnessFactor, null, (source.BaseColor, texture), cancellationToken);
    }

    /// <summary>Classifies source-summary limitations individually, excluding features handled by dedicated lowering below.</summary>
    /// <param name="document">The original image domain, used to name omitted layer images.</param>
    /// <param name="original">The original material retaining exact source fields.</param>
    /// <param name="summary">The shared algebraic projection, which does not itself admit source rendering.</param>
    /// <param name="index">The source material identity.</param>
    /// <param name="packedSpecularLayer">
    ///     A single scalar layer whose declared channel is explicitly routed by independent alpha preparation.
    /// </param>
    /// <param name="omittedImages">The unresolved images whose ordinary bindings the portable material omits.</param>
    /// <param name="rows">The accumulating evidence.</param>
    /// <param name="limitations">The accumulating blocking feature rows.</param>
    /// <param name="approximatesPhongSpecularStrength">Whether the one scalar range issue has explicit approximate lowering.</param>
    /// <param name="cancellationToken">Cancellation observed during bounded issue/layer traversal.</param>
    private static void SourceIssues(ModelDocument document, SceneMaterial original, SceneMaterialSummary summary,
        int index, int? packedSpecularLayer, HashSet<int> omittedImages,
        List<ModelFidelityRow> rows, List<ModelFidelityRow> limitations, bool approximatesPhongSpecularStrength,
        CancellationToken cancellationToken)
    {
        foreach (var group in summary.Issues.GroupBy(issue => issue.Feature, StringComparer.Ordinal))
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (group.Key is "render-state/alpha" or "normal-green" or "lighting-model" or "glossiness")
            {
                continue;
            }

            if (approximatesPhongSpecularStrength && group.Key == "specular-factor")
            {
                continue;
            }

            var description = string.Join(" ", group.Select(issue => issue.Description));
            if (group.Key == "ambient-color")
            {
                Add(rows, index, "material/source/ambient-color", ModelFidelityOutcome.Degraded,
                    "material.ambient-unrepresented",
                    "The independent source ambient term has no ordinary PBR factor. Output uses the consuming viewer's lighting environment; the source ambient term is not reproduced.");
            }
            else if (UnrepresentedLayer(original, group.Key, group.Count()) is { } layer)
            {
                Add(rows, index, "material/source/" + group.Key, ModelFidelityOutcome.Degraded,
                    UnrepresentedCode(layer.Role), UnrepresentedDescription(document, group.Key, layer));
            }
            else
            {
                Block(rows, limitations, index, "material/source/" + group.Key, "material.source-lowering-unavailable",
                    description);
            }
        }

        var blockedLayers = summary.Issues.Where(issue => issue.Feature.StartsWith("layers/", StringComparison.Ordinal))
            .Select(issue => issue.Feature).ToHashSet(StringComparer.Ordinal);
        var repeatedRoles = original.Layers.GroupBy(layer => layer.Role).Where(group => group.Count() > 1)
            .Select(group => group.Key).ToHashSet();
        var blockedBase = original.Layers.Any(layer =>
            layer.Role is SceneTextureLayerRole.Detail or SceneTextureLayerRole.Dark or SceneTextureLayerRole.Decal);
        for (var layerIndex = 0; layerIndex < original.Layers.Count; layerIndex++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var key = "layers/" + layerIndex;
            if (blockedLayers.Contains(key))
            {
                continue;
            }

            if (layerIndex == packedSpecularLayer &&
                !omittedImages.Contains(original.Layers[layerIndex].Binding.ImageIndex))
            {
                Add(rows, index, "material/source/" + key, ModelFidelityOutcome.Converted,
                    "material.scalar-channel-routed",
                    "This single specular layer retains its scalar multiplier, declared source channel and independent sampling. Separate scalar preparation copies that channel into its own output alpha before material application.");
            }
            else if (repeatedRoles.Contains(original.Layers[layerIndex].Role) ||
                     (blockedBase && original.Layers[layerIndex].Role == SceneTextureLayerRole.BaseColor))
            {
                Block(rows, limitations, index, "material/source/" + key, "material.layer-stack-unavailable",
                    "This occurrence belongs to a source layer stack whose combined binding and pixels are not yet lowered; an isolated role projection is not an output representation.");
            }
            else if (omittedImages.Contains(original.Layers[layerIndex].Binding.ImageIndex))
            {
                Add(rows, index, "material/source/" + key, ModelFidelityOutcome.Dropped,
                    "material.unresolved-layer-omitted",
                    "This single role samples image " +
                    original.Layers[layerIndex].Binding.ImageIndex.ToString(CultureInfo.InvariantCulture) + " " +
                    ModelGltfImages.Identity(document.Images[original.Layers[layerIndex].Binding.ImageIndex]) +
                    ". That content does not exist, so the ordinary binding it projects to is omitted and reported under material/bindings; no placeholder pixels are invented.");
            }
            else
            {
                Add(rows, index, "material/source/" + key, ModelFidelityOutcome.Converted, "material.layer-projected",
                    "This single role's declared sampled-channel multiplication projects to its ordinary texture binding and factors. No pixels are baked; image transfer and full shading evidence remain separate.");
            }
        }
    }

    /// <summary>
    ///     Selects a layer whose only summary issue is a role with no ordinary glTF material field that this writer omits
    ///     with a Degraded row: environment reflection, its mask, or parallax.
    /// </summary>
    /// <param name="original">The original material whose layer sequence the issue key addresses.</param>
    /// <param name="feature">The summary issue key, such as layers/4.</param>
    /// <param name="issueCount">The number of summary issues sharing that key.</param>
    /// <returns>The addressed layer, or null for every other key, role or issue combination, which stays blocking.</returns>
    /// <remarks>
    ///     Light maps share the summary's no-field issue but change the drawn base color, so they remain blocking. The
    ///     omitted roles never contribute to another ordinary binding, so omitting them leaves the base color, normal and
    ///     other ordinary maps unchanged.
    /// </remarks>
    private static SceneTextureLayer? UnrepresentedLayer(SceneMaterial original, string feature, int issueCount)
    {
        if (issueCount != 1 || !feature.StartsWith("layers/", StringComparison.Ordinal) ||
            !int.TryParse(feature.AsSpan(7), NumberStyles.None, CultureInfo.InvariantCulture, out var layerIndex) ||
            layerIndex >= original.Layers.Count)
        {
            return null;
        }

        var layer = original.Layers[layerIndex];
        return layer.Role is SceneTextureLayerRole.Environment or SceneTextureLayerRole.EnvironmentMask
            or SceneTextureLayerRole.Parallax
            ? layer
            : null;
    }

    /// <summary>Names the omitted role's reason code.</summary>
    /// <param name="role">An environment, environment-mask or parallax role.</param>
    /// <returns>The invariant reason code for that role.</returns>
    private static string UnrepresentedCode(SceneTextureLayerRole role)
    {
        return role switch
        {
            SceneTextureLayerRole.Environment => "material.environment-unrepresented",
            SceneTextureLayerRole.EnvironmentMask => "material.environment-mask-unrepresented",
            _ => "material.parallax-unrepresented"
        };
    }

    /// <summary>Describes one omitted environment, environment-mask or parallax layer and names its unembedded image.</summary>
    /// <param name="document">The original image domain.</param>
    /// <param name="feature">The layer's summary key, such as layers/4.</param>
    /// <param name="layer">The omitted layer.</param>
    /// <returns>The concrete omission, the image identity and the unchanged ordinary maps.</returns>
    private static string UnrepresentedDescription(ModelDocument document, string feature, SceneTextureLayer layer)
    {
        var image = layer.Binding.ImageIndex;
        var named = "Source " + feature + " samples image " + image.ToString(CultureInfo.InvariantCulture) + " " +
                    ((uint)image < (uint)document.Images.Count
                        ? ModelGltfImages.Identity(document.Images[image])
                        : "outside the document's image domain") + ". ";
        return named + layer.Role switch
        {
            SceneTextureLayerRole.Environment =>
                "Core glTF has no per-material environment reflection; image-based lighting belongs to the viewer. The output omits this layer and does not embed its image, so the source reflection term is not reproduced. The base color, normal and other ordinary maps are unchanged.",
            SceneTextureLayerRole.EnvironmentMask =>
                "This mask scales the source environment reflection, which the output does not reproduce, so the output omits the layer and does not embed its image. The base color, normal and other ordinary maps are unchanged.",
            _ =>
                "Core glTF has no parallax or height field, so ordinary maps are sampled at their unshifted texture coordinates and the source's view-dependent parallax offset is not reproduced; no bound is established for that offset. The output omits this layer and does not embed its image."
        };
    }

    /// <summary>Omits ordinary bindings whose image content does not exist and reports each omission by name.</summary>
    /// <param name="document">The original image domain.</param>
    /// <param name="candidate">The ordinary candidate whose bindings are examined.</param>
    /// <param name="index">The source material identity.</param>
    /// <param name="rows">All material evidence.</param>
    /// <param name="cancellationToken">Cancellation observed for each binding.</param>
    /// <returns>The unresolved image indices the portable material omits; empty when every sampled image exists.</returns>
    /// <remarks>
    ///     A missing image has no pixels to approximate, so the binding is dropped and reported instead of refusing the
    ///     model; no placeholder is invented. Scalar and normal images are independent, so an absent map never removes
    ///     another resolved map.
    /// </remarks>
    private static HashSet<int> OmitUnresolved(ModelDocument document, SceneMaterial candidate, int index,
        List<ModelFidelityRow> rows, CancellationToken cancellationToken)
    {
        var omitted = new HashSet<int>();
        foreach (var (key, binding) in Bindings(candidate))
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (binding is not { } value || !Unresolved(document, value))
            {
                continue;
            }

            omitted.Add(value.ImageIndex);
            Add(rows, index, "material/bindings/" + key, ModelFidelityOutcome.Dropped,
                "material.unresolved-image-omitted",
                "The " + key + " binding samples image " + value.ImageIndex.ToString(CultureInfo.InvariantCulture) +
                " " + ModelGltfImages.Identity(document.Images[value.ImageIndex]) +
                ". That content does not exist, so the output material omits this binding instead of refusing the model. No placeholder pixels are invented; the drawn surface lacks this map.");
        }

        return omitted;
    }

    /// <summary>Lists the ordinary bindings in their fixed report order.</summary>
    /// <param name="material">The ordinary candidate or source material.</param>
    /// <returns>Each report key with its optional binding, including absent ones.</returns>
    private static (string Key, SceneTextureBinding? Binding)[] Bindings(SceneMaterial material)
    {
        return
        [
            ("base-color", material.Texture), ("normal", material.NormalTexture),
            ("metallic-roughness", material.MetallicRoughnessTexture),
            ("specular", material.SpecularTexture), ("specular-color", material.SpecularColorTexture),
            ("occlusion", material.OcclusionTexture), ("emissive", material.EmissiveTexture),
            ("transmission", material.TransmissionTexture), ("clearcoat", material.ClearcoatTexture),
            ("clearcoat-roughness", material.ClearcoatRoughnessTexture),
            ("clearcoat-normal", material.ClearcoatNormalTexture)
        ];
    }

    /// <summary>Recognizes an in-domain binding whose image content does not exist.</summary>
    /// <param name="document">The original image domain.</param>
    /// <param name="binding">The optional binding.</param>
    /// <returns>True only for a binding whose in-range image is unresolved; out-of-range bindings stay for domain validation.</returns>
    private static bool Unresolved(ModelDocument document, SceneTextureBinding? binding)
    {
        return binding is { } value && (uint)value.ImageIndex < (uint)document.Images.Count &&
               ModelGltfImages.IsUnresolved(document.Images[value.ImageIndex]);
    }

    /// <summary>Resolves an optional consuming material with explicit domain checks.</summary>
    /// <param name="source">The original document.</param>
    /// <param name="materialIndex">The consuming material index, or null for the glTF default material.</param>
    /// <returns>The source material, or null when the primitive declares none.</returns>
    /// <exception cref="ArgumentNullException">The document is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The material index is outside the document.</exception>
    private static SceneMaterial? Material(ModelDocument source, int? materialIndex)
    {
        ArgumentNullException.ThrowIfNull(source);
        if (materialIndex is not { } index)
        {
            return null;
        }
#pragma warning disable S3236 // Report the caller-facing nullable parameter, not its unwrapped local alias.
        ArgumentOutOfRangeException.ThrowIfNegative(index, nameof(materialIndex));
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, source.Materials.Count, nameof(materialIndex));
#pragma warning restore S3236
        return source.Materials[index];
    }

    /// <summary>Recognizes ignored RGB under the established unit-scale lighting profile.</summary>
    /// <param name="use">The authored routing, kept unchanged in the source document.</param>
    /// <returns>True when coordinated RGB-one output preserves the drawn RGB modulation.</returns>
    private static bool UnitVertexRgb(SceneVertexColorUse use)
    {
        return use is
        {
            Source: SceneVertexColorSource.Ignore,
            Lighting: SceneVertexLightingMode.EmissiveAmbientDiffuse
        } && use.NeutralScale == Vector4.One;
    }

    /// <summary>Recognizes ordinary RGB modulation whose vertex alpha is declared not to be opacity.</summary>
    /// <param name="use">The source vertex-color routing.</param>
    /// <returns>True for ambient/diffuse RGB, emissive/ambient/diffuse lighting, unit scale and non-opacity alpha.</returns>
    private static bool UnitVertexAlpha(SceneVertexColorUse use)
    {
        return use is
               {
                   Source: SceneVertexColorSource.AmbientDiffuse,
                   Lighting: SceneVertexLightingMode.EmissiveAmbientDiffuse, UseAlphaForOpacity: false
               } &&
               use.NeutralScale == Vector4.One;
    }

    /// <summary>Admits ordinary alpha algebra and the explicitly declared unfiltered eight-bit strict-threshold conversion.</summary>
    /// <param name="source">The original material and independent blend/test declarations.</param>
    /// <param name="index">The original material identity.</param>
    /// <param name="rows">The evidence destination.</param>
    /// <param name="limitations">The blocking rows destination.</param>
    /// <param name="blendPlan">The recognized source RGB equation, if a transmission recipe is available.</param>
    /// <param name="mode">The candidate alpha mode, updated only for a supported mapping.</param>
    /// <param name="cutoff">The candidate mask threshold.</param>
    private static void Alpha(SceneMaterial source, int index, List<ModelFidelityRow> rows,
        List<ModelFidelityRow> limitations,
        ModelGltfBlendPlan? blendPlan, ref SceneAlphaMode mode, ref float cutoff)
    {
        if (blendPlan is not null)
        {
            mode = SceneAlphaMode.Opaque;
            Add(rows, index, "material/alpha", null, "material.blend-preparation-pending",
                "The source RGB equation requires per-primitive emission/transmission preparation or an explicitly degraded brightness-alpha fallback.");
            Add(rows, index, "render-state/framebuffer-alpha", ModelFidelityOutcome.Degraded,
                "material.framebuffer-alpha-unrepresented",
                "Surface transmission represents an RGB contribution; the independent source framebuffer-alpha equation and engine compositing order are not reproduced.");
            return;
        }

        if (source.RenderState is null && source.Source is null)
        {
            if (mode == SceneAlphaMode.Additive)
            {
                Block(rows, limitations, index, "material/alpha", "material.transmission-unimplemented",
                    "Legacy additive output requires the approved transmission path; no brightness-to-alpha fallback is selected by this stage.");
            }
            else if (mode == SceneAlphaMode.Subtractive)
            {
                Block(rows, limitations, index, "material/alpha", "material.subtractive-unrepresented",
                    "Legacy subtractive output removes light, which no glTF material can draw; no fallback is selected by this stage.");
            }
            else
            {
                Add(rows, index, "material/alpha", ModelFidelityOutcome.Exact, "material.ordinary-alpha-retained",
                    "The existing ordinary alpha mode and cutoff are retained without interpreting missing source render state.");
            }

            return;
        }

        var state = source.RenderState;
        if (ZeroAlphaSourceOver(state) is { } sourceOver)
        {
            state = sourceOver;
            Add(rows, index, "render-state/alpha-test", ModelFidelityOutcome.Converted,
                "material.zero-alpha-test-redundant",
                "For normalized source-over opacity, strict greater-than-zero rejects only samples that leave the destination unchanged. The source declares no depth writes or enabled stencil test, so BLEND preserves the test's effect on drawn color. The source framebuffer-alpha equation and other raster details are reported separately.");
        }

        var alpha = SceneMaterialAlphaSummary.Derive(state);
        var complete = state?.Blend is not null && state.AlphaTest is not null;
        if (state?.Blend?.Enabled != true && state?.AlphaTest is
                { Enabled: true, Compare: SceneCompareFunction.Greater, RawReference: <= 254 } test &&
            test.RawReference is { } raw && test.Reference == raw / 255d)
        {
            mode = SceneAlphaMode.Mask;
            cutoff = (float)((raw + .5d) / 255d);
            Add(rows, index, "material/alpha", ModelFidelityOutcome.Converted, "material.alpha-eight-bit-greater",
                "MASK uses (T+0.5)/255 for the declared raw eight-bit threshold T. This preserves unfiltered eight-bit comparison only; continuous, filtered and GPU alpha fidelity is not established.");
            if (!complete)
            {
                Add(rows, index, "render-state/alpha-declarations", ModelFidelityOutcome.Degraded,
                    "material.alpha-undeclared",
                    "Blend state is undeclared; disabled blending is an explicit output assumption, not a verified engine default.");
            }
        }
        else if (alpha.Mode is { } candidate && candidate is not (SceneAlphaMode.Additive or SceneAlphaMode.Subtractive) &&
                 alpha.IsExact)
        {
            mode = candidate;
            if (alpha.Cutoff is { } threshold)
            {
                cutoff = threshold;
            }

            Add(rows, index, "material/alpha", ModelFidelityOutcome.Exact, "material.alpha-algebra-retained",
                alpha.Reason +
                " Exactness is limited to the summary's normalized alpha algebra, not complete GPU rendering.");
        }
        else if (!complete && !alpha.RequiresConversion && alpha.Mode is { } incomplete &&
                 incomplete is not (SceneAlphaMode.Additive or SceneAlphaMode.Subtractive))
        {
            // Missing declarations alone may select an explicit degraded assumption; unsupported declared algebra may not.
            var completed =
                new SceneRenderState(state?.Blend ?? DisabledBlend(), state?.AlphaTest ?? DisabledAlphaTest());
            if (SceneMaterialAlphaSummary.Derive(completed).IsExact)
            {
                mode = incomplete;
                if (alpha.Cutoff is { } threshold)
                {
                    cutoff = threshold;
                }

                Add(rows, index, "material/alpha", ModelFidelityOutcome.Degraded, "material.alpha-undeclared",
                    alpha.Reason + " The output assumes missing blend/test declarations are disabled.");
            }
            else
            {
                Block(rows, limitations, index, "material/alpha", "material.alpha-lowering-unavailable", alpha.Reason);
            }
        }
        else if (FramebufferAlphaOnly(state, alpha) is { } drawn)
        {
            // Only the framebuffer's stored alpha differs; the drawn RGB is the ordinary mode's exact algebra.
            mode = drawn;
            Add(rows, index, "material/alpha", ModelFidelityOutcome.Exact, "material.rgb-blend-retained",
                "The source RGB equation is the portable " + drawn +
                " algebra over normalized source and destination components, so the drawn color keeps that ordinary alpha mode. Exactness is limited to normalized RGB algebra, not complete GPU rendering; render-state/framebuffer-alpha reports the separate alpha equation.");
            Add(rows, index, "render-state/framebuffer-alpha", ModelFidelityOutcome.Degraded,
                "material.framebuffer-alpha-unrepresented",
                alpha.Reason +
                " That separate equation only sets the alpha stored in the framebuffer, which no RGB term of this material reads. glTF has no framebuffer-alpha output, so the stored alpha (visible only to a later destination-alpha blend or an alpha-preserving capture) is not reproduced; the drawn RGB is unchanged.");
        }
        else if (alpha.Mode == SceneAlphaMode.Subtractive)
        {
            Block(rows, limitations, index, "material/alpha", "material.subtractive-unrepresented",
                alpha.Reason + " Subtractive output removes light, which no glTF material can draw; no fallback is selected by this stage.");
        }
        else
        {
            Block(rows, limitations, index, "material/alpha",
                alpha.Mode == SceneAlphaMode.Additive
                    ? "material.transmission-unimplemented"
                    : "material.alpha-lowering-unavailable",
                alpha.Reason +
                " Required alpha/transmission image or geometry lowering is not implemented by this stage.");
        }
    }

    /// <summary>Removes the test from the candidate only when its discarded sample has no portable draw effect.</summary>
    private static SceneRenderState? ZeroAlphaSourceOver(SceneRenderState? state)
    {
        if (state is not
            {
                Blend: { Enabled: true } blend,
                AlphaTest: { Enabled: true, Compare: SceneCompareFunction.Greater, Reference: 0 },
                Depth: { Write: false }
            } || state.Stencil?.Test?.Enabled == true)
        {
            return null;
        }

        var candidate = new SceneRenderState(blend, DisabledAlphaTest());
        var summary = SceneMaterialAlphaSummary.Derive(candidate);
        return summary.Mode == SceneAlphaMode.Blend &&
               (summary.IsExact || FramebufferAlphaOnly(candidate, summary) == SceneAlphaMode.Blend)
            ? candidate
            : null;
    }

    /// <summary>
    ///     Recognizes complete enabled blending whose RGB equation is the portable Opaque or Blend algebra and whose only
    ///     difference from that profile is the separate alpha-channel equation.
    /// </summary>
    /// <param name="state">The original render state.</param>
    /// <param name="alpha">The state's own alpha summary.</param>
    /// <returns>
    ///     The ordinary alpha mode drawing the same RGB, or null when the RGB equation, a declaration, the alpha test or
    ///     the final clamping differs from that profile.
    /// </returns>
    /// <remarks>
    ///     The check replaces only the alpha-channel equation with the profile's own (ONE and ZERO for Opaque, ONE and
    ///     one minus source alpha for Blend, with the RGB clamp) and requires Core's summary to find the result exact
    ///     with the same mode. The RGB factors read source alpha only, so the alpha equation cannot change drawn RGB.
    /// </remarks>
    private static SceneAlphaMode? FramebufferAlphaOnly(SceneRenderState? state, SceneMaterialAlphaSummary alpha)
    {
        if (state is not { Blend: { Enabled: true } blend, AlphaTest: { Enabled: false } test } ||
            alpha.Mode is not (SceneAlphaMode.Opaque or SceneAlphaMode.Blend) ||
            blend.ColorEquation.Clamp != blend.AlphaEquation.Clamp)
        {
            return null;
        }

        var destination = alpha.Mode == SceneAlphaMode.Blend
            ? new SceneBlendTerm(Vector4.One, -Vector4.One, SceneBlendInput.SourceAlpha)
            : SceneBlendTerm.Zero;
        var profile = new SceneBlendEquation(SceneBlendTerm.One, destination, SceneBlendOperation.Add,
            blend.ColorEquation.Clamp);
        var replaced =
            SceneMaterialAlphaSummary.Derive(new SceneRenderState(new SceneBlendState(blend.ColorEquation, profile),
                test));
        return replaced.IsExact && replaced.Mode == alpha.Mode ? alpha.Mode : null;
    }

    /// <summary>
    ///     Accounts for independent raster declarations and blocks orientation or vertex-routing changes that require
    ///     geometry work.
    /// </summary>
    /// <param name="source">The immutable original declarations.</param>
    /// <param name="index">The source material identity.</param>
    /// <param name="rows">All feature evidence.</param>
    /// <param name="limitations">Blocking feature evidence.</param>
    /// <param name="coordinateWinding">Whether the enclosing writer reverses clockwise primitive indices.</param>
    /// <param name="coordinateVertexAlpha">
    ///     Whether the enclosing writer writes unit COLOR_0 alpha for non-opacity vertex
    ///     alpha.
    /// </param>
    /// <param name="doubleSided">The admitted ordinary face-visibility setting.</param>
    private static void Raster(SceneMaterial source, int index, List<ModelFidelityRow> rows,
        List<ModelFidelityRow> limitations, bool coordinateWinding, bool coordinateVertexAlpha, ref bool doubleSided)
    {
        if (source.RenderState is not { } state)
        {
            return;
        }

        if (state.Depth is not null)
        {
            Add(rows, index, "render-state/depth", ModelFidelityOutcome.Degraded, "material.depth-unrepresented",
                "glTF has no per-material source depth comparison, write or bias controls. Output uses viewer depth behavior without a geometric decal offset.");
        }

        if (state.ViewDepthOffset is not null)
        {
            Add(rows, index, "render-state/view-depth-offset", ModelFidelityOutcome.Degraded,
                "material.view-depth-offset-unrepresented",
                "glTF does not execute the declared affine perspective-distance or normalized orthographic test-depth adjustment. The exact declaration is retained as source metadata; output geometry and viewer depth remain unchanged.");
        }

        if (state.Stencil?.Test is not null)
        {
            Add(rows, index, "render-state/stencil-test", ModelFidelityOutcome.Degraded,
                "material.stencil-unrepresented",
                "Source stencil testing, masks and updates are not executed. The material draws with the viewer's ordinary behavior and no source stencil restriction.");
        }

        if (state.DrawOrder is not null)
        {
            Add(rows, index, "render-state/draw-order", ModelFidelityOutcome.Degraded,
                "material.draw-order-unrepresented",
                "Source priority and sorting are not represented; the output viewer chooses ordering for ordinary materials.");
        }

        if (state.ViewAngleOpacity is not null)
        {
            Add(rows, index, "render-state/view-angle-opacity", ModelFidelityOutcome.Degraded,
                "material.view-angle-unrepresented",
                "The source view-angle opacity ramp is not evaluated; output opacity is the ordinary material/texture/vertex alpha without that multiplier.");
        }

        if (state.Cull is { } cull)
        {
            if (cull is SceneCullMode.Front or SceneCullMode.FrontAndBack)
            {
                Block(rows, limitations, index, "render-state/cull", "material.cull-lowering-unavailable",
                    "Front-face or all-face rejection requires explicit geometry/visibility lowering; ordinary back-face culling is not a substitute.");
            }
            else
            {
                doubleSided = cull == SceneCullMode.None;
                Add(rows, index, "render-state/cull", ModelFidelityOutcome.Converted, "material.cull-to-double-sided",
                    "Explicit no-cull/back-cull is represented by doubleSided with the separately admitted front-face winding.");
            }
        }

        if (state.FrontFace is { } winding)
        {
            if (winding == SceneFaceWinding.Clockwise && !coordinateWinding)
            {
                Block(rows, limitations, index, "render-state/front-face", "material.winding-lowering-unavailable",
                    "Clockwise source front faces require coordinated geometry and normal handling; this stage does not reverse them.");
            }
            else if (winding == SceneFaceWinding.Clockwise)
            {
                Add(rows, index, "render-state/front-face", ModelFidelityOutcome.Converted,
                    "material.front-face-index-reversal",
                    "The enclosing GLB writer reverses each consuming primitive's triangle indices to counterclockwise fronts. Authored shading channels stay unchanged; flat normals derive from the reversed faces. Coordinate parents remain independent.");
            }
            else
            {
                Add(rows, index, "render-state/front-face", ModelFidelityOutcome.Exact, "material.front-face-retained",
                    "The source counterclockwise front-face declaration agrees with glTF; document transform handling remains separate.");
            }
        }

        if (state.Stencil is { } stencil)
        {
            var expectedDoubleSided = stencil.DrawMode == SceneStencilDrawMode.Both;
            if (stencil.DrawMode == SceneStencilDrawMode.Clockwise)
            {
                Block(rows, limitations, index, "render-state/stencil-orientation",
                    "material.stencil-winding-unavailable",
                    "Clockwise-only stencil draw orientation requires explicit winding conversion, which is not implemented here.");
            }
            else if (stencil.DrawMode == SceneStencilDrawMode.CounterClockwise &&
                     state.FrontFace == SceneFaceWinding.Clockwise)
            {
                Block(rows, limitations, index, "render-state/stencil-orientation", "material.orientation-conflict",
                    "Counterclockwise-only stencil draw orientation conflicts with reversing clockwise material fronts. The independent projected-face restriction is not lowered.");
            }
            else if (state.Cull is not null && doubleSided != expectedDoubleSided)
            {
                Block(rows, limitations, index, "render-state/stencil-orientation", "material.orientation-conflict",
                    "The separate cull and stencil draw-orientation declarations do not project to one doubleSided choice.");
            }
            else
            {
                doubleSided = expectedDoubleSided;
                Add(rows, index, "render-state/stencil-orientation", ModelFidelityOutcome.Converted,
                    "material.stencil-orientation-to-double-sided",
                    "Counterclockwise/both draw orientation maps to ordinary single/double-sided rendering; stencil testing is accounted separately.");
            }
        }

        if (state.VertexColorUse is { } color)
        {
            if (color.Source == SceneVertexColorSource.AmbientDiffuse &&
                color.Lighting == SceneVertexLightingMode.EmissiveAmbientDiffuse && color.NeutralScale == Vector4.One &&
                color.UseAlphaForOpacity)
            {
                Add(rows, index, "render-state/vertex-color-use", ModelFidelityOutcome.Converted,
                    "material.vertex-color-base-modulation",
                    "Ordinary COLOR_0 modulates base RGB and alpha with unit scale. Source lighting and color-space shading discrepancies remain separately classified.");
            }
            else if (coordinateVertexAlpha && UnitVertexRgb(color))
            {
                Add(rows, index, "render-state/vertex-color-use", ModelFidelityOutcome.Converted,
                    color.UseAlphaForOpacity ? "material.vertex-rgb-ignore-to-unit" : "material.vertex-color-ignore-to-unit",
                    color.UseAlphaForOpacity
                        ? "The source uses vertex alpha for opacity and ignores vertex RGB. The enclosing writer retains COLOR_0 alpha and writes RGB as one on every consuming primitive."
                        : "The source reads neither vertex RGB nor vertex alpha. The enclosing writer writes COLOR_0 RGBA as one on every consuming primitive and reports replaced source values there (vertex-colors/ignored). Material color and opacity remain unchanged.");
            }
            else if (coordinateVertexAlpha && UnitVertexAlpha(color))
            {
                Add(rows, index, "render-state/vertex-color-use", ModelFidelityOutcome.Converted,
                    "material.vertex-color-rgb-modulation",
                    "Ordinary COLOR_0 modulates base RGB with unit scale. The source declares that vertex alpha is not opacity, so the enclosing writer writes COLOR_0 alpha as one on every consuming primitive and reports the replaced values there (vertex-colors/alpha). Source lighting and color-space shading discrepancies remain separately classified.");
            }
            else
            {
                Block(rows, limitations, index, "render-state/vertex-color-use",
                    "material.vertex-color-routing-unavailable",
                    "Ignoring/rerouting RGB, nonunit neutral scaling, restricted lighting or independent alpha requires geometry/material lowering that this stage does not perform.");
            }
        }
    }

    /// <summary>Rejects candidate scalar, unlit and binding domains that the unchanged strict graph builder cannot consume.</summary>
    /// <param name="document">The original image/sampler domain.</param>
    /// <param name="material">The source-free ordinary candidate.</param>
    /// <param name="index">The original material index.</param>
    /// <param name="rows">All material evidence.</param>
    /// <param name="limitations">Blocking material evidence.</param>
    /// <param name="cancellationToken">Cancellation observed for each binding.</param>
    private static void ValidateOrdinary(ModelDocument document, SceneMaterial material, int index,
        List<ModelFidelityRow> rows, List<ModelFidelityRow> limitations, CancellationToken cancellationToken)
    {
        if (material.LightingModel is not (SceneLightingModel.Lambert or SceneLightingModel.MetallicRoughness))
        {
            Block(rows, limitations, index, "material/lighting-domain", "material.lighting-unlowered",
                "An ordinary material still names an unlowered lighting model; only source-declared Phong/Blinn-Phong projection is available here.");
        }
#pragma warning disable S1244 // Only the exact glTF default can be omitted without losing the authored scalar.
        if (material.ClearcoatNormalTexture is null && !material.ClearcoatNormalScale.Equals(1f))
        {
            Block(rows, limitations, index, "material/clearcoat-normal-scale",
                "material.clearcoat-normal-scale-unbound",
                "glTF cannot retain a nondefault clearcoat normal scale without its normal texture; the value is not discarded.");
        }
#pragma warning restore S1244
        if (material.Unlit && (material.HasLightingMaps || material.EmissiveFactor != Vector3.Zero ||
                               material.EmissiveStrength != 1 ||
                               material.SpecularColorFactor != Vector3.One || material.IndexOfRefraction != 1.5f ||
                               material.TransmissionFactor != 0 || material.HasClearcoat))
        {
            Block(rows, limitations, index, "material/unlit-inputs", "material.unlit-folding-unavailable",
                "The unlit material retains lighting maps, emission, specular color or nondefault IOR. Required folding is unavailable; these inputs cannot be discarded.");
        }

        if (!Unit(material.BaseColor.X) || !Unit(material.BaseColor.Y) || !Unit(material.BaseColor.Z) ||
            !Unit(material.BaseColor.W) ||
            !Unit(material.AlphaCutoff) || !Enum.IsDefined(material.AlphaMode) || !Unit(material.MetallicFactor) ||
            !Unit(material.RoughnessFactor) ||
            !Unit(material.ClearcoatFactor) || !Unit(material.ClearcoatRoughnessFactor) ||
            !float.IsFinite(material.ClearcoatNormalScale) ||
            !Unit(material.SpecularFactor) || !Unit(material.TransmissionFactor) || !Unit(material.OcclusionStrength) ||
            !Unit(material.EmissiveFactor.X) ||
            !Unit(material.EmissiveFactor.Y) || !Unit(material.EmissiveFactor.Z) ||
            !float.IsFinite(material.NormalScale) ||
            !Nonnegative(material.SpecularColorFactor.X) || !Nonnegative(material.SpecularColorFactor.Y) ||
            !Nonnegative(material.SpecularColorFactor.Z) || !Nonnegative(material.EmissiveStrength) ||
            !float.IsFinite(material.IndexOfRefraction) ||
            (material.IndexOfRefraction != 0 && material.IndexOfRefraction < 1))
        {
            Block(rows, limitations, index, "material/scalar-domain", "material.scalar-domain-unavailable",
                "The candidate contains factors outside the strict ordinary material domain; no clipping or replacement default is admitted.");
        }

        foreach (var (key, binding) in Bindings(material))
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (binding is not { } value)
            {
                continue;
            }

            if (value.ImageIndex < 0 || value.ImageIndex >= document.Images.Count || value.SamplerIndex < 0 ||
                value.SamplerIndex >= document.Samplers.Count || value.TextureCoordinateSet < 0 ||
                value.EffectiveTextureCoordinateSet < 0)
            {
                Block(rows, limitations, index, "material/bindings/" + key, "material.binding-outside-source",
                    "The ordinary texture binding addresses an image, sampler or coordinate domain outside the declared source.");
                continue;
            }

            if (value.Transform is { } transform)
            {
                _ = transform.ToMatrix();
            }

            // The scalar specular map reads alpha, which has no RGB transfer function.
            if (key == "specular")
            {
                continue;
            }

            if (document.Images[value.ImageIndex].Source is not { } image)
            {
                continue;
            }

            var expected = key is "base-color" or "specular-color" or "emissive"
                ? SceneColorSpace.Srgb
                : SceneColorSpace.Linear;
            if (image.Descriptor.ColorSpace == SceneColorSpace.Unknown)
            {
                Add(rows, index, "material/transfer/" + key, ModelFidelityOutcome.Degraded,
                    "material.texture-transfer-unknown",
                    "The source texture transfer is unknown. Output uses the ordinary " +
                    expected + " interpretation of this binding; equivalence is not established.");
            }
            else if (image.Descriptor.ColorSpace != expected)
            {
                Block(rows, limitations, index, "material/transfer/" + key, "material.texture-transfer-unimplemented",
                    "The declared source texture transfer differs from the ordinary " + expected +
                    " interpretation. This occurrence needs a separately prepared transfer conversion before export.");
            }
        }
    }

    /// <summary>Copies every ordinary material field and independently remaps its map bindings.</summary>
    /// <param name="source">The ordinary candidate; source form, render state and extras are deliberately excluded.</param>
    /// <param name="remap">Optional source-to-output binding mapping; null retains the source-domain bindings for planning.</param>
    /// <param name="alphaMode">The admitted alpha mode.</param>
    /// <param name="alphaCutoff">The admitted mask threshold.</param>
    /// <param name="doubleSided">The admitted face-visibility setting.</param>
    /// <param name="roughness">The admitted roughness, including explicit gloss conversion.</param>
    /// <param name="preparedNormalImageIndex">
    ///     Optional prepared normal image, also used by a packed specular companion or a
    ///     binding sharing its original image.
    /// </param>
    /// <param name="cancellationToken">Cancellation observed before and between remapping calls.</param>
    /// <param name="baseOverride">Optional already prepared base fields for the explicit alpha fallback.</param>
    /// <param name="packSpecular">
    ///     Whether the separately sampled specular channel was copied into the prepared normal image's
    ///     alpha.
    /// </param>
    /// <param name="omittedImages">Unresolved source images whose bindings the planned material omits, or null.</param>
    /// <param name="preparedScalarImageIndex">Optional scalar output whose original sampler and UV operation are retained.</param>
    /// <param name="phongSpecularColor">Optional approximate HDR F0 color; its scalar weight is one.</param>
    /// <returns>A new source-free material with all standard channels retained except explicitly omitted bindings.</returns>
    /// <exception cref="OperationCanceledException">Cancellation is requested.</exception>
    private static SceneMaterial Clone(SceneMaterial source, Func<SceneTextureBinding, SceneTextureBinding>? remap,
        SceneAlphaMode alphaMode, float alphaCutoff, bool doubleSided, float roughness, int? preparedNormalImageIndex,
        (Vector4 Color, SceneTextureBinding? Texture)? baseOverride, CancellationToken cancellationToken,
        bool packSpecular = false, IReadOnlySet<int>? omittedImages = null, int? preparedScalarImageIndex = null,
        Vector3? phongSpecularColor = null)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var normal = Map(source.NormalTexture, remap, cancellationToken, omittedImages);
        var specular = Map(source.SpecularTexture, remap, cancellationToken, omittedImages);
        if (preparedNormalImageIndex is { } prepared && normal is { } mappedNormal)
        {
            normal = mappedNormal with { ImageIndex = prepared };
            if ((packSpecular || source.SpecularTexture?.ImageIndex == source.NormalTexture?.ImageIndex) &&
                specular is { } mappedSpecular)
            {
                specular = mappedSpecular with { ImageIndex = prepared };
            }
        }

        if (preparedScalarImageIndex is { } scalar && specular is { } mappedScalar)
        {
            specular = mappedScalar with { ImageIndex = scalar };
        }

        var result = new SceneMaterial(source.Name, baseOverride?.Color ?? source.BaseColor,
            baseOverride is { } replacement
                ? replacement.Texture
                : Map(source.Texture, remap, cancellationToken, omittedImages),
            alphaMode, alphaCutoff, doubleSided, source.Unlit)
        {
            LightingModel = source.LightingModel,
            NormalTexture = normal, NormalScale = source.NormalScale,
            MetallicRoughnessTexture = Map(source.MetallicRoughnessTexture, remap, cancellationToken, omittedImages),
            MetallicFactor = source.MetallicFactor, RoughnessFactor = roughness,
            IndexOfRefraction = source.IndexOfRefraction,
            TransmissionFactor = source.TransmissionFactor,
            TransmissionTexture = Map(source.TransmissionTexture, remap, cancellationToken, omittedImages),
            ClearcoatFactor = source.ClearcoatFactor,
            ClearcoatRoughnessFactor = source.ClearcoatRoughnessFactor,
            ClearcoatNormalScale = source.ClearcoatNormalScale,
            ClearcoatTexture = Map(source.ClearcoatTexture, remap, cancellationToken, omittedImages),
            ClearcoatRoughnessTexture = Map(source.ClearcoatRoughnessTexture, remap, cancellationToken, omittedImages),
            ClearcoatNormalTexture = Map(source.ClearcoatNormalTexture, remap, cancellationToken, omittedImages),
            SpecularTexture = specular,
            SpecularFactor = phongSpecularColor is not null ? 1 : source.SpecularFactor,
            SpecularColorTexture = Map(source.SpecularColorTexture, remap, cancellationToken, omittedImages),
            SpecularColorFactor = phongSpecularColor ?? source.SpecularColorFactor,
            OcclusionTexture = Map(source.OcclusionTexture, remap, cancellationToken, omittedImages),
            OcclusionStrength = source.OcclusionStrength,
            EmissiveTexture = Map(source.EmissiveTexture, remap, cancellationToken, omittedImages),
            EmissiveFactor = source.EmissiveFactor,
            EmissiveStrength = source.EmissiveStrength
        };
        cancellationToken.ThrowIfCancellationRequested();
        return result;
    }

    /// <summary>Remaps one present binding without conflating its sampler or UV domain with another map.</summary>
    /// <param name="binding">The optional original binding.</param>
    /// <param name="remap">Optional output-domain mapping.</param>
    /// <param name="cancellationToken">Cancellation observed before invoking caller code.</param>
    /// <param name="omittedImages">Unresolved source images whose bindings are omitted, or null.</param>
    /// <returns>The mapped binding, the unchanged planning identity, or null for an omitted image.</returns>
    /// <exception cref="OperationCanceledException">Cancellation is requested.</exception>
    private static SceneTextureBinding? Map(SceneTextureBinding? binding,
        Func<SceneTextureBinding, SceneTextureBinding>? remap,
        CancellationToken cancellationToken, IReadOnlySet<int>? omittedImages = null)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (binding is { } omitted && omittedImages?.Contains(omitted.ImageIndex) == true)
        {
            return null;
        }

        return binding is { } value && remap is not null ? remap(value) : binding;
    }

    /// <summary>Creates explicitly disabled blend algebra for testing a missing-declaration output assumption.</summary>
    /// <returns>Disabled replacement equations; no source default is inferred.</returns>
    private static SceneBlendState DisabledBlend()
    {
        var equation = new SceneBlendEquation(SceneBlendTerm.One, SceneBlendTerm.Zero);
        return new SceneBlendState(equation, equation, false);
    }

    /// <summary>Creates an explicitly disabled alpha test for testing a missing-declaration output assumption.</summary>
    /// <returns>A disabled test retaining a harmless finite threshold.</returns>
    private static SceneAlphaTest DisabledAlphaTest()
    {
        return new SceneAlphaTest(SceneCompareFunction.Always, 0, enabled: false);
    }

    /// <summary>Checks a finite ordinary factor's normalized domain.</summary>
    /// <param name="value">The scalar to validate.</param>
    /// <returns>Whether the value is finite and between zero and one.</returns>
    private static bool Unit(float value)
    {
        return float.IsFinite(value) && value is >= 0 and <= 1;
    }

    /// <summary>Checks a finite nonnegative HDR-capable factor.</summary>
    /// <param name="value">The scalar to validate.</param>
    /// <returns>Whether the value is finite and nonnegative.</returns>
    private static bool Nonnegative(float value)
    {
        return float.IsFinite(value) && value >= 0;
    }

    /// <summary>Adds one admitted or degraded decision with a stable material identity.</summary>
    /// <param name="rows">The destination list.</param>
    /// <param name="index">The original material index.</param>
    /// <param name="feature">The stable feature key within that material.</param>
    /// <param name="outcome">The established handling classification.</param>
    /// <param name="reason">The invariant reason code.</param>
    /// <param name="description">The concrete behavior and its limits.</param>
    private static void Add(List<ModelFidelityRow> rows, int index, string feature, ModelFidelityOutcome? outcome,
        string reason, string description)
    {
        rows.Add(new ModelFidelityRow(new SceneElementRef(SceneElementKind.Material, index), feature, outcome, reason,
            description));
    }

    /// <summary>Adds one blocking limitation to both the report and the executable-admission list.</summary>
    /// <param name="rows">All feature evidence.</param>
    /// <param name="limitations">Blocking feature evidence.</param>
    /// <param name="index">The original material index.</param>
    /// <param name="feature">The stable feature key.</param>
    /// <param name="reason">The invariant unsupported reason.</param>
    /// <param name="description">The concrete missing conversion.</param>
    private static void Block(List<ModelFidelityRow> rows, List<ModelFidelityRow> limitations, int index,
        string feature, string reason, string description)
    {
        var row = new ModelFidelityRow(new SceneElementRef(SceneElementKind.Material, index), feature,
            ModelFidelityOutcome.Degraded, reason, description);
        rows.Add(row);
        limitations.Add(row);
    }
}
