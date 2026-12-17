using System.Text;
using System.Text.Json;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Media.Images;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Prepares additive scene artwork for standard alpha-blended interchange export.</summary>
/// <remarks>
///     Applications explicitly select this approximation for export. Native presentation retains
///     the original scene and artwork. Geometry, hierarchy, animation, skins and source diagnostics are unchanged.
///     Subtractive materials pass through unchanged: standard alpha blending cannot remove light, so no brightness
///     approximation is made. The glTF builder writes them as BLEND with their retained subtractive presentation record.
/// </remarks>
public static class SceneAdditiveInterchange
{
    private const string ProvenanceKey = "multitoolAdditiveInterchange";
    private const string Recipe = "additive-brightness-to-alpha-v1";

    /// <summary>Returns an immutable scene using BLEND and brightness-derived alpha for additive base textures.</summary>
    /// <param name="document">The immutable source snapshot; its images and materials are never modified.</param>
    /// <param name="cancellationToken">Cancellation checked during validation, scene traversal and image processing.</param>
    /// <returns>
    ///     The original document if no additive materials exist; otherwise a prepared snapshot that
    ///     retains the original images and appends one baked image per referenced source image index.
    /// </returns>
    /// <exception cref="ArgumentNullException"><paramref name="document" /> is null.</exception>
    /// <exception cref="InvalidDataException">
    ///     The scene is invalid, or transformed material/image extras already
    ///     contain the reserved <c>multitoolAdditiveInterchange</c> property.
    /// </exception>
    /// <exception cref="OperationCanceledException">Cancellation was requested; the source remains unchanged.</exception>
    /// <remarks>
    ///     Only additive alpha mode and its base texture image change; Subtractive and every other mode stay as they are.
    ///     Alpha becomes max(R,G,B), ignoring authored alpha, at every authored mip level; no missing mips are generated. Factors,
    ///     additional maps, samplers and coordinate sets retain their source values. Derived image and material
    ///     extras retain existing properties and add a recipe and exact source index under the reserved property.
    ///     Image labels are never identity keys. Decoder failures propagate without returning a partial scene.
    /// </remarks>
    public static ModelDocument Prepare(ModelDocument document, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(document);
        SceneValidation.Validate(document, cancellationToken);
        var hasAdditive = false;
        foreach (var material in document.Materials)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (material.AlphaMode != SceneAlphaMode.Additive)
            {
                continue;
            }

            hasAdditive = true;
            break;
        }

        if (!hasAdditive)
        {
            return document;
        }

        var materials = new SceneMaterial[document.Materials.Count];
        var images = new List<SceneImage>();
        var bakedIndices = new Dictionary<int, int>();
        foreach (var image in document.Images)
        {
            cancellationToken.ThrowIfCancellationRequested();
            images.Add(image);
        }

        for (var materialIndex = 0; materialIndex < materials.Length; materialIndex++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var material = document.Materials[materialIndex];
            if (material.AlphaMode != SceneAlphaMode.Additive)
            {
                materials[materialIndex] = material;
                continue;
            }

            var extras = AddProvenance(material.ExtrasJson, "sourceMaterialIndex", materialIndex, cancellationToken);
            var texture = material.Texture;
            if (texture is { } binding)
            {
                if (!bakedIndices.TryGetValue(binding.ImageIndex, out var bakedIndex))
                {
                    var baked = BakeImage(document.Images[binding.ImageIndex], binding.ImageIndex, cancellationToken);
                    bakedIndex = images.Count;
                    images.Add(baked);
                    bakedIndices.Add(binding.ImageIndex, bakedIndex);
                }

                texture = binding with { ImageIndex = bakedIndex };
            }

            materials[materialIndex] = CopyMaterial(material, texture, extras);
        }

        cancellationToken.ThrowIfCancellationRequested();
        var prepared = new ModelDocument(document.SourceFormat, document.Name, document.Scenes, document.Nodes,
                document.Meshes, materials, images, document.Samplers, document.Animations, document.DefaultSceneIndex,
                document.SourceIdentity, document.ExtrasJson, document.Skins, document.Diagnostics,
                document.Units, document.SourceBasis, document.NativeStates, document.LayerSets, document.Palettes,
                document.Cameras)
            { SourceProvenance = document.SourceProvenance };
        cancellationToken.ThrowIfCancellationRequested();
        return prepared;
    }

    /// <summary>Bakes an independently owned base image and every authored lower level without generating mips.</summary>
    /// <param name="image">The immutable original image.</param>
    /// <param name="sourceImageIndex">The exact original image index used for provenance.</param>
    /// <param name="cancellationToken">Cancellation checked between levels and inside the PNG helper.</param>
    /// <returns>A derived image retaining its label, source extras and authored level dimensions.</returns>
    private static SceneImage BakeImage(SceneImage image, int sourceImageIndex, CancellationToken cancellationToken)
    {
        var extras = AddProvenance(image.ExtrasJson, "sourceImageIndex", sourceImageIndex, cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();
        var png = PngExporter.BakeBrightnessIntoAlpha(image.CopyContent(), cancellationToken);
        var levels = new SceneImageMipLevel[image.MipLevels.Count];
        for (var index = 0; index < levels.Length; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var level = image.MipLevels[index];
            var baked = PngExporter.BakeBrightnessIntoAlpha(level.CopyContent(), cancellationToken);
            levels[index] = new SceneImageMipLevel(level.Width, level.Height, baked);
        }

        cancellationToken.ThrowIfCancellationRequested();
        return new SceneImage(image.Name, png, extras, levels);
    }

    /// <summary>Copies every material channel while replacing only base-image binding, alpha mode and provenance.</summary>
    /// <param name="source">The immutable additive material.</param>
    /// <param name="texture">The base-image binding, preserving sampler and coordinate-set values.</param>
    /// <param name="extras">Source properties plus the scoped interchange recipe.</param>
    /// <returns>A BLEND material retaining all other surface values.</returns>
    private static SceneMaterial CopyMaterial(SceneMaterial source, SceneTextureBinding? texture, string extras)
    {
        return new SceneMaterial(source.Name, source.BaseColor, texture, SceneAlphaMode.Blend, source.AlphaCutoff,
            source.DoubleSided, source.Unlit, extras)
        {
            LightingModel = source.LightingModel,
            IndexOfRefraction = source.IndexOfRefraction,
            TransmissionFactor = source.TransmissionFactor,
            TransmissionTexture = source.TransmissionTexture,
            ClearcoatFactor = source.ClearcoatFactor,
            ClearcoatRoughnessFactor = source.ClearcoatRoughnessFactor,
            ClearcoatNormalScale = source.ClearcoatNormalScale,
            ClearcoatTexture = source.ClearcoatTexture,
            ClearcoatRoughnessTexture = source.ClearcoatRoughnessTexture,
            ClearcoatNormalTexture = source.ClearcoatNormalTexture,
            NormalTexture = source.NormalTexture,
            NormalScale = source.NormalScale,
            MetallicRoughnessTexture = source.MetallicRoughnessTexture,
            MetallicFactor = source.MetallicFactor,
            RoughnessFactor = source.RoughnessFactor,
            SpecularTexture = source.SpecularTexture,
            SpecularFactor = source.SpecularFactor,
            SpecularColorTexture = source.SpecularColorTexture,
            SpecularColorFactor = source.SpecularColorFactor,
            OcclusionTexture = source.OcclusionTexture,
            OcclusionStrength = source.OcclusionStrength,
            EmissiveTexture = source.EmissiveTexture,
            EmissiveFactor = source.EmissiveFactor,
            EmissiveStrength = source.EmissiveStrength
        };
    }

    /// <summary>Appends narrowly scoped derivation metadata without replacing source properties.</summary>
    /// <param name="extrasJson">Optional immutable object-shaped source extras.</param>
    /// <param name="indexProperty">The source index domain recorded alongside the recipe.</param>
    /// <param name="sourceIndex">The original material or image index.</param>
    /// <param name="cancellationToken">Cancellation checked while copying existing properties.</param>
    /// <returns>Object-shaped JSON containing both original extras and the new provenance object.</returns>
    /// <exception cref="InvalidDataException">The reserved provenance property is already occupied.</exception>
    private static string AddProvenance(string? extrasJson, string indexProperty, int sourceIndex,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using var source = extrasJson is null ? null : JsonDocument.Parse(extrasJson);
        if (source is not null && source.RootElement.TryGetProperty(ProvenanceKey, out _))
        {
            throw new InvalidDataException($"Source extras already contain reserved property '{ProvenanceKey}'.");
        }

        using var buffer = new MemoryStream();
        using (var writer = new Utf8JsonWriter(buffer))
        {
            writer.WriteStartObject();
            if (source is not null)
            {
                foreach (var property in source.RootElement.EnumerateObject())
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    property.WriteTo(writer);
                }
            }

            writer.WriteStartObject(ProvenanceKey);
            writer.WriteString("recipe", Recipe);
            writer.WriteNumber(indexProperty, sourceIndex);
            writer.WriteEndObject();
            writer.WriteEndObject();
        }

        cancellationToken.ThrowIfCancellationRequested();
        return Encoding.UTF8.GetString(buffer.GetBuffer().AsSpan(0, checked((int)buffer.Length)));
    }
}
