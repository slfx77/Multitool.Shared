// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;
using static Slfx77.Multitool.Media.Blender.Package.BlenderPackageValues;

namespace Slfx77.Multitool.Media.Blender.Package;

/// <summary>Maps materials, their exact source values, layers and render state to manifest rows, enums by member name.</summary>
internal static class BlenderPackageMaterialMapper
{
    /// <summary>Maps every document material in index order.</summary>
    /// <param name="document">The structurally validated document.</param>
    /// <param name="displays">
    ///     One display recipe per material, parallel to the materials: present exactly for an enabled
    ///     affine render-state blend (the request validated them against the document and the plan's rows).
    /// </param>
    /// <param name="cancellationToken">Cancellation checked per material.</param>
    /// <returns>Material manifests in document order.</returns>
    internal static IReadOnlyList<BlenderPackageMaterialManifest> Map(ModelDocument document,
        IReadOnlyList<BlendDisplayRecipe?> displays,
        CancellationToken cancellationToken)
    {
        var materials = new List<BlenderPackageMaterialManifest>(document.Materials.Count);
        for (var index = 0; index < document.Materials.Count; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            materials.Add(MapMaterial(document.Materials[index], displays[index]));
        }

        return materials.AsReadOnly();
    }

    /// <summary>Maps one material's portable fields, bindings, source values and render state.</summary>
    /// <param name="material">The immutable material.</param>
    /// <param name="display">The display recipe of its enabled affine render-state blend, or null.</param>
    /// <returns>The complete material row.</returns>
    internal static BlenderPackageMaterialManifest MapMaterial(SceneMaterial material, BlendDisplayRecipe? display)
    {
        var coat = BlendClearcoat.IsDeclared(material);
        return new BlenderPackageMaterialManifest(
            material.Name, ToArray(material.BaseColor), MapOptionalBinding(material.Texture), Name(material.AlphaMode),
            material.AlphaCutoff, material.DoubleSided, material.Unlit, Name(material.LightingModel),
            MapOptionalBinding(material.NormalTexture), material.NormalScale,
            MapOptionalBinding(material.MetallicRoughnessTexture),
            material.MetallicFactor, material.RoughnessFactor, material.IndexOfRefraction,
            MapOptionalBinding(material.SpecularTexture),
            material.SpecularFactor, MapOptionalBinding(material.SpecularColorTexture),
            ToArray(material.SpecularColorFactor),
            MapOptionalBinding(material.OcclusionTexture), material.OcclusionStrength,
            MapOptionalBinding(material.EmissiveTexture),
            ToArray(material.EmissiveFactor), material.EmissiveStrength, MapSource(material.Source),
            MapRenderState(material.RenderState, display),
            material.ExtrasJson, material.TransmissionFactor, MapOptionalBinding(material.TransmissionTexture),
            coat ? material.ClearcoatFactor : null, coat ? material.ClearcoatRoughnessFactor : null,
            MapOptionalBinding(material.ClearcoatTexture),
            MapOptionalBinding(material.ClearcoatRoughnessTexture), MapOptionalBinding(material.ClearcoatNormalTexture),
            coat ? material.ClearcoatNormalScale : null, material.BlendAlphaCutoff);
    }

    /// <summary>Maps an optional binding.</summary>
    /// <param name="binding">The material's optional slot.</param>
    /// <returns>The binding row, or null.</returns>
    private static BlenderPackageTextureBindingManifest? MapOptionalBinding(SceneTextureBinding? binding)
    {
        return binding is { } value ? MapBinding(value) : null;
    }

    /// <summary>Maps a binding and its optional UV transform.</summary>
    /// <param name="binding">The exact image, sampler and coordinate selection.</param>
    /// <returns>The binding row.</returns>
    private static BlenderPackageTextureBindingManifest MapBinding(SceneTextureBinding binding)
    {
        return new BlenderPackageTextureBindingManifest(
            binding.ImageIndex, binding.SamplerIndex, binding.TextureCoordinateSet,
            binding.EffectiveTextureCoordinateSet,
            binding.Transform is { } transform
                ? new BlenderPackageTextureTransformManifest(ToArray(transform.Offset), ToArray(transform.Scale),
                    transform.Rotation,
                    transform.TextureCoordinateOverride)
                : null);
    }

    /// <summary>Maps the exact source factors and ordered layers.</summary>
    /// <param name="source">The optional source declaration.</param>
    /// <returns>The source row, or null for a portable-only material.</returns>
    private static BlenderPackageMaterialSourceManifest? MapSource(SceneMaterialSource? source)
    {
        if (source is null)
        {
            return null;
        }

        var layers = new List<BlenderPackageTextureLayerManifest>(source.Layers.Count);
        foreach (var layer in source.Layers)
        {
            layers.Add(MapLayer(layer));
        }

        var normalGreen = source.NormalGreen is { } green
            ? new BlenderPackageNormalGreenManifest(Name(green.Green), Name(green.Provenance), green.Evidence)
            : null;
        return new BlenderPackageMaterialSourceManifest(ToArray(source.BaseColor), source.Unlit,
            Name(source.LightingModel),
            layers.AsReadOnly(), ToOptionalArray(source.AmbientColor), ToOptionalArray(source.SpecularColor),
            source.Glossiness,
            ToOptionalArray(source.EmissiveColor), source.EmissiveMultiplier, source.IndexOfRefraction,
            source.MetallicFactor,
            source.RoughnessFactor, source.SpecularFactor, source.NormalScale, source.OcclusionStrength, normalGreen,
            source.TransmissionFactor, source.ClearcoatFactor, source.ClearcoatRoughnessFactor,
            source.ClearcoatNormalScale);
    }

    /// <summary>Maps one layer occurrence with its swizzle and both equations.</summary>
    /// <param name="layer">The immutable layer.</param>
    /// <returns>The layer row.</returns>
    private static BlenderPackageTextureLayerManifest MapLayer(SceneTextureLayer layer)
    {
        string[] swizzle =
            [Name(layer.Swizzle.Red), Name(layer.Swizzle.Green), Name(layer.Swizzle.Blue), Name(layer.Swizzle.Alpha)];
        return new BlenderPackageTextureLayerManifest(Name(layer.Role), MapBinding(layer.Binding), swizzle,
            MapEquation(layer.ColorOp), MapEquation(layer.AlphaOp), ToArray(layer.ResultScale), ToArray(layer.Constant),
            layer.ClampResult);
    }

    /// <summary>Maps one blend equation.</summary>
    /// <param name="equation">The immutable equation.</param>
    /// <returns>The equation row.</returns>
    private static BlenderPackageBlendEquationManifest MapEquation(SceneBlendEquation equation)
    {
        return new BlenderPackageBlendEquationManifest(
            MapTerm(equation.SourceFactor), MapTerm(equation.DestinationFactor), Name(equation.Operation),
            equation.Clamp);
    }

    /// <summary>Maps one affine blend factor.</summary>
    /// <param name="term">The immutable factor.</param>
    /// <returns>The factor row.</returns>
    private static BlenderPackageBlendTermManifest MapTerm(SceneBlendTerm term)
    {
        return new BlenderPackageBlendTermManifest(
            ToArray(term.Constant), ToArray(term.Scale), Name(term.Input));
    }

    /// <summary>Maps the exact render state; null members stay null rather than becoming engine defaults.</summary>
    /// <param name="state">The optional source render state.</param>
    /// <param name="display">The display recipe of its enabled affine blend, or null.</param>
    /// <returns>The render-state row, or null.</returns>
    private static BlenderPackageRenderStateManifest? MapRenderState(SceneRenderState? state,
        BlendDisplayRecipe? display)
    {
        if (state is null)
        {
            return null;
        }

        var blend = state.Blend is { } blendState
            ? new BlenderPackageBlendStateManifest(MapEquation(blendState.ColorEquation),
                MapEquation(blendState.AlphaEquation),
                blendState.Enabled, display is null ? null : MapDisplay(display))
            : null;
        var alphaTest = state.AlphaTest is { } test
            ? new BlenderPackageAlphaTestManifest(Name(test.Compare), test.Reference, test.RawReference, test.Enabled)
            : null;
        var depth = state.Depth is { } depthState
            ? new BlenderPackageDepthStateManifest(depthState.Test, depthState.Write, Name(depthState.Compare),
                depthState.ConstantBias, depthState.SlopeBias)
            : null;
        BlenderPackageStencilStateManifest? stencil = null;
        if (state.Stencil is { } stencilState)
        {
            var stencilTest = stencilState.Test is { } stencilTestState
                ? new BlenderPackageStencilTestManifest(Name(stencilTestState.Compare), stencilTestState.Reference,
                    stencilTestState.ReadMask, stencilTestState.WriteMask, Name(stencilTestState.FailOperation),
                    Name(stencilTestState.DepthFailOperation), Name(stencilTestState.PassOperation),
                    stencilTestState.Enabled)
                : null;
            stencil = new BlenderPackageStencilStateManifest(Name(stencilState.DrawMode), stencilTest);
        }

        var drawOrder = state.DrawOrder is { } order
            ? new BlenderPackageDrawOrderManifest(order.Priority, Name(order.Sort))
            : null;
        var vertexColor = state.VertexColorUse is { } use
            ? new BlenderPackageVertexColorUseManifest(Name(use.Source), Name(use.Lighting), ToArray(use.NeutralScale),
                use.UseAlphaForOpacity)
            : null;
        var viewAngle = state.ViewAngleOpacity is { } ramp
            ? new BlenderPackageViewAngleOpacityManifest(ramp.StartCosine, ramp.StopCosine, ramp.StartOpacity,
                ramp.StopOpacity,
                ramp.AbsoluteDot, ramp.Enabled, ramp.DegenerateSpanTolerance, ramp.DegenerateWeight,
                Name(ramp.Provenance), ramp.Evidence)
            : null;
        var viewDepth = state.ViewDepthOffset is { } offset
            ? new BlenderPackageViewDepthOffsetManifest(offset.PerspectiveScale, offset.PerspectiveOffset,
                offset.OrthographicOffset)
            : null;
        return new BlenderPackageRenderStateManifest(blend, alphaTest, depth, stencil, OptionalName(state.Cull),
            OptionalName(state.FrontFace), drawOrder, vertexColor, viewAngle, viewDepth,
            OptionalName(state.BackFaceLighting));
    }

    /// <summary>
    ///     Maps a display recipe to its manifest: the family, the fit, the bound and the lit curve, with the tokens
    ///     <c>display_blend_math</c> and the importer read.
    /// </summary>
    /// <param name="display">The display recipe.</param>
    /// <returns>The display row.</returns>
    internal static BlenderPackageBlendDisplayManifest MapDisplay(BlendDisplayRecipe display)
    {
        var fit = display.Fit;
        var lit = display.Lit is { } curve
            ? new BlenderPackageBlendDisplayLitManifest(BlendDisplayText.LitToken(curve.Form), curve.P, curve.S,
                curve.Mmax, curve.Tmax,
                curve.Q, curve.R, curve.M, curve.Tau, curve.MAlpha, curve.TauAlpha, curve.Bound)
            : null;
        return new BlenderPackageBlendDisplayManifest(BlendDisplayText.FamilyToken(display.Family),
            new BlenderPackageBlendDisplayFitManifest(BlendDisplayText.FitToken(fit.Kind), fit.X1, fit.X2, fit.Xa,
                fit.Tmax, fit.Frac,
                fit.Guard), display.Bound, lit);
    }
}
