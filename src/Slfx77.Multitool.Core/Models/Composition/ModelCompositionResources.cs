// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Models.Composition;

/// <summary>Rebases immutable mesh and material resources without changing source appearance or duplicating geometry.</summary>
/// <remarks>
///     The composer validates source domains and admits aggregate output budgets before calling these helpers.
///     Rebasing changes only document-relative resource indices; it does not establish renderer support or lower features.
/// </remarks>
internal static class ModelCompositionResources
{
    /// <summary>Rebases every ordinary and source-layer texture binding while preserving exact material declarations.</summary>
    /// <param name="source">The structurally validated immutable material.</param>
    /// <param name="imageOffset">The nonnegative image-domain offset in the composed document.</param>
    /// <param name="samplerOffset">The nonnegative sampler-domain offset in the composed document.</param>
    /// <param name="cancellationToken">Cancels before construction and between bounded binding and layer copies.</param>
    /// <returns>A material with all factors, render state, source declarations and extras preserved.</returns>
    /// <exception cref="ArgumentNullException">The source is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">An offset is negative.</exception>
    /// <exception cref="OverflowException">A rebased resource index exceeds Int32.</exception>
    /// <exception cref="OperationCanceledException">Composition is canceled.</exception>
    internal static SceneMaterial Material(SceneMaterial source, int imageOffset, int samplerOffset,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentOutOfRangeException.ThrowIfNegative(imageOffset);
        ArgumentOutOfRangeException.ThrowIfNegative(samplerOffset);
        cancellationToken.ThrowIfCancellationRequested();
        var result = new SceneMaterial(source.Name, source.BaseColor,
            Binding(source.Texture, imageOffset, samplerOffset, cancellationToken), source.AlphaMode,
            source.AlphaCutoff, source.DoubleSided, source.Unlit, source.ExtrasJson)
        {
            LightingModel = source.LightingModel,
            Source = MaterialSource(source.Source, imageOffset, samplerOffset, cancellationToken),
            RenderState = source.RenderState,
            NormalTexture = Binding(source.NormalTexture, imageOffset, samplerOffset, cancellationToken),
            NormalScale = source.NormalScale,
            MetallicRoughnessTexture =
                Binding(source.MetallicRoughnessTexture, imageOffset, samplerOffset, cancellationToken),
            MetallicFactor = source.MetallicFactor,
            RoughnessFactor = source.RoughnessFactor,
            IndexOfRefraction = source.IndexOfRefraction,
            TransmissionTexture = Binding(source.TransmissionTexture, imageOffset, samplerOffset, cancellationToken),
            TransmissionFactor = source.TransmissionFactor,
            ClearcoatFactor = source.ClearcoatFactor,
            ClearcoatRoughnessFactor = source.ClearcoatRoughnessFactor,
            ClearcoatTexture = Binding(source.ClearcoatTexture, imageOffset, samplerOffset, cancellationToken),
            ClearcoatRoughnessTexture =
                Binding(source.ClearcoatRoughnessTexture, imageOffset, samplerOffset, cancellationToken),
            ClearcoatNormalTexture = Binding(source.ClearcoatNormalTexture, imageOffset, samplerOffset, cancellationToken),
            ClearcoatNormalScale = source.ClearcoatNormalScale,
            SpecularTexture = Binding(source.SpecularTexture, imageOffset, samplerOffset, cancellationToken),
            SpecularFactor = source.SpecularFactor,
            SpecularColorTexture = Binding(source.SpecularColorTexture, imageOffset, samplerOffset, cancellationToken),
            SpecularColorFactor = source.SpecularColorFactor,
            OcclusionTexture = Binding(source.OcclusionTexture, imageOffset, samplerOffset, cancellationToken),
            OcclusionStrength = source.OcclusionStrength,
            EmissiveTexture = Binding(source.EmissiveTexture, imageOffset, samplerOffset, cancellationToken),
            EmissiveFactor = source.EmissiveFactor,
            EmissiveStrength = source.EmissiveStrength
        };
        cancellationToken.ThrowIfCancellationRequested();
        return result;
    }

    /// <summary>Rebases primitive materials while sharing their geometry and source declarations without vertex copies.</summary>
    /// <param name="source">The structurally validated immutable mesh.</param>
    /// <param name="materialOffset">The nonnegative material-domain offset in the composed document.</param>
    /// <param name="cancellationToken">Cancels before construction and between primitive references.</param>
    /// <returns>A mesh retaining original primitive order, default morph weights and scoped extras.</returns>
    /// <exception cref="ArgumentNullException">The source is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The offset is negative.</exception>
    /// <exception cref="OverflowException">A rebased material index exceeds Int32.</exception>
    /// <exception cref="OperationCanceledException">Composition is canceled.</exception>
    internal static SceneMesh Mesh(SceneMesh source, int materialOffset, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentOutOfRangeException.ThrowIfNegative(materialOffset);
        cancellationToken.ThrowIfCancellationRequested();
        var result = new SceneMesh(source.Name, Primitives(source, materialOffset, cancellationToken),
            source.ExtrasJson, source.MorphWeights);
        cancellationToken.ThrowIfCancellationRequested();
        return result;
    }

    /// <summary>Yields material-only primitive clones without copying immutable payload buffers.</summary>
    /// <param name="source">The mesh supplying ordered source primitives.</param>
    /// <param name="materialOffset">The already validated material-domain offset.</param>
    /// <param name="cancellationToken">Cancels before each clone.</param>
    /// <returns>Exactly one rebound primitive per source occurrence, including primitives without a material.</returns>
    /// <exception cref="OverflowException">A rebased material index exceeds Int32.</exception>
    /// <exception cref="OperationCanceledException">Composition is canceled.</exception>
    private static IEnumerable<ScenePrimitive> Primitives(SceneMesh source, int materialOffset,
        CancellationToken cancellationToken)
    {
        foreach (var primitive in source.Primitives)
        {
            cancellationToken.ThrowIfCancellationRequested();
            yield return primitive.WithMaterialIndex(primitive.MaterialIndex is { } index
                ? checked(index + materialOffset)
                : null);
        }
    }

    /// <summary>Retains all source factors while rebasing the bounded ordered layer occurrences.</summary>
    /// <param name="source">Optional exact source material; absence stays absent.</param>
    /// <param name="imageOffset">The already validated image-domain offset.</param>
    /// <param name="samplerOffset">The already validated sampler-domain offset.</param>
    /// <param name="cancellationToken">Cancels before construction and between layer copies.</param>
    /// <returns>A remapped source declaration, without summary derivation or factor conversion.</returns>
    /// <exception cref="OverflowException">A rebased binding exceeds Int32.</exception>
    /// <exception cref="OperationCanceledException">Composition is canceled.</exception>
    private static SceneMaterialSource? MaterialSource(SceneMaterialSource? source, int imageOffset, int samplerOffset,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (source is null) return null;
        return new SceneMaterialSource(source.BaseColor, source.Unlit, source.LightingModel,
            Layers(source.Layers, imageOffset, samplerOffset, cancellationToken), source.AmbientColor,
            source.SpecularColor, source.Glossiness, source.EmissiveColor, source.EmissiveMultiplier,
            source.IndexOfRefraction, source.MetallicFactor, source.RoughnessFactor, source.SpecularFactor,
            source.NormalScale, source.OcclusionStrength, source.NormalGreen, source.RequiredPreparation,
            source.TransmissionFactor, source.ClearcoatFactor, source.ClearcoatRoughnessFactor,
            source.ClearcoatNormalScale);
    }

    /// <summary>Rebases each source layer's binding without changing its combiner or declaration order.</summary>
    /// <param name="source">The material's already bounded immutable layer list.</param>
    /// <param name="imageOffset">The already validated image-domain offset.</param>
    /// <param name="samplerOffset">The already validated sampler-domain offset.</param>
    /// <param name="cancellationToken">Cancels before each layer copy.</param>
    /// <returns>The complete remapped layer sequence, preserving repeated roles and references.</returns>
    /// <exception cref="OverflowException">A rebased binding exceeds Int32.</exception>
    /// <exception cref="OperationCanceledException">Composition is canceled.</exception>
    private static IEnumerable<SceneTextureLayer> Layers(IReadOnlyList<SceneTextureLayer> source, int imageOffset,
        int samplerOffset, CancellationToken cancellationToken)
    {
        foreach (var layer in source)
        {
            cancellationToken.ThrowIfCancellationRequested();
            yield return new SceneTextureLayer(layer.Role,
                Binding(layer.Binding, imageOffset, samplerOffset, cancellationToken),
                layer.Swizzle, layer.ColorOp, layer.AlphaOp, layer.ResultScale, layer.Constant, layer.ClampResult);
        }
    }

    /// <summary>Rebases a present texture binding and preserves an absent binding without creating defaults.</summary>
    /// <param name="source">The optional original binding.</param>
    /// <param name="imageOffset">The already validated image-domain offset.</param>
    /// <param name="samplerOffset">The already validated sampler-domain offset.</param>
    /// <param name="cancellationToken">Cancels before interpreting the optional binding.</param>
    /// <returns>The remapped binding or null.</returns>
    /// <exception cref="OverflowException">A rebased binding exceeds Int32.</exception>
    /// <exception cref="OperationCanceledException">Composition is canceled.</exception>
    private static SceneTextureBinding? Binding(SceneTextureBinding? source, int imageOffset, int samplerOffset,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return source is { } binding ? Binding(binding, imageOffset, samplerOffset, cancellationToken) : null;
    }

    /// <summary>Rebases resource indices while retaining the exact UV domain, override and transform.</summary>
    /// <param name="source">The structurally validated source binding.</param>
    /// <param name="imageOffset">The already validated image-domain offset.</param>
    /// <param name="samplerOffset">The already validated sampler-domain offset.</param>
    /// <param name="cancellationToken">Cancels before checked index arithmetic.</param>
    /// <returns>A binding differing only in image and sampler indices.</returns>
    /// <exception cref="OverflowException">A rebased resource index exceeds Int32.</exception>
    /// <exception cref="OperationCanceledException">Composition is canceled.</exception>
    private static SceneTextureBinding Binding(SceneTextureBinding source, int imageOffset, int samplerOffset,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return source with
        {
            ImageIndex = checked(source.ImageIndex + imageOffset),
            SamplerIndex = checked(source.SamplerIndex + samplerOffset)
        };
    }
}
