// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Lowers admitted RGB blend equations into primitive-specific transmission and emission materials.</summary>
/// <remarks>
///     Field and stored-texel conversion do not establish renderer parity. Framebuffer alpha, sorting,
///     output clamping and filtered nonlinear texture operations retain explicit limitations.
/// </remarks>
internal static class ModelGltfBlendPreparation
{
    /// <summary>Replaces blend materials in selected meshes, retaining immutable geometry and source identities.</summary>
    /// <param name="plan">The original document-bound writer plan.</param>
    /// <param name="materials">Prepared ordinary materials, extended for differing primitive color domains.</param>
    /// <param name="meshes">Prepared meshes in the draw map's output order.</param>
    /// <param name="images">The bounded workspace owning all derived images.</param>
    /// <param name="fidelity">Receives resolved original material and color feature rows.</param>
    /// <param name="token">Cancels primitive, color and image traversal.</param>
    internal static void Apply(ModelGlbPlan plan, List<SceneMaterial> materials, List<SceneMesh> meshes,
        ModelGltfImageWorkspace images, ModelGltfFidelityResolution fidelity, CancellationToken token)
    {
        var originals = new Dictionary<int, SceneMaterial>();
        var descriptions = new Dictionary<int, HashSet<string>>();
        foreach (var sourceMesh in plan.Draw.UsedMeshIndices)
        {
            token.ThrowIfCancellationRequested();
            var meshIndex = plan.Draw.MeshMap[sourceMesh];
            var mesh = meshes[meshIndex];
            var primitives = mesh.Primitives.ToArray();
            var changed = false;
            for (var ordinal = 0; ordinal < primitives.Length; ordinal++)
            {
                token.ThrowIfCancellationRequested();
                var sourcePrimitive = plan.Draw.KeptPrimitiveIndices[sourceMesh][ordinal];
                var input = plan.Document.Meshes[sourceMesh].Primitives[sourcePrimitive];
                if (input.MaterialIndex is not { } sourceMaterial ||
                    plan.Materials[sourceMaterial].BlendPlan is not { } blend)
                {
                    continue;
                }

                var materialIndex = plan.Draw.MaterialMap[sourceMaterial];
                var first = !originals.TryGetValue(sourceMaterial, out var original);
                if (first)
                {
                    original = materials[materialIndex];
                    originals.Add(sourceMaterial, original);
                    descriptions.Add(sourceMaterial, new HashSet<string>(StringComparer.Ordinal));
                }
                else
                {
                    materialIndex = materials.Count;
                }

                var value = primitives[ordinal];
                var vertexColor = UniformColor(value, token, out var uniformRgb, out var uniformAlpha);
                var sourceBinding = plan.Materials[sourceMaterial].PortableMaterial.Texture;
                var fallback = !original!.Unlit ||
                               (blend.Source != ModelGltfBlendSourceTerm.Zero && !uniformRgb) ||
                               (blend.Source == ModelGltfBlendSourceTerm.ColorTimesAlpha && !uniformAlpha) ||
                               (blend.Destination == ModelGltfBlendDestinationTerm.OneMinusAlpha &&
                                sourceBinding is not null && !uniformAlpha);
                SceneMaterial material;
                string description;
                if (fallback)
                {
                    material = Fallback(original, sourceBinding, images, token);
                    description =
                        "The source is lit or has a nonseparable vertex contribution. Output uses the existing brightness-alpha BLEND fallback; its RGB blend equation is not preserved.";
                }
                else
                {
                    material = Transmission(original, sourceBinding, blend, vertexColor, images, token,
                        out description);
                    if (input.PrimaryColorAttributeIndex is not null)
                    {
                        var target = new SceneElementRef(SceneElementKind.Primitive, sourceMesh, sourcePrimitive);
                        fidelity.Replace(new ModelFidelityRow(target, ModelGltfVertexColors.StorageFeatureId,
                            ModelFidelityOutcome.Degraded,
                            "colors.folded-into-blend",
                            "The selected linear color contribution is folded into per-primitive emission and transmission tint. COLOR_0 now carries transmission tint/coverage; it is not a copy of the original attribute. Unused source components are not retained."));
                        fidelity.Replace(new ModelFidelityRow(target, ModelGltfVertexColors.ShadingFeatureId,
                            ModelFidelityOutcome.Degraded,
                            "colors.blend-rendering-unverified",
                            "The admitted blend uses the prepared linear vertex color domain. Equivalence to source color-space blending and final renderer output has not been measured."));
                    }
                }

                descriptions[sourceMaterial].Add(description);
                if (first)
                {
                    materials[materialIndex] = material;
                }
                else
                {
                    materials.Add(material);
                }

                primitives[ordinal] = Copy(value, materialIndex, fallback ? null : blend, original.BaseColor.W,
                    sourceBinding is not null, token);
                changed = true;
            }

            if (changed)
            {
                meshes[meshIndex] = new SceneMesh(mesh.Name, primitives, morphWeights: mesh.MorphWeights);
            }
        }

        foreach (var (index, details) in descriptions)
        {
            token.ThrowIfCancellationRequested();
            fidelity.Replace(new ModelFidelityRow(new SceneElementRef(SceneElementKind.Material, index),
                "material/alpha", ModelFidelityOutcome.Degraded,
                "material.blend-rendering-unverified", string.Join(" ", details.Order(StringComparer.Ordinal))));
            fidelity.Replace(new ModelFidelityRow(new SceneElementRef(SceneElementKind.Material, index),
                "material/ordinary-fields", ModelFidelityOutcome.Converted,
                "material.fields-lowered-for-blend",
                "Ordinary fields become primitive-specific transmission/emission or explicit fallback fields. Original scalar and binding storage is not retained verbatim; blend and image limitations are recorded separately."));
        }
    }

    /// <summary>Finds independent uniform RGB and alpha domains without changing input vertices.</summary>
    /// <param name="primitive">The prepared linear vertex domain.</param>
    /// <param name="token">Cancels each comparison.</param>
    /// <param name="rgb">Whether all RGB tuples equal the returned tuple.</param>
    /// <param name="alpha">Whether all alpha values equal the returned alpha.</param>
    /// <returns>The first color, or neutral white for empty geometry.</returns>
    private static Vector4 UniformColor(ScenePrimitive primitive, CancellationToken token, out bool rgb, out bool alpha)
    {
        var first = primitive.Vertices.Count == 0 ? Vector4.One : primitive.Vertices[0].Color;
        rgb = true;
        alpha = true;
        foreach (var vertex in primitive.Vertices)
        {
            token.ThrowIfCancellationRequested();
            rgb &= Rgb(first) == Rgb(vertex.Color);
            alpha &= first.W == vertex.Color.W;
        }

        return first;
    }

    /// <summary>Prepares the approved explicit fallback without discarding unrelated ordinary channels.</summary>
    /// <param name="original">The source-free material with remapped bindings.</param>
    /// <param name="sourceBinding">The base binding in the original image domain.</param>
    /// <param name="images">Owns bounded image conversion and reuse.</param>
    /// <param name="token">Cancels pixel preparation.</param>
    /// <returns>A BLEND surface with brightness written into base-image alpha where present.</returns>
    private static SceneMaterial Fallback(SceneMaterial original, SceneTextureBinding? sourceBinding,
        ModelGltfImageWorkspace images, CancellationToken token)
    {
        var texture = original.Texture;
        if (sourceBinding is { } source && texture is { } mapped)
        {
            texture = mapped with { ImageIndex = images.AddBrightnessAlphaImage(source.ImageIndex, token) };
        }

        return ModelGltfMaterials.BrightnessAlphaFallback(original, texture, token);
    }

    /// <summary>Builds E and T fields from a separable unlit source, sharing sampling identities across derived maps.</summary>
    /// <param name="source">The prepared ordinary source fields.</param>
    /// <param name="sourceBinding">The original base-image binding for pixel preparation.</param>
    /// <param name="blend">The source RGB equation.</param>
    /// <param name="color">The first vertex tuple; required uniform components have been checked.</param>
    /// <param name="images">Owns all cached derived PNGs.</param>
    /// <param name="token">Cancels pixel preparation.</param>
    /// <param name="description">Receives conversion details and explicit unverified rendering limitations.</param>
    /// <returns>A thin transmissive PBR material with no dielectric reflection or surface roughness.</returns>
    private static SceneMaterial Transmission(SceneMaterial source, SceneTextureBinding? sourceBinding,
        ModelGltfBlendPlan blend, Vector4 color, ModelGltfImageWorkspace images, CancellationToken token,
        out string description)
    {
        var baseColor = blend.Destination == ModelGltfBlendDestinationTerm.Color ? Rgb(source.BaseColor)
            : blend.Destination == ModelGltfBlendDestinationTerm.Zero ? Vector3.Zero : Vector3.One;
        var texture = blend.Destination == ModelGltfBlendDestinationTerm.Color ? source.Texture : null;
        var emission = Rgb(source.BaseColor) * Rgb(color);
        var emissiveTexture = blend.Source == ModelGltfBlendSourceTerm.Zero ? null : source.Texture;
        ModelGltfBlendPixelRecipe? recipe = null;
        switch (blend.Source)
        {
            case ModelGltfBlendSourceTerm.Zero: emission = Vector3.Zero; break;
            case ModelGltfBlendSourceTerm.ColorSquared:
                emission *= emission;
                recipe = ModelGltfBlendPixelRecipe.SourceColorSquared;
                break;
            case ModelGltfBlendSourceTerm.ColorTimesAlpha:
                emission *= source.BaseColor.W * color.W;
                recipe = ModelGltfBlendPixelRecipe.SourceColorTimesAlpha;
                break;
        }

        var maximumError = 0d;
        var baked = false;
        if (sourceBinding is { } binding && recipe is { } transform && emissiveTexture is { } mappedEmission)
        {
            var prepared = images.AddBlendImage(binding.ImageIndex, transform, 1, token);
            emissiveTexture = mappedEmission with { ImageIndex = prepared.OutputImageIndex };
            maximumError = prepared.MaximumLinearError;
            baked = true;
        }

        if (sourceBinding is { } alphaBinding && blend.Destination == ModelGltfBlendDestinationTerm.OneMinusAlpha)
        {
            var prepared = images.AddBlendImage(alphaBinding.ImageIndex, ModelGltfBlendPixelRecipe.OneMinusAlpha,
                source.BaseColor.W * color.W, token);
            texture = images.ImageMapRemap(alphaBinding) with { ImageIndex = prepared.OutputImageIndex };
            maximumError = Math.Max(maximumError, prepared.MaximumLinearError);
            baked = true;
        }

        description =
            "The separable RGB equation is encoded as emission plus transmission times background, with transmission=1, IOR=1, roughness=0 and specular=0. Actual renderer retention, overlap ordering and rendered parity remain unverified.";
        if (blend.ClampsOutput)
        {
            description +=
                " The source clamps its final RGB sum; the output material has no equivalent framebuffer clamp.";
        }

        if (baked)
        {
            description += FormattableString.Invariant(
                $" Derived PNGs have maximum stored-texel linear error {maximumError:R}. This is not a rendered bound: filtering and mip generation after a nonlinear bake can change interpolation.");
        }

        return new SceneMaterial(source.Name, new Vector4(baseColor, 1), texture,
            doubleSided: source.DoubleSided, unlit: false)
        {
            LightingModel = SceneLightingModel.MetallicRoughness,
            TransmissionFactor = 1, IndexOfRefraction = 1, RoughnessFactor = 0,
            MetallicFactor = 0, SpecularFactor = 0,
            EmissiveFactor = emission, EmissiveTexture = emissiveTexture
        };
    }

    /// <summary>Changes only material identity and the blend's prepared color interpretation.</summary>
    /// <param name="source">The already prepared ordinary primitive.</param>
    /// <param name="material">Its output variant index.</param>
    /// <param name="blend">The transmission recipe, or null to retain fallback vertex colors.</param>
    /// <param name="baseAlpha">The source opacity factor.</param>
    /// <param name="hasBaseTexture">Whether inverse alpha has already been baked into an image.</param>
    /// <param name="token">Cancels color copying.</param>
    /// <returns>Geometry retaining all ordinary tangent, UV, skin and morph buffers.</returns>
    private static ScenePrimitive Copy(ScenePrimitive source, int material, ModelGltfBlendPlan? blend,
        float baseAlpha, bool hasBaseTexture, CancellationToken token)
    {
        return new ScenePrimitive(source.Name,
            blend is null ? source.Vertices : Colors(source, blend, baseAlpha, hasBaseTexture, token), source.Indices,
            material,
            blend is null ? source.ColorEncoding : SceneColorEncoding.FloatingPoint, source.MorphTargets,
            source.ExtrasJson,
            source.SkinInfluences, source.Tangents,
            source.AdditionalTextureCoordinates, source.NormalMode) { Attributes = source.Attributes };
    }

    /// <summary>Streams transmission tint to the primitive's owned output without retaining a second color array.</summary>
    /// <param name="source">The prepared vertex domain.</param>
    /// <param name="blend">The destination multiplier.</param>
    /// <param name="baseAlpha">The source opacity factor for untextured inverse-alpha tint.</param>
    /// <param name="hasBaseTexture">Whether an inverse-alpha image supplies the complete destination multiplier.</param>
    /// <param name="token">Cancels between vertices.</param>
    /// <returns>Unchanged geometry with opaque transmission colors.</returns>
    private static IEnumerable<SceneVertex> Colors(ScenePrimitive source, ModelGltfBlendPlan blend, float baseAlpha,
        bool hasBaseTexture, CancellationToken token)
    {
        foreach (var vertex in source.Vertices)
        {
            token.ThrowIfCancellationRequested();
            var rgb = blend.Destination == ModelGltfBlendDestinationTerm.Color ? Rgb(vertex.Color) : Vector3.One;
            // Textured inverse alpha includes the uniform vertex alpha in its prepared image.
            if (blend.Destination == ModelGltfBlendDestinationTerm.OneMinusAlpha && !hasBaseTexture)
            {
                rgb *= 1 - baseAlpha * vertex.Color.W;
            }

            yield return vertex with { Color = new Vector4(rgb, 1) };
        }
    }

    /// <summary>Extracts the RGB component without changing its linear interpretation.</summary>
    /// <param name="value">An admitted RGBA tuple.</param>
    /// <returns>The first three components.</returns>
    private static Vector3 Rgb(Vector4 value)
    {
        return new Vector3(value.X, value.Y, value.Z);
    }
}
