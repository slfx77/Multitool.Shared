// SPDX-License-Identifier: 0BSD

using System.Collections.ObjectModel;
using System.Globalization;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Blender.Package;
using static Slfx77.Multitool.Media.Blender.BlendAdmissionRows;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>Classifies material slots and render-state behavior and retains their source-bound blend recipes.</summary>
internal static class BlendMaterialFidelity
{
    /// <summary>Appends material, render-state and texture-binding rows and plans supported framebuffer blend graphs.</summary>
    /// <returns>One nullable blend recipe per source material, preserving material indices.</returns>
    internal static ReadOnlyCollection<BlendMaterialRecipe?> AddMaterialRows(ModelDocument document,
        ModelConvertOptions options,
        ReadOnlyCollection<BlenderPackageImagePacking> packing, List<ModelFidelityRow> rows,
        CancellationToken cancellationToken)
    {
        var recipes = new BlendMaterialRecipe?[document.Materials.Count];
        for (var index = 0; index < document.Materials.Count; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var material = document.Materials[index];
            BlendSnormImageAdmission.RequireNormalLayers(document, material, packing);
            var target = new SceneElementRef(SceneElementKind.Material, index);
            rows.Add(Row(target, "sourceCarrier", ModelFidelityOutcome.Metadata, BlendReasonCodes.MaterialSourceCarrier,
                "The original material and its image/sampler mappings remain in the immutable document snapshot at their original indices. Native material owners use fake users, including unused resources; no triangle binding is invented."));
            if (BlendTransmission.IsDeclared(material))
            {
                var limitation = BlendTransmission.Limitation(material);
                rows.Add(Row(target, "transmission",
                    limitation is null ? ModelFidelityOutcome.Converted : ModelFidelityOutcome.Degraded,
                    limitation is null
                        ? BlendReasonCodes.OrdinaryTransmission
                        : BlendReasonCodes.OrdinaryTransmissionUnsupported,
                    limitation ??
                    "Ordinary transmission factor times the optional linear-red texture feeds Principled Transmission Weight. This is independent of source framebuffer blend algebra; complete rendered parity remains unverified."));
            }

            if (material.Source is { } source)
            {
                rows.Add(Row(target, "source", ModelFidelityOutcome.Metadata, BlendReasonCodes.MaterialSource,
                    F(
                        $"Source values and {source.Layers.Count} layers of '{Clip(material.Name)}' carried verbatim as mt_material_source.")));
            }

            if (BlendClearcoat.IsDeclared(material))
            {
                var limitation = BlendClearcoat.Limitation(material);
                rows.Add(Row(target, "clearcoat",
                    limitation is null ? ModelFidelityOutcome.Converted : ModelFidelityOutcome.Degraded,
                    limitation is null ? BlendReasonCodes.Clearcoat : BlendReasonCodes.ClearcoatUnsupported,
                    limitation ??
                    "Independent linear-red coat weight, linear-green roughness and tangent-space normal feed Principled Coat with IOR 1.5 and white tint. An absent coat map uses the surface normal, independently of the base normal map. This is a material conversion; complete rendered parity remains unverified."));
                if (limitation is null && material.Source is null)
                {
                    var coatRoute = BlendPremultipliedTexels.Route(material);
                    AddSlotRow(target, "textures/clearcoat", material.ClearcoatTexture,
                        "Coat Weight (linear red times factor)", document, packing, coatRoute, rows);
                    AddSlotRow(target, "textures/clearcoatRoughness", material.ClearcoatRoughnessTexture,
                        "Coat Roughness (linear green times factor)", document, packing, coatRoute, rows);
                    AddSlotRow(target, "textures/clearcoatNormal", material.ClearcoatNormalTexture,
                        "Coat Normal (independent tangent space)", document, packing, coatRoute, rows);
                }
            }

            if (material.Unlit)
            {
                rows.Add(Row(target, "shading", ModelFidelityOutcome.Exact, BlendReasonCodes.ShadingUnlit,
                    "Unlit surface: emission-only graph with no lighting response."));
            }

            var state = material.RenderState;
            if (state?.Blend is { } blend)
            {
                recipes[index] = AddBlendRow(target, blend, !(material.Source?.Unlit ?? material.Unlit), rows);
                AddBlendLightingRow(target, material, recipes[index], blend, rows);
                if (BlendSubtractive.Limitation(material) is not null)
                {
                    rows.Add(AlphaModeRow(target, material));
                }
            }
            else
            {
                rows.Add(AlphaModeRow(target, material));
            }

            if (state?.AlphaTest is { } test)
            {
                rows.Add(test.Enabled
                    ? Row(target, "renderState/alphaTest", ModelFidelityOutcome.Exact,
                        BlendReasonCodes.AlphaTestCompare,
                        F(
                            $"Alpha {test.Compare} {test.Reference:R}{(test.RawReference is { } raw ? " (raw " + raw.ToString(CultureInfo.InvariantCulture) + ")" : "")} as a Math compare on the undivided reference into a transparent branch."))
                    : Row(target, "renderState/alphaTest", ModelFidelityOutcome.Exact,
                        BlendReasonCodes.AlphaTestDisabled,
                        "The declared alpha test is disabled; its parameters stay in mt_render_state."));
            }

            if (state?.Depth is { } depth)
            {
                rows.Add(DepthRow(target, depth, options.Scale));
            }

            if (state?.ViewDepthOffset is not null)
            {
                rows.Add(Row(target, "renderState/viewDepthOffset", ModelFidelityOutcome.Degraded,
                    BlendReasonCodes.ViewDepthOffsetUnrepresented,
                    "The affine perspective-distance and normalized orthographic test-depth adjustments have no Blender rendering equivalent. Their exact values remain in mt_render_state; no geometry offset substitutes for them."));
            }

            if (state?.DrawOrder is { } order)
            {
                rows.Add(Row(target, "renderState/drawOrder", ModelFidelityOutcome.Metadata, BlendReasonCodes.DrawOrder,
                    F($"Priority {order.Priority}, sort {order.Sort} kept as mt_draw_order.")));
            }

            if (state?.Stencil is { } stencil)
            {
                rows.Add(state.Cull is { } explicitCull
                    ? Row(target, "renderState/stencil/drawMode", ModelFidelityOutcome.Metadata,
                        BlendReasonCodes.StencilDrawModeOverridden,
                        F(
                            $"Stencil draw mode {stencil.DrawMode} is retained in mt_render_state; explicit cull mode {explicitCull} takes precedence for drawn orientation."))
                    : Row(target, "renderState/stencil/drawMode", ModelFidelityOutcome.Converted,
                        BlendReasonCodes.StencilDrawMode,
                        F(
                            $"Draw mode {stencil.DrawMode} becomes backface culling {(stencil.DrawMode == SceneStencilDrawMode.Both ? "off" : "on with the winding it selects")}. Reflection handling is classified separately for each instance.")));
                if (stencil.Test is { } stencilTest)
                {
                    rows.Add(stencilTest.Enabled
                        ? Row(target, "renderState/stencil/test", ModelFidelityOutcome.Degraded,
                            BlendReasonCodes.StencilTest,
                            F(
                                $"Stencil {stencilTest.Compare} reference {stencilTest.Reference} has no Blender representation; kept in mt_render_state."))
                        : Row(target, "renderState/stencil/test", ModelFidelityOutcome.Exact,
                            BlendReasonCodes.StencilTestDisabled,
                            "The declared stencil test is disabled; its parameters stay in mt_render_state."));
                }
            }

            if (state?.Cull is { } cull)
            {
                rows.Add(CullRow(target, cull, state.FrontFace, document.ReflectedFaces is not null));
            }

            if (state?.VertexColorUse is { } use)
            {
                rows.Add(Row(target, "renderState/vertexColorUse", ModelFidelityOutcome.Exact,
                    BlendReasonCodes.VertexColorSource,
                    F(
                        $"Vertex RGB to {use.Source} with lighting {use.Lighting}, neutral scale ({use.NeutralScale.X:R}, {use.NeutralScale.Y:R}, {use.NeutralScale.Z:R}, {use.NeutralScale.W:R}), alpha {(use.UseAlphaForOpacity ? "affects" : "does not affect")} opacity, through an attribute node.")));
            }

            if (state?.ViewAngleOpacity is { } ramp)
            {
                rows.Add(ramp.Enabled
                    ? Row(target, "renderState/viewAngleOpacity", ModelFidelityOutcome.Exact,
                        BlendReasonCodes.ViewAngleLayerWeight,
                        F(
                            $"Opacity ramp {ramp.StartOpacity:R} at cos {ramp.StartCosine:R} to {ramp.StopOpacity:R} at cos {ramp.StopCosine:R}{(ramp.AbsoluteDot ? " (absolute dot)" : "")} through a Layer Weight node."))
                    : Row(target, "renderState/viewAngleOpacity", ModelFidelityOutcome.Exact,
                        BlendReasonCodes.ViewAngleDisabled,
                        "The declared view-angle ramp is disabled; its parameters stay in mt_render_state."));
            }

            BlendDeclaredRasterRows.Add(target, material, rows);
            var alphaRoute = BlendPremultipliedTexels.Route(material);
            if (material.Source is { } layered)
            {
                for (var layer = 0; layer < layered.Layers.Count; layer++)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    var occurrence = layered.Layers[layer];
                    var (outcome, reason, text) = ClassifyLayer(occurrence.Role);
                    var image = document.Images[occurrence.Binding.ImageIndex];
                    var imagePacking = packing[occurrence.Binding.ImageIndex];
                    var alpha = BlendPremultipliedTexels.Describe(image, imagePacking, alphaRoute,
                        false, true);
                    rows.Add(Row(target, F($"layers/{layer}"), outcome, reason,
                        F(
                            $"{occurrence.Role} layer on image {occurrence.Binding.ImageIndex}, sampler {occurrence.Binding.SamplerIndex}, UV set {occurrence.Binding.EffectiveTextureCoordinateSet}: {text}{alpha}")));
                    if (occurrence.Binding.Transform is { } transform)
                    {
                        rows.Add(Row(target, F($"layers/{layer}/transform"), ModelFidelityOutcome.Exact,
                            BlendReasonCodes.UvTransformMapping,
                            F(
                                $"Offset ({transform.Offset.X:R}, {transform.Offset.Y:R}), scale ({transform.Scale.X:R}, {transform.Scale.Y:R}), rotation {transform.Rotation:R} rad through a Mapping node.")));
                    }
                }
            }
            else
            {
                AddSlotRow(target, BlendPremultipliedTexels.BaseColorSlot, material.Texture, "Base Color", document,
                    packing, alphaRoute, rows);
                AddSlotRow(target, "textures/normal", material.NormalTexture, "Normal", document, packing, alphaRoute,
                    rows);
                AddSlotRow(target, "textures/metallicRoughness", material.MetallicRoughnessTexture,
                    "Metallic and Roughness", document, packing, alphaRoute, rows);
                AddSlotRow(target, "textures/specular", material.SpecularTexture, "Specular IOR Level", document,
                    packing, alphaRoute, rows);
                AddSlotRow(target, "textures/specularColor", material.SpecularColorTexture, "Specular Tint", document,
                    packing, alphaRoute, rows);
                AddSlotRow(target, "textures/occlusion", material.OcclusionTexture, "ambient occlusion multiply",
                    document, packing, alphaRoute, rows);
                AddSlotRow(target, "textures/emissive", material.EmissiveTexture, "Emission Color", document, packing,
                    alphaRoute, rows);
                if (BlendTransmission.Limitation(material) is null)
                {
                    AddSlotRow(target, "textures/transmission", material.TransmissionTexture,
                        "Transmission Weight (linear red times factor)", document, packing, alphaRoute, rows);
                }
            }
        }

        return Array.AsReadOnly(recipes);
    }

    /// <summary>Reports how a lit surface's render-state blend keeps or loses its lighting.</summary>
    /// <remarks>
    ///     Mirrors <c>_display_blend_closure</c> in <c>Python/import_model.py</c>: a lit surface draws the display
    ///     recipe's lit curve when it has one, tabulated or the generic linear curve (a Degraded row with the curve's lit
    ///     bound;
    ///     the exact replace curve needs no row), and otherwise the unlit color through the display fit. That loses lighting
    ///     unless the source term is identically zero, and a transmission reading the source color takes it from the unlit
    ///     color.
    /// </remarks>
    private static void AddBlendLightingRow(SceneElementRef target, SceneMaterial material, BlendMaterialRecipe? recipe,
        SceneBlendState blend, List<ModelFidelityRow> rows)
    {
        if (recipe?.Display is not { } display)
        {
            return;
        }

        if (material.Source?.Unlit ?? material.Unlit)
        {
            return;
        }

        if (display.Lit is { } lit)
        {
            if (lit.Bound != 0)
            {
                rows.Add(Row(target, "renderState/blend/lighting", ModelFidelityOutcome.Degraded,
                    BlendReasonCodes.BlendDisplayLit,
                    BlendDisplayText.LitRow(lit, blend.ColorEquation.Clamp), BlendFidelityBounds.Color(lit.Bound)));
            }

            return;
        }

        var color = recipe.Emission.Take(3).ToArray();
        var sourceTermVanishes = color.All(static term => term == BlendGraphTerm.Zero);
        var transmissionReadsSource = recipe.Transmission.Take(3).Any(BlendDisplayApproximation.ReadsSourceColor);
        if (sourceTermVanishes && !transmissionReadsSource)
        {
            return;
        }

        rows.Add(Row(target, "renderState/blend/lighting", ModelFidelityOutcome.Degraded,
            BlendReasonCodes.BlendLitFallback,
            sourceTermVanishes
                ? "The transmission term reads the source color, which the importer takes from the unlit color; the lit response does not tint the destination."
                : transmissionReadsSource
                    ? "The transmission term reads the source color, which Blender cannot read from the lit closure, so no lit route exists; the importer draws the unlit color through the display fit and lighting is lost for this blend."
                    : F(
                        $"The source term is not the lit color times one factor of the source alpha for R, G and B within [0, {BlendDisplayConstants.LitFactorMaximum:R}] beside a transmission of the source alpha alone, the same for R, G and B, within [0, {BlendDisplayConstants.LinearLitTransmissionMaximum:R}] (the lit route's form), so no lit route exists; the importer draws the unlit color through the display fit and lighting is lost for this blend.")));
    }

    /// <summary>Whether a lit surface under a compiled render-state blend is drawn through the lit closure.</summary>
    /// <remarks>
    ///     Mirrors <c>_display_blend_closure</c> in <c>Python/import_model.py</c>: an equation with a lit curve
    ///     (tabulated: over, SRC_ALPHA/ONE, ONE/ONE, replace; or the generic linear curve of any other lit-scaled equation)
    ///     reaches the lit closure, scaled by m(As), which a lit curve never makes identically zero; every other one draws the
    ///     unlit color, so no lit response (specular included) reaches the output. The importer's specular-color animation
    ///     gate (<c>_specular_reaches_output</c>) refuses exactly where this is false: it asks the display record for a lit
    ///     curve (<c>_display_blend_route</c>), never the uniform-source-scale rule of the portable route.
    /// </remarks>
    /// <param name="recipe">A compiled recipe.</param>
    /// <returns>True when the lit closure is drawn.</returns>
    internal static bool DrawsLitClosure(BlendMaterialRecipe recipe)
    {
        ArgumentNullException.ThrowIfNull(recipe);
        return recipe.Display?.Lit is not null;
    }

    /// <summary>Adds the render-state blend row and returns the compiled recipe (null for a disabled state).</summary>
    /// <param name="target">The material.</param>
    /// <param name="blend">The declared blend state.</param>
    /// <param name="litSurface">Whether the material is lit, so the row can say the surface draws the lit route.</param>
    /// <param name="rows">The rows.</param>
    /// <returns>The recipe, or null.</returns>
    private static BlendMaterialRecipe? AddBlendRow(SceneElementRef target, SceneBlendState blend, bool litSurface,
        List<ModelFidelityRow> rows)
    {
        if (!blend.Enabled)
        {
            rows.Add(Row(target, "renderState/blend", ModelFidelityOutcome.Exact, BlendReasonCodes.BlendDisabled,
                "Blending is declared disabled, so the surface is opaque; the equations stay in mt_render_state."));
            return null;
        }

        var recipe = BlendGraphCompiler.Compile(blend);
        var equations = F($"color {Describe(blend.ColorEquation)}, alpha {Describe(blend.AlphaEquation)}");
        var row = recipe.Display is { } display
            ? Row(target, "renderState/blend", display.Outcome, display.ReasonCode,
                BlendDisplayText.BlendRow(equations, display, blend.ColorEquation.Clamp, litSurface),
                BlendFidelityBounds.Color(display.Bound))
            : recipe.Class == BlendGraphClass.NonAffine
                ? Row(target, "renderState/blend", ModelFidelityOutcome.Degraded, BlendReasonCodes.BlendNonAffine,
                    F(
                        $"{equations} is not affine in the destination color (Min, Max or a destination factor reading destination color); no plan-time graph exists."))
                : Row(target, "renderState/blend", ModelFidelityOutcome.Degraded,
                    BlendReasonCodes.BlendDestinationAlpha,
                    F($"{equations} reads destination alpha, which no plan-time graph can evaluate."));
        rows.Add(row);
        return recipe;
    }

    /// <summary>Describes the portable alpha-mode projection when no explicit framebuffer blend state takes precedence.</summary>
    /// <remarks>
    ///     An enabled blend that is not affine also falls back to the portable mode. Only a Subtractive material reports
    ///     that fallback, because the writer refuses it (<see cref="BlendSubtractive" />).
    /// </remarks>
    private static ModelFidelityRow AlphaModeRow(SceneElementRef target, SceneMaterial material)
    {
        return material.AlphaMode switch
        {
            SceneAlphaMode.Mask => Row(target, "alphaMode", ModelFidelityOutcome.Exact, BlendReasonCodes.AlphaMask,
                F($"Portable mask: alpha compared against cutoff {material.AlphaCutoff:R} into a transparent branch.")),
            SceneAlphaMode.Blend => Row(target, "alphaMode", ModelFidelityOutcome.Exact, BlendReasonCodes.AlphaBlend,
                "Portable blend: E = Sa*S, T = 1 - Sa in the emission plus transparent graph."),
            SceneAlphaMode.Additive => Row(target, "alphaMode", ModelFidelityOutcome.Exact,
                BlendReasonCodes.AlphaAdditive,
                "Portable additive: E = Sa*S, T = 1 in the emission plus transparent graph."),
            SceneAlphaMode.Subtractive => Row(target, "alphaMode", ModelFidelityOutcome.Degraded,
                BlendReasonCodes.AlphaSubtractiveUnsupported,
                "Portable subtractive (no render-state blend, or one that is not affine): E = -Sa*S needs a negative emission term, which the portable graph cannot draw; the writer refuses it."),
            _ => Row(target, "alphaMode", ModelFidelityOutcome.Exact, BlendReasonCodes.AlphaOpaque,
                "Portable opaque surface.")
        };
    }

    /// <summary>Classifies depth state, reporting bias as a bounded normal offset before checking unbiased test support.</summary>
    /// <param name="target">Material identity receiving the depth row.</param>
    /// <param name="depth">Authored test, write, comparison and bias values.</param>
    /// <param name="outputScale">Output scale applied to the normal-offset allowance.</param>
    /// <returns>The depth feature row and any approximation bound.</returns>
    private static ModelFidelityRow DepthRow(SceneElementRef target, SceneDepthState depth, double outputScale)
    {
        if (depth.ConstantBias != 0 || depth.SlopeBias != 0)
        {
            var offset = BlendFidelityBounds.PositionMaximumMeters * outputScale;
            return Row(target, "renderState/depth", ModelFidelityOutcome.Approximated, BlendReasonCodes.DepthBiasOffset,
                F(
                    $"Depth bias constant {depth.ConstantBias:R}, slope {depth.SlopeBias:R} (test {depth.Test}, write {depth.Write}) becomes a normal offset of {offset:R} m at output scale; Blender has no per-object sort offset, and the declared bias stays in mt_depth_bias."),
                BlendFidelityBounds.Position(outputScale, offset));
        }

        if (!depth.Test)
        {
            return Row(target, "renderState/depth", ModelFidelityOutcome.Degraded, BlendReasonCodes.DepthTestDisabled,
                "Depth testing is disabled on geometry without a bias; Blender always tests depth.");
        }

        if (depth.Compare is not (SceneCompareFunction.Less or SceneCompareFunction.LessEqual))
        {
            return Row(target, "renderState/depth", ModelFidelityOutcome.Degraded,
                BlendReasonCodes.DepthCompareUnsupported,
                F($"Depth comparison {depth.Compare} is not the less or less-equal test Blender applies."));
        }

        return Row(target, "renderState/depth", ModelFidelityOutcome.Exact, BlendReasonCodes.DepthState,
            F($"Depth test {depth.Compare}, write {depth.Write}."));
    }

    /// <summary>Reports material culling independently from reflection policy and its per-instance construction.</summary>
    /// <param name="target">The source material identity.</param>
    /// <param name="cull">The requested culled orientations.</param>
    /// <param name="frontFace">The declared source front winding.</param>
    /// <param name="reflectionConstruction">Whether version seven guarantees separate hidden geometry for two-sided exclusion.</param>
    /// <returns>The material row; reflected placement and shading qualifications are separate rows.</returns>
    private static ModelFidelityRow CullRow(SceneElementRef target, SceneCullMode cull, SceneFaceWinding? frontFace,
        bool reflectionConstruction)
    {
        return cull switch
        {
            SceneCullMode.None => Row(target, "renderState/cull", ModelFidelityOutcome.Exact, BlendReasonCodes.CullNone,
                "Both faces drawn; backface culling off."),
            SceneCullMode.Back => Row(target, "renderState/cull", ModelFidelityOutcome.Exact, BlendReasonCodes.CullBack,
                F(
                    $"Back faces culled with front face {frontFace}; reflection handling is classified separately for each instance.")),
            SceneCullMode.Front => Row(target, "renderState/cull", ModelFidelityOutcome.Converted,
                BlendReasonCodes.CullFront,
                F(
                    $"Front faces culled: winding {frontFace} reversed under backface culling; reflection handling is classified separately for each instance.")),
            SceneCullMode.FrontAndBack when reflectionConstruction => Row(target, "renderState/cull",
                ModelFidelityOutcome.Converted,
                BlendReasonCodes.CullFrontAndBack,
                "Both orientations are culled by hiding each geometry instance independently of its transform controller; the version-seven importer preserves descendant transforms and animation."),
            _ => Row(target, "renderState/cull", ModelFidelityOutcome.Degraded, BlendReasonCodes.CullFrontAndBack,
                "Both orientations culled; nothing is drawn and no material setting expresses that.")
        };
    }

    /// <summary>Returns the projection outcome, reason code and explanation for a source texture-layer role.</summary>
    private static (ModelFidelityOutcome, string, string) ClassifyLayer(SceneTextureLayerRole role)
    {
        return role switch
        {
            SceneTextureLayerRole.BaseColor => (ModelFidelityOutcome.Exact, BlendReasonCodes.LayerBaseColor,
                "base color through the layer algebra."),
            SceneTextureLayerRole.Normal => (ModelFidelityOutcome.Exact, BlendReasonCodes.LayerNormal,
                "Normal Map node with the declared green convention handled in nodes."),
            SceneTextureLayerRole.Specular => (ModelFidelityOutcome.Exact, BlendReasonCodes.LayerSpecular,
                "scalar specular from the swizzled channel."),
            SceneTextureLayerRole.SpecularColor => (ModelFidelityOutcome.Exact, BlendReasonCodes.LayerSpecularColor,
                "Specular Tint input."),
            SceneTextureLayerRole.Glow => (ModelFidelityOutcome.Exact, BlendReasonCodes.LayerGlow,
                "emission through the layer algebra."),
            SceneTextureLayerRole.Detail => (ModelFidelityOutcome.Exact, BlendReasonCodes.LayerDetail,
                "mix chain on its own UV set."),
            SceneTextureLayerRole.Dark => (ModelFidelityOutcome.Exact, BlendReasonCodes.LayerDark,
                "mix chain on its own UV set."),
            SceneTextureLayerRole.Decal => (ModelFidelityOutcome.Exact, BlendReasonCodes.LayerDecal,
                "mix chain on its own UV set."),
            SceneTextureLayerRole.LightMap => (ModelFidelityOutcome.Exact, BlendReasonCodes.LayerLightMap,
                "multiply mix on its own UV set."),
            SceneTextureLayerRole.Occlusion => (ModelFidelityOutcome.Exact, BlendReasonCodes.LayerOcclusion,
                "ambient occlusion multiply."),
            SceneTextureLayerRole.MetallicRoughness => (ModelFidelityOutcome.Exact,
                BlendReasonCodes.LayerMetallicRoughness, "Principled inputs through the declared swizzle."),
            SceneTextureLayerRole.Transmission => (ModelFidelityOutcome.Converted, BlendReasonCodes.LayerTransmission,
                "linear-red transmission through its source equations into Principled Transmission Weight; full rendered parity remains unverified."),
            SceneTextureLayerRole.Clearcoat or SceneTextureLayerRole.ClearcoatRoughness or
                SceneTextureLayerRole.ClearcoatNormal => (ModelFidelityOutcome.Converted, BlendReasonCodes.Clearcoat,
                    "independent coat input through the admitted source occurrence; see the material clearcoat row for combined-closure admission and unverified rendered parity."),
            SceneTextureLayerRole.Parallax => (ModelFidelityOutcome.Degraded, BlendReasonCodes.LayerParallaxUnwired,
                "image packed but not wired."),
            _ => (ModelFidelityOutcome.Degraded, BlendReasonCodes.LayerEnvironmentUnwired,
                "image packed but not wired in cut 1.")
        };
    }

    /// <summary>
    ///     Reports a portable slot's wiring and route-specific image alpha interpretation without claiming an
    ///     unmeasured PREMUL sampling error is exact.
    /// </summary>
    /// <param name="target">The material identity.</param>
    /// <param name="feature">The invariant texture-slot feature.</param>
    /// <param name="binding">The optional binding; no binding emits no row.</param>
    /// <param name="input">The graph input's display description.</param>
    /// <param name="document">The document owning the bound image.</param>
    /// <param name="packing">The image payload choices.</param>
    /// <param name="route">The material's drawn alpha route.</param>
    /// <param name="rows">The output fidelity rows.</param>
    private static void AddSlotRow(SceneElementRef target, string feature, SceneTextureBinding? binding, string input,
        ModelDocument document, ReadOnlyCollection<BlenderPackageImagePacking> packing, BlendImageAlphaRoute route,
        List<ModelFidelityRow> rows)
    {
        if (binding is not { } texture)
        {
            return;
        }

        var image = document.Images[texture.ImageIndex];
        var imagePacking = packing[texture.ImageIndex];
        var portableBase = feature == BlendPremultipliedTexels.BaseColorSlot;
        var premultiplied = BlendPremultipliedTexels.Mode(image, imagePacking, route, portableBase) ==
                            BlendPremultipliedTexels.Premultiplied;
        var alpha = BlendPremultipliedTexels.Describe(image, imagePacking, route, portableBase);
        rows.Add(Row(target, feature, premultiplied ? ModelFidelityOutcome.Degraded : ModelFidelityOutcome.Exact,
            premultiplied ? BlendReasonCodes.TexturePremultipliedPortable : BlendReasonCodes.TextureSlot,
            F(
                $"Image {texture.ImageIndex}, sampler {texture.SamplerIndex}, UV set {texture.EffectiveTextureCoordinateSet}{(texture.Transform is null ? "" : " with a Mapping node")} into {input}.{alpha}"),
            premultiplied ? BlendFidelityBounds.Color() : null));
    }

    /// <summary>Formats a blend equation from its source and destination terms, operation and clamp flag.</summary>
    private static string Describe(SceneBlendEquation equation)
    {
        return F(
            $"{Describe(equation.SourceFactor)}/{Describe(equation.DestinationFactor)} {equation.Operation}{(equation.Clamp ? " clamped" : "")}");
    }

    /// <summary>Formats a blend term as its invariant constant vector plus its scale vector times the input.</summary>
    private static string Describe(SceneBlendTerm term)
    {
        return F(
            $"({term.Constant.X:R},{term.Constant.Y:R},{term.Constant.Z:R},{term.Constant.W:R})+({term.Scale.X:R},{term.Scale.Y:R},{term.Scale.Z:R},{term.Scale.W:R})*{term.Input}");
    }
}
