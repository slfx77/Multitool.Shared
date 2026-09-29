// SPDX-License-Identifier: 0BSD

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
        return PlanCore(source, materialIndex, false, cancellationToken);
    }

    /// <summary>Admits front-face conversion only for the writer that reverses the consuming primitive's triangle indices.</summary>
    /// <param name="source">The original document supplying material and resource domains.</param>
    /// <param name="materialIndex">The exact source material index.</param>
    /// <param name="cancellationToken">Cancels material planning.</param>
    /// <returns>A material plan whose clockwise admission requires coordinated geometry lowering.</returns>
    internal static ModelGltfMaterialPlan PlanForWriter(ModelDocument source, int materialIndex,
        CancellationToken cancellationToken = default)
    {
        return PlanCore(source, materialIndex, true, cancellationToken);
    }

    /// <summary>Plans the same material rules with an explicit caller promise of coordinated winding conversion.</summary>
    /// <param name="source">The original document.</param>
    /// <param name="materialIndex">The exact material index.</param>
    /// <param name="coordinateWinding">Whether the enclosing writer converts each consuming primitive's front-face winding.</param>
    /// <param name="cancellationToken">Cancels source traversal.</param>
    /// <returns>The candidate material and its supported or blocking feature evidence.</returns>
    /// <exception cref="NotSupportedException">The source material still requires reader preparation.</exception>
    private static ModelGltfMaterialPlan PlanCore(ModelDocument source, int materialIndex, bool coordinateWinding,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentOutOfRangeException.ThrowIfNegative(materialIndex);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(materialIndex, source.Materials.Count);
        cancellationToken.ThrowIfCancellationRequested();
        var original = source.Materials[materialIndex];
        if (original.Source?.RequiredPreparation is { } preparation)
            throw new NotSupportedException(FormattableString.Invariant(
                $"Material {materialIndex}: {preparation.Code}: {preparation.Reason}"));
        var summary = ModelGltfNormalCompanion.Derive(original, out var packedSpecularLayer, out var scalarChannel,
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

        Add(rows, materialIndex, "material/ordinary-fields", ModelFidelityOutcome.Exact, "material.fields-retained",
            "Ordinary factors and independent texture sampling identities are retained. This row covers field transport, not lighting, sampled pixels or complete source rendering.");
        if (summary is not null)
        {
            SourceIssues(original, summary, materialIndex, packedSpecularLayer, rows, limitations, cancellationToken);
            if (original.Source!.Glossiness is { } gloss)
            {
                if (gloss < 0)
                    Block(rows, limitations, materialIndex, "material/glossiness", "material.glossiness-negative",
                        "Negative source glossiness is outside the admitted sqrt(2/(g+2)) conversion domain.");
                else
                {
                    roughness = (float)Math.Sqrt(2d / (gloss + 2d));
                    if (original.Source.RoughnessFactor is { } authoredRoughness && authoredRoughness != roughness)
                        Block(rows, limitations, materialIndex, "material/glossiness",
                            "material.glossiness-roughness-conflict",
                            "Authored roughness and the glossiness-derived roughness differ; this stage cannot preserve both independent source declarations.");
                    else
                        Add(rows, materialIndex, "material/glossiness", ModelFidelityOutcome.Converted,
                            "material.glossiness-to-roughness",
                            "Nonnegative glossiness maps to Float32 roughness using sqrt(2/(g+2)). This scalar conversion does not establish equivalent specular lighting; the enclosing writer accounts for source lighting separately.");
                }
            }
        }

        var blendPlan = ModelGltfBlendPlan.TryCreate(original);
        Alpha(original, materialIndex, rows, limitations, blendPlan, ref alphaMode, ref alphaCutoff);
        Raster(original, materialIndex, rows, limitations, coordinateWinding, ref doubleSided);
        var portable = Clone(candidate, null, alphaMode, alphaCutoff, doubleSided, roughness, null, null,
            cancellationToken);
        ValidateOrdinary(source, portable, materialIndex, rows, limitations, cancellationToken);
        ModelGltfNormalMapPlan? normal = null;
        if (original.Source is not null && portable.NormalTexture is { } binding)
        {
            normal = ModelGltfNormalMaps.Plan(materialIndex, binding, original.NormalGreen,
                packedSpecularLayer is not null ? portable.SpecularTexture : null, scalarChannel, cancellationToken);
            rows.AddRange(normal.Fidelity);
            if (!normal.IsSupported)
                limitations.AddRange(normal.Fidelity.Where(row => row.Outcome == ModelFidelityOutcome.Degraded));
        }

        var fidelity = new ModelFidelityReport(rows, cancellationToken).Rows;
        cancellationToken.ThrowIfCancellationRequested();
        return new ModelGltfMaterialPlan(original, materialIndex, portable, normal, documentLighting, fidelity,
            limitations.AsReadOnly(), blendPlan);
    }

    /// <summary>Maps every admitted texture occurrence into the output graph and applies a separately prepared normal image.</summary>
    /// <param name="plan">The admitted material plan; unsupported plans cannot produce a fallback material.</param>
    /// <param name="remap">Maps each ordinary binding while retaining its intended independent sampling policy.</param>
    /// <param name="preparedNormalImageIndex">
    ///     The final output image for required normal pixel conversion, or null when none
    ///     is needed.
    /// </param>
    /// <param name="cancellationToken">Cancellation observed before and between binding remaps.</param>
    /// <returns>A new ordinary material without source form, render-state declarations or arbitrary extras.</returns>
    /// <exception cref="ArgumentNullException">The plan or remapping function is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The prepared image index is negative.</exception>
    /// <exception cref="ArgumentException">A prepared normal image was supplied to a material without a normal binding.</exception>
    /// <exception cref="NotSupportedException">Admission failed or required normal pixel preparation is missing.</exception>
    /// <exception cref="OperationCanceledException">Cancellation is requested; no partial material is returned.</exception>
    internal static SceneMaterial Apply(ModelGltfMaterialPlan plan,
        Func<SceneTextureBinding, SceneTextureBinding> remap,
        int? preparedNormalImageIndex = null, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentNullException.ThrowIfNull(remap);
        if (preparedNormalImageIndex < 0) throw new ArgumentOutOfRangeException(nameof(preparedNormalImageIndex));
        cancellationToken.ThrowIfCancellationRequested();
        if (!plan.IsSupported)
            throw new NotSupportedException(string.Join("; ",
                plan.Limitations.Select(row => row.FeatureId + ": " + row.Description)));
        if (preparedNormalImageIndex is not null && plan.PortableMaterial.NormalTexture is null)
            throw new ArgumentException("A prepared normal image requires a normal texture binding.",
                nameof(preparedNormalImageIndex));
        if (plan.NormalMapPlan?.RequiresPixelChanges == true && preparedNormalImageIndex is null)
            throw new NotSupportedException("The material requires prepared normal-map pixels before application.");
        var source = plan.PortableMaterial;
        return Clone(source, remap, source.AlphaMode, source.AlphaCutoff, source.DoubleSided,
            source.RoughnessFactor, preparedNormalImageIndex, null, cancellationToken,
            plan.NormalMapPlan?.Specular is not null);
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
            throw new ArgumentException("Final binding compaction requires an already lowered ordinary material.",
                nameof(source));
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
    /// <param name="original">The original material retaining exact source fields.</param>
    /// <param name="summary">The shared algebraic projection, which does not itself admit source rendering.</param>
    /// <param name="index">The source material identity.</param>
    /// <param name="packedSpecularLayer">
    ///     A single scalar layer whose declared channel is explicitly packed by normal-map
    ///     preparation.
    /// </param>
    /// <param name="rows">The accumulating evidence.</param>
    /// <param name="limitations">The accumulating blocking feature rows.</param>
    /// <param name="cancellationToken">Cancellation observed during bounded issue/layer traversal.</param>
    private static void SourceIssues(SceneMaterial original, SceneMaterialSummary summary, int index,
        int? packedSpecularLayer,
        List<ModelFidelityRow> rows, List<ModelFidelityRow> limitations, CancellationToken cancellationToken)
    {
        foreach (var group in summary.Issues.GroupBy(issue => issue.Feature, StringComparer.Ordinal))
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (group.Key is "render-state/alpha" or "normal-green" or "lighting-model" or "glossiness") continue;
            var description = string.Join(" ", group.Select(issue => issue.Description));
            if (group.Key == "ambient-color")
                Add(rows, index, "material/source/ambient-color", ModelFidelityOutcome.Degraded,
                    "material.ambient-unrepresented",
                    "The independent source ambient term has no ordinary PBR factor. Output uses the consuming viewer's lighting environment; the source ambient term is not reproduced.");
            else
                Block(rows, limitations, index, "material/source/" + group.Key, "material.source-lowering-unavailable",
                    description);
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
            if (blockedLayers.Contains(key)) continue;
            if (layerIndex == packedSpecularLayer)
                Add(rows, index, "material/source/" + key, ModelFidelityOutcome.Converted,
                    "material.scalar-channel-routed",
                    "This single specular layer retains its scalar multiplier and declared source channel. Normal-map companion preparation separately validates and packs that channel into output alpha before material application.");
            else if (repeatedRoles.Contains(original.Layers[layerIndex].Role) ||
                     (blockedBase && original.Layers[layerIndex].Role == SceneTextureLayerRole.BaseColor))
                Block(rows, limitations, index, "material/source/" + key, "material.layer-stack-unavailable",
                    "This occurrence belongs to a source layer stack whose combined binding and pixels are not yet lowered; an isolated role projection is not an output representation.");
            else
                Add(rows, index, "material/source/" + key, ModelFidelityOutcome.Converted, "material.layer-projected",
                    "This single role's declared sampled-channel multiplication projects to its ordinary texture binding and factors. No pixels are baked; image transfer and full shading evidence remain separate.");
        }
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
                Block(rows, limitations, index, "material/alpha", "material.transmission-unimplemented",
                    "Legacy additive output requires the approved transmission path; no brightness-to-alpha fallback is selected by this stage.");
            else
                Add(rows, index, "material/alpha", ModelFidelityOutcome.Exact, "material.ordinary-alpha-retained",
                    "The existing ordinary alpha mode and cutoff are retained without interpreting missing source render state.");
            return;
        }

        var state = source.RenderState;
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
                Add(rows, index, "render-state/alpha-declarations", ModelFidelityOutcome.Degraded,
                    "material.alpha-undeclared",
                    "Blend state is undeclared; disabled blending is an explicit output assumption, not a verified engine default.");
        }
        else if (alpha.Mode is { } candidate && candidate != SceneAlphaMode.Additive && alpha.IsExact)
        {
            mode = candidate;
            if (alpha.Cutoff is { } threshold) cutoff = threshold;
            Add(rows, index, "material/alpha", ModelFidelityOutcome.Exact, "material.alpha-algebra-retained",
                alpha.Reason +
                " Exactness is limited to the summary's normalized alpha algebra, not complete GPU rendering.");
        }
        else if (!complete && !alpha.RequiresConversion && alpha.Mode is { } incomplete &&
                 incomplete != SceneAlphaMode.Additive)
        {
            // Missing declarations alone may select an explicit degraded assumption; unsupported declared algebra may not.
            var completed =
                new SceneRenderState(state?.Blend ?? DisabledBlend(), state?.AlphaTest ?? DisabledAlphaTest());
            if (SceneMaterialAlphaSummary.Derive(completed).IsExact)
            {
                mode = incomplete;
                if (alpha.Cutoff is { } threshold) cutoff = threshold;
                Add(rows, index, "material/alpha", ModelFidelityOutcome.Degraded, "material.alpha-undeclared",
                    alpha.Reason + " The output assumes missing blend/test declarations are disabled.");
            }
            else
                Block(rows, limitations, index, "material/alpha", "material.alpha-lowering-unavailable", alpha.Reason);
        }
        else
            Block(rows, limitations, index, "material/alpha",
                alpha.Mode == SceneAlphaMode.Additive
                    ? "material.transmission-unimplemented"
                    : "material.alpha-lowering-unavailable",
                alpha.Reason +
                " Required alpha/transmission image or geometry lowering is not implemented by this stage.");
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
    /// <param name="doubleSided">The admitted ordinary face-visibility setting.</param>
    private static void Raster(SceneMaterial source, int index, List<ModelFidelityRow> rows,
        List<ModelFidelityRow> limitations, bool coordinateWinding, ref bool doubleSided)
    {
        if (source.RenderState is not { } state) return;
        if (state.Depth is not null)
            Add(rows, index, "render-state/depth", ModelFidelityOutcome.Degraded, "material.depth-unrepresented",
                "glTF has no per-material source depth comparison, write or bias controls. Output uses viewer depth behavior without a geometric decal offset.");
        if (state.Stencil?.Test is not null)
            Add(rows, index, "render-state/stencil-test", ModelFidelityOutcome.Degraded,
                "material.stencil-unrepresented",
                "Source stencil testing, masks and updates are not executed. The material draws with the viewer's ordinary behavior and no source stencil restriction.");
        if (state.DrawOrder is not null)
            Add(rows, index, "render-state/draw-order", ModelFidelityOutcome.Degraded,
                "material.draw-order-unrepresented",
                "Source priority and sorting are not represented; the output viewer chooses ordering for ordinary materials.");
        if (state.ViewAngleOpacity is not null)
            Add(rows, index, "render-state/view-angle-opacity", ModelFidelityOutcome.Degraded,
                "material.view-angle-unrepresented",
                "The source view-angle opacity ramp is not evaluated; output opacity is the ordinary material/texture/vertex alpha without that multiplier.");
        if (state.Cull is { } cull)
        {
            if (cull is SceneCullMode.Front or SceneCullMode.FrontAndBack)
                Block(rows, limitations, index, "render-state/cull", "material.cull-lowering-unavailable",
                    "Front-face or all-face rejection requires explicit geometry/visibility lowering; ordinary back-face culling is not a substitute.");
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
                Block(rows, limitations, index, "render-state/front-face", "material.winding-lowering-unavailable",
                    "Clockwise source front faces require coordinated geometry and normal handling; this stage does not reverse them.");
            else if (winding == SceneFaceWinding.Clockwise)
                Add(rows, index, "render-state/front-face", ModelFidelityOutcome.Converted,
                    "material.front-face-index-reversal",
                    "The enclosing GLB writer reverses each consuming primitive's triangle indices to counterclockwise fronts. Authored shading channels stay unchanged; flat normals derive from the reversed faces. Coordinate parents remain independent.");
            else
                Add(rows, index, "render-state/front-face", ModelFidelityOutcome.Exact, "material.front-face-retained",
                    "The source counterclockwise front-face declaration agrees with glTF; document transform handling remains separate.");
        }

        if (state.Stencil is { } stencil)
        {
            var expectedDoubleSided = stencil.DrawMode == SceneStencilDrawMode.Both;
            if (stencil.DrawMode == SceneStencilDrawMode.Clockwise)
                Block(rows, limitations, index, "render-state/stencil-orientation",
                    "material.stencil-winding-unavailable",
                    "Clockwise-only stencil draw orientation requires explicit winding conversion, which is not implemented here.");
            else if (stencil.DrawMode == SceneStencilDrawMode.CounterClockwise &&
                     state.FrontFace == SceneFaceWinding.Clockwise)
                Block(rows, limitations, index, "render-state/stencil-orientation", "material.orientation-conflict",
                    "Counterclockwise-only stencil draw orientation conflicts with reversing clockwise material fronts. The independent projected-face restriction is not lowered.");
            else if (state.Cull is not null && doubleSided != expectedDoubleSided)
                Block(rows, limitations, index, "render-state/stencil-orientation", "material.orientation-conflict",
                    "The separate cull and stencil draw-orientation declarations do not project to one doubleSided choice.");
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
                Add(rows, index, "render-state/vertex-color-use", ModelFidelityOutcome.Converted,
                    "material.vertex-color-base-modulation",
                    "Ordinary COLOR_0 modulates base RGB and alpha with unit scale. Source lighting and color-space shading discrepancies remain separately classified.");
            else
                Block(rows, limitations, index, "render-state/vertex-color-use",
                    "material.vertex-color-routing-unavailable",
                    "Ignoring/rerouting RGB, nonunit neutral scaling, restricted lighting or independent alpha requires geometry/material lowering that this stage does not perform.");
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
            Block(rows, limitations, index, "material/lighting-domain", "material.lighting-unlowered",
                "An ordinary material still names an unlowered lighting model; only source-declared Phong/Blinn-Phong projection is available here.");
        if (material.Unlit && (material.HasLightingMaps || material.EmissiveFactor != Vector3.Zero ||
                               material.EmissiveStrength != 1 ||
                               material.SpecularColorFactor != Vector3.One || material.IndexOfRefraction != 1.5f ||
                               material.TransmissionFactor != 0))
            Block(rows, limitations, index, "material/unlit-inputs", "material.unlit-folding-unavailable",
                "The unlit material retains lighting maps, emission, specular color or nondefault IOR. Required folding is unavailable; these inputs cannot be discarded.");
        if (!Unit(material.BaseColor.X) || !Unit(material.BaseColor.Y) || !Unit(material.BaseColor.Z) ||
            !Unit(material.BaseColor.W) ||
            !Unit(material.AlphaCutoff) || !Enum.IsDefined(material.AlphaMode) || !Unit(material.MetallicFactor) ||
            !Unit(material.RoughnessFactor) ||
            !Unit(material.SpecularFactor) || !Unit(material.TransmissionFactor) || !Unit(material.OcclusionStrength) ||
            !Unit(material.EmissiveFactor.X) ||
            !Unit(material.EmissiveFactor.Y) || !Unit(material.EmissiveFactor.Z) ||
            !float.IsFinite(material.NormalScale) ||
            !Nonnegative(material.SpecularColorFactor.X) || !Nonnegative(material.SpecularColorFactor.Y) ||
            !Nonnegative(material.SpecularColorFactor.Z) || !Nonnegative(material.EmissiveStrength) ||
            !float.IsFinite(material.IndexOfRefraction) ||
            (material.IndexOfRefraction != 0 && material.IndexOfRefraction < 1))
            Block(rows, limitations, index, "material/scalar-domain", "material.scalar-domain-unavailable",
                "The candidate contains factors outside the strict ordinary material domain; no clipping or replacement default is admitted.");
        (string Key, SceneTextureBinding? Binding)[] bindings =
        [
            ("base-color", material.Texture), ("normal", material.NormalTexture),
            ("metallic-roughness", material.MetallicRoughnessTexture),
            ("specular", material.SpecularTexture), ("specular-color", material.SpecularColorTexture),
            ("occlusion", material.OcclusionTexture), ("emissive", material.EmissiveTexture),
            ("transmission", material.TransmissionTexture)
        ];
        foreach (var (key, binding) in bindings)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (binding is not { } value) continue;
            if (value.ImageIndex < 0 || value.ImageIndex >= document.Images.Count || value.SamplerIndex < 0 ||
                value.SamplerIndex >= document.Samplers.Count || value.TextureCoordinateSet < 0 ||
                value.EffectiveTextureCoordinateSet < 0)
            {
                Block(rows, limitations, index, "material/bindings/" + key, "material.binding-outside-source",
                    "The ordinary texture binding addresses an image, sampler or coordinate domain outside the declared source.");
                continue;
            }

            if (value.Transform is { } transform) _ = transform.ToMatrix();
            // The scalar specular map reads alpha, which has no RGB transfer function.
            if (key == "specular") continue;
            if (document.Images[value.ImageIndex].Source is not { } image) continue;
            var expected = key is "base-color" or "specular-color" or "emissive"
                ? SceneColorSpace.Srgb
                : SceneColorSpace.Linear;
            if (image.Descriptor.ColorSpace == SceneColorSpace.Unknown)
                Add(rows, index, "material/transfer/" + key, ModelFidelityOutcome.Degraded,
                    "material.texture-transfer-unknown",
                    "The source texture transfer is unknown. Output uses the ordinary " +
                    expected + " interpretation of this binding; equivalence is not established.");
            else if (image.Descriptor.ColorSpace != expected)
                Block(rows, limitations, index, "material/transfer/" + key, "material.texture-transfer-unimplemented",
                    "The declared source texture transfer differs from the ordinary " + expected +
                    " interpretation. This occurrence needs a separately prepared transfer conversion before export.");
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
    /// <returns>A new source-free material with all standard channels retained.</returns>
    /// <exception cref="OperationCanceledException">Cancellation is requested.</exception>
    private static SceneMaterial Clone(SceneMaterial source, Func<SceneTextureBinding, SceneTextureBinding>? remap,
        SceneAlphaMode alphaMode, float alphaCutoff, bool doubleSided, float roughness, int? preparedNormalImageIndex,
        (Vector4 Color, SceneTextureBinding? Texture)? baseOverride, CancellationToken cancellationToken,
        bool packSpecular = false)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var normal = Map(source.NormalTexture, remap, cancellationToken);
        var specular = Map(source.SpecularTexture, remap, cancellationToken);
        if (preparedNormalImageIndex is { } prepared && normal is { } mappedNormal)
        {
            normal = mappedNormal with { ImageIndex = prepared };
            if ((packSpecular || source.SpecularTexture?.ImageIndex == source.NormalTexture?.ImageIndex) &&
                specular is { } mappedSpecular)
                specular = mappedSpecular with { ImageIndex = prepared };
        }

        var result = new SceneMaterial(source.Name, baseOverride?.Color ?? source.BaseColor,
            baseOverride is { } replacement ? replacement.Texture : Map(source.Texture, remap, cancellationToken),
            alphaMode, alphaCutoff, doubleSided, source.Unlit)
        {
            LightingModel = source.LightingModel,
            NormalTexture = normal, NormalScale = source.NormalScale,
            MetallicRoughnessTexture = Map(source.MetallicRoughnessTexture, remap, cancellationToken),
            MetallicFactor = source.MetallicFactor, RoughnessFactor = roughness,
            IndexOfRefraction = source.IndexOfRefraction,
            TransmissionFactor = source.TransmissionFactor,
            TransmissionTexture = Map(source.TransmissionTexture, remap, cancellationToken),
            SpecularTexture = specular, SpecularFactor = source.SpecularFactor,
            SpecularColorTexture = Map(source.SpecularColorTexture, remap, cancellationToken),
            SpecularColorFactor = source.SpecularColorFactor,
            OcclusionTexture = Map(source.OcclusionTexture, remap, cancellationToken),
            OcclusionStrength = source.OcclusionStrength,
            EmissiveTexture = Map(source.EmissiveTexture, remap, cancellationToken),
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
    /// <returns>The mapped binding or the unchanged planning identity.</returns>
    /// <exception cref="OperationCanceledException">Cancellation is requested.</exception>
    private static SceneTextureBinding? Map(SceneTextureBinding? binding,
        Func<SceneTextureBinding, SceneTextureBinding>? remap,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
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
