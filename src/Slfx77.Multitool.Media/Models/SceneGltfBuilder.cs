using System.Buffers.Binary;
using System.Globalization;
using System.Numerics;
using System.Text;
using System.Text.Json.Nodes;
using SharpGLTF.Memory;
using SharpGLTF.Schema2;
using SharpGLTF.Validation;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Media.Images;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Builds an indexed glTF graph with exact skin, morph, transform and matrix-channel source identities.</summary>
/// <remarks>
///     No native material fallback, coordinate conversion, smoothing or vertex deduplication occurs here.
///     Sky, billboard and flipbook presentation is retained in versioned node extras; ordinary glTF viewers do not
///     implement these effects without interpreting that metadata.
///     Additive and Subtractive surfaces retain explicit blend factors in material extras and use standard BLEND only
///     as an interchange fallback, which does not reproduce their additive or subtractive appearance.
///     Matrix animation and constant post-TRS bases require Viewer or explicit InterchangeWithMatrixSidecar intent.
///     The latter retains a standard bind pose and ordinary channels, with exact matrices in embedded versioned protocols.
/// </remarks>
public static class SceneGltfBuilder
{
    /// <summary>Validates and builds a graph while preserving exact node and mesh index identities.</summary>
    /// <param name="document">The immutable normalized source; no parser-owned buffers are changed.</param>
    /// <param name="intent">
    ///     Selects strict interchange, native viewer preservation, or explicit interchange with
    ///     embedded matrix-animation/transform-basis sidecars and a required standard bind pose.
    /// </param>
    /// <param name="cancellationToken">Cancellation observed during source validation and graph construction.</param>
    /// <returns>An owned graph for the shared exporter; complete glTF validation occurs during encoding.</returns>
    /// <exception cref="ArgumentNullException">The source document is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The export intent is unknown.</exception>
    /// <exception cref="InvalidDataException">
    ///     The source graph is inconsistent or source metadata collides with a reserved
    ///     key.
    /// </exception>
    /// <exception cref="NotSupportedException">A requested representation cannot preserve the authored data.</exception>
    /// <exception cref="OperationCanceledException">Cancellation is observed before construction finishes.</exception>
    public static GltfDocument Build(ModelDocument document, GltfExportIntent intent,
        CancellationToken cancellationToken = default)
    {
        return BuildCore(document, intent, false, cancellationToken);
    }

    /// <summary>Builds the existing viewer or interchange graph after certified lowering of retained Granny numeric channels.</summary>
    /// <param name="document">
    ///     The immutable source; all non-Granny scene resources, indices and sidecar channels remain
    ///     intact.
    /// </param>
    /// <param name="intent">
    ///     The same strict interchange, viewer or explicit matrix-sidecar policy accepted by
    ///     <see cref="Build" />.
    /// </param>
    /// <param name="cancellationToken">Cancels admission, curve lowering, metadata preparation and graph construction.</param>
    /// <returns>
    ///     An owned graph with exact source descriptors and scoped <see cref="GltfDocument.AnimationFidelity" />
    ///     evidence.
    /// </returns>
    /// <remarks>
    ///     This reuses the model writer's Granny conversion and budgets without applying its independent material,
    ///     geometry, coordinate or selection profile. Source units define the translation certificate; an absent unit
    ///     declaration retains the documented factor-one assumption. Other source interpolation and metadata remain
    ///     subject to the existing strict builder. A clip clock shared with non-Granny channels requires whole-clip
    ///     lowering and is explicitly refused here. No matrix clock is silently changed.
    /// </remarks>
    /// <exception cref="ArgumentNullException">The source is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The intent is unknown.</exception>
    /// <exception cref="InvalidDataException">The source is invalid or collides with reserved metadata.</exception>
    /// <exception cref="NotSupportedException">Conversion fidelity, a budget, or the selected representation is unsupported.</exception>
    /// <exception cref="OperationCanceledException">Cancellation prevents publication of the graph.</exception>
    public static GltfDocument BuildWithGrannyAnimation(ModelDocument document, GltfExportIntent intent,
        CancellationToken cancellationToken = default)
    {
        return ModelGltfGrannyScene.Build(document, intent, cancellationToken);
    }

    /// <summary>Builds a lowered model-writer graph using only its level-zero PNG images.</summary>
    /// <param name="document">The already lowered graph; admission and fidelity accounting belong to the model writer.</param>
    /// <param name="intent">The declared animation representation, validated by the same strict builder as legacy callers.</param>
    /// <param name="cancellationToken">Cancels validation and graph construction.</param>
    /// <param name="includeAnimations">
    ///     False when the model writer emits geometry and property channels together in original
    ///     clip order.
    /// </param>
    /// <returns>A graph without DDS mip alternatives; source PNG bytes and indexed bindings are preserved.</returns>
    /// <remarks>
    ///     This internal profile changes image representation only. The writer must remove unsampled source
    ///     content and account for omitted mip levels before calling it; it does not relax scene validation.
    /// </remarks>
    internal static GltfDocument BuildForModelWriter(ModelDocument document, GltfExportIntent intent,
        CancellationToken cancellationToken = default, bool includeAnimations = true)
    {
        return BuildCore(document, intent, true, cancellationToken, includeAnimations);
    }

    /// <summary>Shares all graph construction while allowing the model writer to exclude DDS mip alternatives.</summary>
    /// <param name="document">The immutable normalized graph, validated before any output construction.</param>
    /// <param name="intent">The supported animation representation.</param>
    /// <param name="pngOnly">Whether authored lower mips are retained only in the source document.</param>
    /// <param name="cancellationToken">Cancels validation and graph construction.</param>
    /// <param name="includeAnimations">
    ///     Whether to construct channels here; a writer that disables this owns complete channel
    ///     emission.
    /// </param>
    /// <returns>The complete owned graph with unchanged source indices.</returns>
    private static GltfDocument BuildCore(ModelDocument document, GltfExportIntent intent, bool pngOnly,
        CancellationToken cancellationToken, bool includeAnimations = true)
    {
        ArgumentNullException.ThrowIfNull(document);
        if (!Enum.IsDefined(intent))
        {
            throw new ArgumentOutOfRangeException(nameof(intent));
        }

        ModelGltfGranny2Admission.RequireSupported(document, cancellationToken);
        SceneValidation.ValidateWithVertexAttributes(document, cancellationToken);
        foreach (var mesh in document.Meshes)
        {
            foreach (var primitive in mesh.Primitives)
            {
                SceneGltfVertexAttributes.Validate(primitive, cancellationToken);
            }
        }

        ModelGltfAnimationMetadata.RequireLegacyAdmission(document, cancellationToken);
        if (intent == GltfExportIntent.Interchange &&
            document.Nodes.Any(static node => node.WorldComposition != SceneWorldComposition.Standard))
        {
            throw new NotSupportedException(
                "Explicit native world-composition arithmetic requires Viewer or InterchangeWithMatrixSidecar intent; standard glTF has no declared rounding bound.");
        }

        if (intent == GltfExportIntent.Interchange && document.Animations.Any(static animation =>
                animation.MatrixTracks.Count > 0 || animation.TransformBases.Count > 0))
        {
            throw new NotSupportedException(
                "Full matrix animation and post-TRS transform bases require Viewer or explicit InterchangeWithMatrixSidecar intent; strict interchange has no declared fallback.");
        }

        var model = CreateHierarchy(document, intent, cancellationToken);
        AddMaterials(model, document, pngOnly, cancellationToken);
        AddMeshes(model, document, cancellationToken);
        for (var index = 0; index < document.Nodes.Count; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (document.Nodes[index].MeshIndex is { } mesh)
            {
                model.LogicalNodes[index].Mesh = model.LogicalMeshes[mesh];
            }
        }

        SceneGltfSkinBuilder.AddSkins(model, document, cancellationToken);
        if (includeAnimations)
        {
            using var inputs = new SceneGltfAnimationInputs(model, cancellationToken);
            SceneGltfAnimationBuilder.AddAnimations(model, document, cancellationToken);
            AddPresentationAnimations(model, document, cancellationToken);
        }

        cancellationToken.ThrowIfCancellationRequested();
        return new GltfDocument(model, document.SourceFormat, document.Name, intent);
    }

    /// <summary>Uses the public schema reader for the small hierarchy so arbitrary source node order survives.</summary>
    /// <param name="document">The validated indexed source graph.</param>
    /// <param name="intent">
    ///     Only Viewer permits nonportable rest matrices in native metadata; both interchange modes require
    ///     standard rest transforms.
    /// </param>
    /// <param name="cancellationToken">Cancellation observed while copying hierarchy metadata.</param>
    /// <returns>The internal node/skin graph, whose mesh and accessor content is attached by the remaining build steps.</returns>
    private static ModelRoot CreateHierarchy(ModelDocument document, GltfExportIntent intent,
        CancellationToken cancellationToken)
    {
        var root = new JsonObject
        {
            ["asset"] = new JsonObject { ["version"] = "2.0" },
            ["scene"] = document.DefaultSceneIndex
        };
        if (document.Materials.Any(RequiresTextureTransform))
        {
            // Original UVs are retained, so a consumer must implement this extension to reproduce these bindings.
            root["extensionsUsed"] = new JsonArray("KHR_texture_transform");
            root["extensionsRequired"] = new JsonArray("KHR_texture_transform");
        }

        if (document.Samplers.Count > 0)
        {
            root["samplers"] = CreateSamplers(document, cancellationToken);
        }

        if (document.Cameras.Count > 0)
        {
            root["cameras"] = SceneGltfCameraBuilder.Create(document, cancellationToken);
        }

        var extras = CloneExtras(document.ExtrasJson);
        AddReserved(extras, "multitoolSceneSource", new JsonObject
        {
            ["format"] = document.SourceFormat,
            ["name"] = document.Name,
            ["identity"] = document.SourceIdentity
        });
        root["extras"] = extras;
        var nodes = new JsonArray();
        var extendedMatrices = new JsonArray();
        var hasWorldPolicies = false;
        for (var nodeIndex = 0; nodeIndex < document.Nodes.Count; nodeIndex++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var node = document.Nodes[nodeIndex];
            var item = new JsonObject { ["name"] = node.Name };
            JsonObject? nativeTransform = null;
            if (node.LocalTrs is { } transform)
            {
                item["translation"] = new JsonArray(transform.Translation.X, transform.Translation.Y,
                    transform.Translation.Z);
                item["rotation"] = new JsonArray(transform.Rotation.X, transform.Rotation.Y, transform.Rotation.Z,
                    transform.Rotation.W);
                item["scale"] = new JsonArray(transform.Scale.X, transform.Scale.Y, transform.Scale.Z);
            }
            else if (node.LocalTransform != Matrix4x4.Identity)
            {
                if (ModelGltfMatrixAdmission.IsValid(node.LocalTransform))
                {
                    item["matrix"] = MatrixJson(node.LocalTransform);
                }
                else
                {
                    if (intent != GltfExportIntent.Viewer)
                    {
                        throw new NotSupportedException(
                            "This authored local matrix requires affine lowering or the explicit viewer extension; the pinned glTF graph and validator cannot both retain it as a standard matrix.");
                    }

                    nativeTransform = new JsonObject
                        { ["node"] = nodeIndex, ["matrix"] = MatrixJson(node.LocalTransform) };
                }
            }

            if (node.WorldComposition != SceneWorldComposition.Standard)
            {
                nativeTransform ??= new JsonObject { ["node"] = nodeIndex };
                // A raw identity has no standard matrix field; preserve its matrix-only source representation.
                if (node.LocalTrs is null && node.LocalTransform == Matrix4x4.Identity)
                {
                    nativeTransform["matrix"] = MatrixJson(node.LocalTransform);
                }

                nativeTransform["worldComposition"] = "GRANNY1_PC53";
                hasWorldPolicies = true;
            }

            if (nativeTransform is not null)
            {
                extendedMatrices.Add(nativeTransform);
            }

            if (node.SkinIndex is { } skin)
            {
                item["skin"] = skin;
            }

            if (node.CameraIndex is { } camera)
            {
                item["camera"] = camera;
            }

            if (node.MorphWeights is { } weights)
            {
                var values = new JsonArray();
                foreach (var weight in weights)
                {
                    values.Add(JsonValue.Create(weight));
                }

                item["weights"] = values;
            }

            if (node.Children.Count > 0)
            {
                item["children"] = IntArray(node.Children);
            }

            if (CreateNodeExtras(node) is { } nodeExtras)
            {
                item["extras"] = nodeExtras;
            }

            nodes.Add(item);
        }

        if (nodes.Count > 0)
        {
            root["nodes"] = nodes;
        }

        if (extendedMatrices.Count > 0)
        {
            AddReserved(extras, "multitoolNodeMatrices",
                new JsonObject { ["version"] = hasWorldPolicies ? 2 : 1, ["nodes"] = extendedMatrices });
        }

        if (document.Skins.Count > 0)
        {
            root["skins"] = SceneGltfSkinBuilder.CreatePaletteMetadata(document, cancellationToken);
        }

        var scenes = new JsonArray();
        foreach (var scene in document.Scenes)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var item = new JsonObject { ["name"] = scene.Name };
            if (scene.RootNodeIndices.Count > 0)
            {
                item["nodes"] = IntArray(scene.RootNodeIndices);
            }

            if (scene.ExtrasJson is not null)
            {
                item["extras"] = CloneExtras(scene.ExtrasJson);
            }

            scenes.Add(item);
        }

        root["scenes"] = scenes;
        using var json = new MemoryStream(Encoding.UTF8.GetBytes(SceneJson.Serialize(root)));
        var context = ReadContext.Create(static _ =>
            throw new InvalidDataException("The hierarchy has no external resources."));
        // This trusted internal skeleton precedes mesh/accessor construction. Seeding
        // Node skin and complete morph overrides precede their referenced mesh data here.
        // GltfExporter validates the completed graph during final encoding.
        if (document.Skins.Count > 0 || document.Nodes.Any(static node => node.MorphWeights is { Count: > 0 }))
        {
            context.Validation = ValidationMode.Skip;
        }

        var model = context.ReadTextSchema2(json);
        for (var index = 0; index < document.Nodes.Count; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (document.Nodes[index].Visible)
            {
                continue;
            }

            model.LogicalNodes[index].SetVisibility(false);
            model.UseExtension(ModelGltfVisibilityChannels.ExtensionName, false);
        }

        cancellationToken.ThrowIfCancellationRequested();
        return model;
    }

    /// <summary>Seeds one sampler per source index so aliases and distinct equal-valued identities remain intact.</summary>
    /// <param name="document">The validated source sampling table, including explicit default-valued entries.</param>
    /// <param name="cancellationToken">Cancellation observed while copying each source sampler.</param>
    /// <returns>The source-ordered schema array consumed by every later material binding.</returns>
    /// <remarks>
    ///     Per-channel sampler factories can duplicate automatic filters or merge distinct source identities.
    ///     Seeding the existing graph retains exact identity without changing or normalizing the source table.
    /// </remarks>
    private static JsonArray CreateSamplers(ModelDocument document, CancellationToken cancellationToken)
    {
        var samplers = new JsonArray();
        foreach (var sampler in document.Samplers)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var item = new JsonObject { ["wrapS"] = (int)Wrap(sampler.WrapU), ["wrapT"] = (int)Wrap(sampler.WrapV) };
            if (sampler.MinFilter != SceneTextureFilter.Automatic)
            {
                item["minFilter"] = (int)MinFilter(sampler.MinFilter);
            }

            if (sampler.MagFilter != SceneTextureFilter.Automatic)
            {
                item["magFilter"] = (int)MagFilter(sampler.MagFilter);
            }

            AddSamplerAnisotropy(item, sampler);
            samplers.Add(item);
        }

        return samplers;
    }

    /// <summary>Retains raw-builder intent without presenting sampler metadata as supported filtering or certification.</summary>
    /// <param name="item">The sampler whose standard fields are already fixed; existing extras are preserved.</param>
    /// <param name="sampler">The original declared request, not a renderer's effective cap.</param>
    private static void AddSamplerAnisotropy(JsonObject item, SceneSampler sampler)
    {
        if (sampler.Anisotropy is not { } anisotropy)
        {
            return;
        }

        var extras = item["extras"] as JsonObject;
        if (extras is null)
        {
            if (item["extras"] is not null)
            {
                throw new InvalidDataException("Sampler extras must be an object before retaining anisotropy intent.");
            }

            extras = new JsonObject();
            item["extras"] = extras;
        }

        if (extras.ContainsKey("multitoolAnisotropy"))
        {
            throw new InvalidDataException("Sampler extras already contain the reserved multitoolAnisotropy member.");
        }

        extras["multitoolAnisotropy"] = new JsonObject
        {
            ["maximum"] = anisotropy.Maximum is { } maximum ? JsonValue.Create(maximum) : null,
            ["projection"] = JsonValue.Create("StandardSamplerOnly"),
            ["appearanceLoss"] = JsonValue.Create("Unbounded"),
            ["renderedFidelityQualified"] = JsonValue.Create(false),
            ["roundTripFidelityQualified"] = JsonValue.Create(false)
        };
    }

    /// <summary>Shares byte-identical encoded storage while preserving every image and independent sampling identity.</summary>
    /// <param name="model">The output graph, which receives source-ordered images and materials.</param>
    /// <param name="document">The validated source images, samplers and material bindings.</param>
    /// <param name="pngOnly">Excludes optional DDS alternatives while preserving level-zero PNG indices.</param>
    /// <param name="cancellationToken">Cancellation checked between images and materials.</param>
    private static void AddMaterials(ModelRoot model, ModelDocument document, bool pngOnly,
        CancellationToken cancellationToken)
    {
        var payloads = new SceneGltfImagePayloads();
        foreach (var source in document.Images)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var image = model.CreateImage(source.Name);
            image.Content = new MemoryImage(payloads.CopyOrReuse(source, cancellationToken));
            if (source.ExtrasJson is not null)
            {
                image.Extras = CloneExtras(source.ExtrasJson);
            }
        }

        // PNG image indices remain source ordered. DDS alternatives follow them and retain the original top PNG as fallback.
        var authoredImages = pngOnly
            ? new Image?[document.Images.Count]
            : AddAuthoredMipImages(model, document, payloads, cancellationToken);
        foreach (var source in document.Materials)
        {
            cancellationToken.ThrowIfCancellationRequested();
#pragma warning disable S1244 // Only the exact glTF default can be omitted without losing the authored scalar.
            if (source.ClearcoatNormalTexture is null && !source.ClearcoatNormalScale.Equals(1f))
            {
                throw new NotSupportedException(
                    "glTF cannot retain a nondefault clearcoat normal scale without its normal texture.");
            }
#pragma warning restore S1244
            var material = model.CreateMaterial(source.Name);
            if (source.Unlit)
            {
                material.InitializeUnlit();
            }
            else
            {
                // Preserve existing Lambert scalar-only export; explicit color always requires its extension.
                var hasSpecular = source.SpecularTexture is not null || source.SpecularColorTexture is not null ||
                                  source.SpecularColorFactor != Vector3.One ||
                                  (source.LightingModel == SceneLightingModel.MetallicRoughness &&
                                   source.SpecularFactor != 1);
                var hasTransmission = source.TransmissionFactor != 0 || source.TransmissionTexture is not null;
                var features = new List<string>(3);
                if (hasSpecular)
                {
                    features.Add("Specular");
                }

                if (hasTransmission)
                {
                    features.Add("Transmission");
                }

                if (source.HasClearcoat)
                {
                    features.Add("ClearCoat");
                }

                material.InitializePBRMetallicRoughness(features.ToArray());
                if (source.IndexOfRefraction != 1.5f)
                {
                    material.IndexOfRefraction = source.IndexOfRefraction;
                }

                var lighting = material.FindChannel("MetallicRoughness")!.Value;
                lighting.SetFactor("MetallicFactor", source.MetallicFactor);
                lighting.SetFactor("RoughnessFactor", source.RoughnessFactor);
                if (source.MetallicRoughnessTexture is { } lightingBinding)
                {
                    Bind(model, authoredImages, lighting, lightingBinding);
                }

                if (hasTransmission)
                {
                    var transmission = material.FindChannel("Transmission")!.Value;
                    transmission.SetFactor("TransmissionFactor", source.TransmissionFactor);
                    if (source.TransmissionTexture is { } transmissionBinding)
                    {
                        Bind(model, authoredImages, transmission, transmissionBinding);
                    }
                }

                if (source.NormalTexture is { } normalBinding)
                {
                    var normal = material.FindChannel("Normal")!.Value;
                    normal.SetFactor("NormalScale", source.NormalScale);
                    Bind(model, authoredImages, normal, normalBinding);
                }

                if (source.HasClearcoat)
                {
                    var coat = material.FindChannel("ClearCoat")!.Value;
                    coat.SetFactor("ClearCoatFactor", source.ClearcoatFactor);
                    if (source.ClearcoatTexture is { } coatBinding)
                    {
                        Bind(model, authoredImages, coat, coatBinding);
                    }

                    var coatRoughness = material.FindChannel("ClearCoatRoughness")!.Value;
                    coatRoughness.SetFactor("RoughnessFactor", source.ClearcoatRoughnessFactor);
                    if (source.ClearcoatRoughnessTexture is { } roughnessBinding)
                    {
                        Bind(model, authoredImages, coatRoughness, roughnessBinding);
                    }

                    if (source.ClearcoatNormalTexture is { } coatNormalBinding)
                    {
                        var coatNormal = material.FindChannel("ClearCoatNormal")!.Value;
                        coatNormal.SetFactor("NormalScale", source.ClearcoatNormalScale);
                        Bind(model, authoredImages, coatNormal, coatNormalBinding);
                    }
                }

                if (source.OcclusionTexture is { } occlusionBinding)
                {
                    var occlusion = material.FindChannel("Occlusion")!.Value;
                    occlusion.SetFactor("OcclusionStrength", source.OcclusionStrength);
                    Bind(model, authoredImages, occlusion, occlusionBinding);
                }

                if (hasSpecular)
                {
                    var specular = material.FindChannel("SpecularFactor")!.Value;
                    specular.SetFactor("SpecularFactor", source.SpecularFactor);
                    if (source.SpecularTexture is { } specularBinding)
                    {
                        Bind(model, authoredImages, specular, specularBinding);
                    }

                    var specularColor = material.FindChannel("SpecularColor")!.Value;
                    specularColor.Color = new Vector4(source.SpecularColorFactor, 1);
                    if (source.SpecularColorTexture is { } colorBinding)
                    {
                        Bind(model, authoredImages, specularColor, colorBinding);
                    }
                }

                if (source.EmissiveTexture is not null || source.EmissiveFactor != Vector3.Zero ||
                    source.EmissiveStrength != 1)
                {
                    var emissive = material.FindChannel("Emissive")!.Value;
                    emissive.Color = new Vector4(source.EmissiveFactor, 1);
                    emissive.SetFactor("EmissiveStrength", source.EmissiveStrength);
                    if (source.EmissiveTexture is { } emissiveBinding)
                    {
                        Bind(model, authoredImages, emissive, emissiveBinding);
                    }
                }
            }

            var color = material.FindChannel("BaseColor")!.Value;
            color.Color = source.BaseColor;
            if (source.Texture is { } binding)
            {
                Bind(model, authoredImages, color, binding);
            }

            material.Alpha = source.AlphaMode switch
            {
                SceneAlphaMode.Opaque => AlphaMode.OPAQUE,
                SceneAlphaMode.Mask => AlphaMode.MASK,
                SceneAlphaMode.Blend or SceneAlphaMode.Additive or SceneAlphaMode.Subtractive => AlphaMode.BLEND,
                _ => throw new InvalidDataException("Unsupported alpha mode.")
            };
            material.AlphaCutoff = source.AlphaCutoff;
            material.DoubleSided = source.DoubleSided;
            if (CreateMaterialExtras(source) is { } materialExtras)
            {
                material.Extras = materialExtras;
            }
        }
    }

    /// <summary>Appends DDS alternatives under a 512 MiB aggregate conversion working-payload ceiling.</summary>
    /// <param name="model">The graph already containing every original top PNG in source order.</param>
    /// <param name="document">The admitted source images and their optional authored lower levels.</param>
    /// <param name="payloads">Shares encoded storage only; image names, extras and fallback identities remain separate.</param>
    /// <param name="cancellationToken">Cancellation during decoding and bounded copies.</param>
    /// <returns>Source-indexed DDS alternatives, or null where the original PNG needs no alternative.</returns>
    /// <exception cref="InvalidDataException">Conversion exceeds its conservative working-payload ceiling.</exception>
    private static Image?[] AddAuthoredMipImages(ModelRoot model, ModelDocument document,
        SceneGltfImagePayloads payloads,
        CancellationToken cancellationToken)
    {
        var result = new Image?[document.Images.Count];
        var remaining = 512L * 1024 * 1024;
        Action<long> reserve = bytes =>
        {
            if (bytes < 0 || bytes > remaining)
            {
                throw new InvalidDataException("Authored DDS conversion exceeds its 512 MiB working-payload limit.");
            }

            remaining -= bytes;
        };
        for (var index = 0; index < document.Images.Count; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var source = document.Images[index];
            if (source.MipLevels.Count == 0)
            {
                continue;
            }

            var encoded = RgbaDdsMipChain.Encode(source, reserve, cancellationToken);
            var image = model.CreateImage(source.Name);
            image.Content = new MemoryImage(payloads.ReuseOwned(encoded, cancellationToken));
            if (source.ExtrasJson is not null)
            {
                image.Extras = CloneExtras(source.ExtrasJson);
            }

            result[index] = image;
        }

        return result;
    }

    /// <summary>Points one material channel at the image and sampler its binding names.</summary>
    /// <param name="model">The graph whose source-ordered logical images and samplers the binding indexes.</param>
    /// <param name="authoredImages">Optional DDS alternatives indexed by original image identity.</param>
    /// <param name="channel">The channel receiving the texture.</param>
    /// <param name="binding">The exact image and sampler indices, already validated to be in range.</param>
    private static void Bind(ModelRoot model, Image?[] authoredImages, MaterialChannel channel,
        SceneTextureBinding binding)
    {
        var gltfSampler = model.LogicalTextureSamplers[binding.SamplerIndex];
        var fallback = model.LogicalImages[binding.ImageIndex];
        var texture = authoredImages[binding.ImageIndex] is { } authored
            ? model.UseTexture(authored, fallback, gltfSampler)
            : model.UseTexture(fallback, gltfSampler);
        channel.SetTexture(binding.TextureCoordinateSet, texture);
        if (binding.Transform is { } transform)
        {
            channel.SetTransform(transform.Offset, transform.Scale, transform.Rotation,
                transform.TextureCoordinateOverride);
        }
    }

    /// <summary>Requires transform-aware consumers whenever the encoded binding cannot use its untouched UVs alone.</summary>
    /// <param name="material">The validated surface whose independent texture occurrences are inspected.</param>
    /// <returns>Whether SharpGLTF will emit at least one nondefault transform extension.</returns>
    /// <remarks>The pinned writer normalizes an explicit identity without an override to an absent extension.</remarks>
    private static bool RequiresTextureTransform(SceneMaterial material)
    {
        return EmitsTransform(material.Texture) || EmitsTransform(material.NormalTexture) ||
               EmitsTransform(material.OcclusionTexture) ||
               EmitsTransform(material.MetallicRoughnessTexture) || EmitsTransform(material.SpecularTexture) ||
               EmitsTransform(material.SpecularColorTexture) || EmitsTransform(material.EmissiveTexture) ||
               EmitsTransform(material.TransmissionTexture) || EmitsTransform(material.ClearcoatTexture) ||
               EmitsTransform(material.ClearcoatRoughnessTexture) || EmitsTransform(material.ClearcoatNormalTexture);
    }

    /// <summary>Matches the pinned writer's identity normalization while preserving an explicit coordinate override.</summary>
    /// <param name="binding">One exact image/sampler occurrence, or an absent map.</param>
    /// <returns>Whether its transform requires the extension object to be serialized.</returns>
    private static bool EmitsTransform(SceneTextureBinding? binding)
    {
        return binding?.Transform is { } transform &&
               (transform.Offset != Vector2.Zero || transform.Scale != Vector2.One || transform.Rotation != 0 ||
                transform.TextureCoordinateOverride is not null);
    }

    /// <summary>Creates one logical mesh per source index and retains ordered primitives and targets.</summary>
    /// <param name="model">The graph with source-ordered materials already installed.</param>
    /// <param name="document">The validated source meshes and their owned buffers.</param>
    /// <param name="cancellationToken">Cancellation observed during primitive and buffer construction.</param>
    /// <exception cref="InvalidDataException">Source extras use a reserved primitive or morph-name key.</exception>
    private static void AddMeshes(ModelRoot model, ModelDocument document, CancellationToken cancellationToken)
    {
        foreach (var source in document.Meshes)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var mesh = model.CreateMesh(source.Name);
            if (source.ExtrasJson is not null)
            {
                mesh.Extras = CloneExtras(source.ExtrasJson);
            }

            foreach (var primitive in source.Primitives)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (ModelGltfMaterials.ClearcoatBasisLimitation(document, primitive) is { } limitation)
                {
                    throw new NotSupportedException(limitation);
                }

                var output = mesh.CreatePrimitive();
                output.DrawPrimitiveType = PrimitiveType.TRIANGLES;
                if (primitive.MaterialIndex is { } material)
                {
                    output.Material = model.LogicalMaterials[material];
                }

                var extras = CloneExtras(primitive.ExtrasJson);
                AddReserved(extras, "multitoolPrimitiveName", JsonValue.Create(primitive.Name)!);
                if (primitive.MorphTargets.Count > 0)
                {
                    var names = new JsonArray();
                    foreach (var target in primitive.MorphTargets)
                    {
                        names.Add((JsonNode)target.Name);
                    }

                    AddReserved(extras, "multitoolMorphTargetNames", names);
                }

                output.Extras = extras;
                AddVertices(model, output, primitive, cancellationToken);
                SceneGltfVertexAttributes.Write(model, output, primitive, cancellationToken);
                SceneGltfSkinBuilder.AddInfluences(model, output, primitive, cancellationToken);
                AddIndices(model, output, primitive, cancellationToken);
                for (var target = 0; target < primitive.MorphTargets.Count; target++)
                {
                    var sourceTarget = primitive.MorphTargets[target];
                    var accessors = new Dictionary<string, Accessor>
                    {
                        ["POSITION"] = CreateMorphAccessor(model, sourceTarget.PositionDeltas, cancellationToken)
                    };
                    if (sourceTarget.NormalDeltas is { } normalDeltas)
                    {
                        accessors["NORMAL"] = CreateMorphAccessor(model, normalDeltas, cancellationToken);
                    }

                    if (sourceTarget.TangentDeltas is { } tangentDeltas)
                    {
                        accessors["TANGENT"] = CreateMorphAccessor(model, tangentDeltas, cancellationToken);
                    }

                    output.SetMorphTargetAccessors(target, accessors);
                }
            }

            if (source.Primitives[0].MorphTargets.Count > 0)
            {
                mesh.SetMorphWeights(source.MorphWeights ?? new float[source.Primitives[0].MorphTargets.Count]);
            }
        }
    }

    /// <summary>Writes one interleaved vertex buffer with explicit little-endian components.</summary>
    /// <param name="model">The graph that owns the encoded buffer.</param>
    /// <param name="output">The primitive receiving position, normal, color and UV attributes.</param>
    /// <param name="primitive">The validated source vertices and explicit color encoding.</param>
    /// <param name="cancellationToken">Cancellation checked every 1024 vertices.</param>
    /// <exception cref="OverflowException">The encoded buffer exceeds the managed array length domain.</exception>
    private static void AddVertices(ModelRoot model, MeshPrimitive output, ScenePrimitive primitive,
        CancellationToken cancellationToken)
    {
        var colorSize = primitive.ColorEncoding switch
        {
            SceneColorEncoding.UnsignedByteNormalized => 4,
            SceneColorEncoding.UnsignedShortNormalized => 8,
            SceneColorEncoding.FloatingPoint => 16,
            _ => throw new InvalidDataException("Unsupported vertex color encoding.")
        };
        // An authored tangent basis is appended after the texture coordinate rather than replacing any
        // attribute, so a primitive without one encodes byte-identically to before.
        var tangentOffset = 32 + colorSize;
        var tangents = primitive.Tangents;
        var stride = tangents is null ? tangentOffset : tangentOffset + 16;
        var bytes = new byte[checked(primitive.Vertices.Count * stride)];
        for (var index = 0; index < primitive.Vertices.Count; index++)
        {
            if ((index & 1023) == 0)
            {
                cancellationToken.ThrowIfCancellationRequested();
            }

            var vertex = primitive.Vertices[index];
            var destination = bytes.AsSpan(index * stride, stride);
            WriteVector3(destination, vertex.Position);
            WriteVector3(destination[12..], vertex.Normal);
            WriteColor(destination[24..], vertex.Color, primitive.ColorEncoding);
            BinaryPrimitives.WriteSingleLittleEndian(destination[(24 + colorSize)..], vertex.TexCoord.X);
            BinaryPrimitives.WriteSingleLittleEndian(destination[(28 + colorSize)..], vertex.TexCoord.Y);
            if (tangents is null)
            {
                continue;
            }

            var tangent = tangents.Values[index];
            var slot = destination[tangentOffset..];
            BinaryPrimitives.WriteSingleLittleEndian(slot, tangent.X);
            BinaryPrimitives.WriteSingleLittleEndian(slot[4..], tangent.Y);
            BinaryPrimitives.WriteSingleLittleEndian(slot[8..], tangent.Z);
            BinaryPrimitives.WriteSingleLittleEndian(slot[12..], tangent.W);
        }

        var view = model.UseBufferView(bytes, byteStride: stride, target: BufferMode.ARRAY_BUFFER);
        output.SetVertexAccessor("POSITION",
            VertexAccessor(model, view, 0, primitive.Vertices.Count, DimensionType.VEC3));
        if (primitive.NormalMode == SceneNormalMode.Vertex)
        {
            output.SetVertexAccessor("NORMAL",
                VertexAccessor(model, view, 12, primitive.Vertices.Count, DimensionType.VEC3));
        }

        var encoding = primitive.ColorEncoding switch
        {
            SceneColorEncoding.UnsignedByteNormalized => EncodingType.UNSIGNED_BYTE,
            SceneColorEncoding.UnsignedShortNormalized => EncodingType.UNSIGNED_SHORT,
            _ => EncodingType.FLOAT
        };
        output.SetVertexAccessor("COLOR_0", VertexAccessor(model, view, 24, primitive.Vertices.Count,
            DimensionType.VEC4, encoding, encoding != EncodingType.FLOAT));
        output.SetVertexAccessor("TEXCOORD_0", VertexAccessor(model, view, 24 + colorSize,
            primitive.Vertices.Count, DimensionType.VEC2));
        if (tangents is not null)
        {
            output.SetVertexAccessor("TANGENT", VertexAccessor(model, view, tangentOffset,
                primitive.Vertices.Count, DimensionType.VEC4));
        }

        AddTextureCoordinates(model, output, primitive, cancellationToken);
    }

    /// <summary>
    ///     Writes additional UV sets separately, retaining the original interleaved bytes and glTF's maximum vertex
    ///     stride.
    /// </summary>
    /// <param name="model">The graph owning each tightly packed coordinate buffer.</param>
    /// <param name="output">The primitive receiving consecutive TEXCOORD_1 and later attributes.</param>
    /// <param name="primitive">Validated immutable sets parallel to the original vertices.</param>
    /// <param name="cancellationToken">Cancellation checked for every set and each 1024 vertices.</param>
    /// <exception cref="OverflowException">An encoded coordinate buffer exceeds the managed array domain.</exception>
    private static void AddTextureCoordinates(ModelRoot model, MeshPrimitive output, ScenePrimitive primitive,
        CancellationToken cancellationToken)
    {
        for (var set = 0; set < primitive.AdditionalTextureCoordinates.Count; set++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var values = primitive.AdditionalTextureCoordinates[set].Values;
            var bytes = new byte[checked(values.Count * 8)];
            for (var index = 0; index < values.Count; index++)
            {
                if ((index & 1023) == 0)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                }

                BinaryPrimitives.WriteSingleLittleEndian(bytes.AsSpan(index * 8), values[index].X);
                BinaryPrimitives.WriteSingleLittleEndian(bytes.AsSpan(index * 8 + 4), values[index].Y);
            }

            var view = model.UseBufferView(bytes, byteStride: 8, target: BufferMode.ARRAY_BUFFER);
            output.SetVertexAccessor("TEXCOORD_" + (set + 1).ToString(CultureInfo.InvariantCulture),
                VertexAccessor(model, view, 0, values.Count, DimensionType.VEC2));
        }
    }

    /// <summary>Creates a typed view into already owned vertex bytes.</summary>
    /// <param name="model">The owning output graph.</param>
    /// <param name="view">The encoded vertex buffer view.</param>
    /// <param name="offset">The byte offset of the attribute within each vertex.</param>
    /// <param name="count">The number of vertices.</param>
    /// <param name="dimensions">The number and layout of components.</param>
    /// <param name="encoding">The stored component type.</param>
    /// <param name="normalized">Whether integer components represent normalized values.</param>
    /// <returns>The new accessor, without copying or reordering vertices.</returns>
    private static Accessor VertexAccessor(ModelRoot model, BufferView view, int offset, int count,
        DimensionType dimensions, EncodingType encoding = EncodingType.FLOAT, bool normalized = false)
    {
        var accessor = model.CreateAccessor();
        accessor.SetVertexData(view, offset, count, new AttributeFormat(dimensions, encoding, normalized));
        return accessor;
    }

    /// <summary>Writes the exact original triangle indices without builder-side welding or triangle filtering.</summary>
    /// <param name="model">The owning output graph.</param>
    /// <param name="output">The primitive receiving the index accessor.</param>
    /// <param name="primitive">The validated ordered triangle indices.</param>
    /// <param name="cancellationToken">Cancellation checked every 1024 indices in each pass.</param>
    /// <exception cref="OverflowException">The encoded index buffer exceeds the managed array length domain.</exception>
    private static void AddIndices(ModelRoot model, MeshPrimitive output, ScenePrimitive primitive,
        CancellationToken cancellationToken)
    {
        var shortIndices = UseShortIndices(primitive.Indices, cancellationToken);
        var size = shortIndices ? 2 : 4;
        var bytes = new byte[checked(primitive.Indices.Count * size)];
        for (var index = 0; index < primitive.Indices.Count; index++)
        {
            if ((index & 1023) == 0)
            {
                cancellationToken.ThrowIfCancellationRequested();
            }

            if (shortIndices)
            {
                BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(index * size), (ushort)primitive.Indices[index]);
            }
            else
            {
                BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(index * size), (uint)primitive.Indices[index]);
            }
        }

        var accessor = model.CreateAccessor();
        accessor.SetIndexData(model.UseBufferView(bytes, target: BufferMode.ELEMENT_ARRAY_BUFFER),
            0, primitive.Indices.Count,
            shortIndices ? IndexEncodingType.UNSIGNED_SHORT : IndexEncodingType.UNSIGNED_INT);
        output.SetIndexAccessor(accessor);
    }

    /// <summary>Reserves the component maximum for primitive restart as required by glTF 2.0.</summary>
    /// <param name="indices">Validated nonnegative vertex references.</param>
    /// <param name="cancellationToken">Cancellation checked every 1024 indices.</param>
    /// <returns>Whether every index fits below the reserved unsigned-short maximum.</returns>
    private static bool UseShortIndices(IReadOnlyList<int> indices, CancellationToken cancellationToken)
    {
        for (var index = 0; index < indices.Count; index++)
        {
            if ((index & 1023) == 0)
            {
                cancellationToken.ThrowIfCancellationRequested();
            }

            if (indices[index] >= ushort.MaxValue)
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Copies an authored position, normal or tangent delta domain in the same order as the rest geometry.</summary>
    /// <param name="model">The graph that owns the output buffer.</param>
    /// <param name="deltas">The validated vertex-parallel source deltas.</param>
    /// <param name="cancellationToken">Cancellation checked every 1024 deltas.</param>
    /// <returns>A three-component floating-point accessor retaining every delta.</returns>
    /// <exception cref="OverflowException">The encoded delta buffer exceeds the managed array length domain.</exception>
    private static Accessor CreateMorphAccessor(ModelRoot model, IReadOnlyList<Vector3> deltas,
        CancellationToken cancellationToken)
    {
        var bytes = new byte[checked(deltas.Count * 12)];
        for (var index = 0; index < deltas.Count; index++)
        {
            if ((index & 1023) == 0)
            {
                cancellationToken.ThrowIfCancellationRequested();
            }

            WriteVector3(bytes.AsSpan(index * 12), deltas[index]);
        }

        return VertexAccessor(model, model.UseBufferView(bytes, target: BufferMode.ARRAY_BUFFER),
            0, deltas.Count, DimensionType.VEC3);
    }

    /// <summary>Converts an explicit wrapping policy without a platform-dependent default.</summary>
    /// <param name="value">The source texture wrapping policy.</param>
    /// <returns>The corresponding glTF sampler policy.</returns>
    /// <exception cref="InvalidDataException">The source policy is unknown.</exception>
    private static TextureWrapMode Wrap(SceneTextureWrap value)
    {
        return value switch
        {
            SceneTextureWrap.Repeat => TextureWrapMode.REPEAT,
            SceneTextureWrap.ClampToEdge => TextureWrapMode.CLAMP_TO_EDGE,
            SceneTextureWrap.MirroredRepeat => TextureWrapMode.MIRRORED_REPEAT,
            _ => throw new InvalidDataException("Unsupported texture wrapping.")
        };
    }

    /// <summary>Retains explicit or consumer-default minification instead of introducing a new mip policy.</summary>
    /// <param name="value">The source minification filter.</param>
    /// <returns>The equivalent filter or the consumer default.</returns>
    /// <exception cref="InvalidDataException">The source filter is unknown.</exception>
    private static TextureMipMapFilter MinFilter(SceneTextureFilter value)
    {
        return value switch
        {
            SceneTextureFilter.Automatic => TextureMipMapFilter.DEFAULT,
            SceneTextureFilter.Nearest => TextureMipMapFilter.NEAREST,
            SceneTextureFilter.Linear => TextureMipMapFilter.LINEAR,
            SceneTextureFilter.NearestMipmapNearest => TextureMipMapFilter.NEAREST_MIPMAP_NEAREST,
            SceneTextureFilter.LinearMipmapNearest => TextureMipMapFilter.LINEAR_MIPMAP_NEAREST,
            SceneTextureFilter.NearestMipmapLinear => TextureMipMapFilter.NEAREST_MIPMAP_LINEAR,
            SceneTextureFilter.LinearMipmapLinear => TextureMipMapFilter.LINEAR_MIPMAP_LINEAR,
            _ => throw new InvalidDataException("Unsupported minification filter.")
        };
    }

    /// <summary>Retains explicit or consumer-default magnification.</summary>
    /// <param name="value">The source magnification filter.</param>
    /// <returns>The equivalent filter or the consumer default.</returns>
    /// <exception cref="InvalidDataException">The source filter is unknown.</exception>
    private static TextureInterpolationFilter MagFilter(SceneTextureFilter value)
    {
        return value switch
        {
            SceneTextureFilter.Automatic => TextureInterpolationFilter.DEFAULT,
            SceneTextureFilter.Nearest => TextureInterpolationFilter.NEAREST,
            SceneTextureFilter.Linear => TextureInterpolationFilter.LINEAR,
            _ => throw new InvalidDataException("Unsupported magnification filter.")
        };
    }

    /// <summary>Retains additive or subtractive RGB blending explicitly while preserving every source material metadata entry.</summary>
    /// <param name="material">The validated material with its exact source alpha policy.</param>
    /// <returns>Owned metadata, or null when an ordinary material has no source extras.</returns>
    /// <remarks>
    ///     The version-1 multitoolMaterialPresentation record of an Additive surface declares source-alpha/one RGB
    ///     addition, one/one alpha addition, enabled depth testing, disabled depth writes and an effect
    ///     pass after ordinary transparency. A Subtractive record differs in three fields: alphaMode
    ///     subtractive, colorOperation reverse-subtract (destination minus source) and sourceAlphaFactor
    ///     zero, so alpha keeps the destination. BLEND is the standard glTF fallback. The fallback alone
    ///     does not preserve the effect; compatible renderers must apply the recorded policy.
    /// </remarks>
    /// <exception cref="InvalidDataException">Source extras already occupy the presentation key.</exception>
    private static JsonObject? CreateMaterialExtras(SceneMaterial material)
    {
        if (material.AlphaMode is not (SceneAlphaMode.Additive or SceneAlphaMode.Subtractive))
        {
            return material.ExtrasJson is null ? null : CloneExtras(material.ExtrasJson);
        }

        var subtractive = material.AlphaMode == SceneAlphaMode.Subtractive;
        var extras = CloneExtras(material.ExtrasJson);
        AddReserved(extras, "multitoolMaterialPresentation", new JsonObject
        {
            ["version"] = 1,
            ["alphaMode"] = subtractive ? "subtractive" : "additive",
            ["sourceColorFactor"] = "source-alpha",
            ["destinationColorFactor"] = "one",
            ["colorOperation"] = subtractive ? "reverse-subtract" : "add",
            ["sourceAlphaFactor"] = subtractive ? "zero" : "one",
            ["destinationAlphaFactor"] = "one",
            ["alphaOperation"] = "add",
            ["depthTest"] = true,
            ["depthWrite"] = false,
            ["renderPass"] = "after-transparency",
            ["interchangeFallback"] = "BLEND"
        });
        return extras;
    }

    /// <summary>Retains explicit presentation clocks without creating invalid channel-free glTF animations.</summary>
    /// <param name="model">The output graph with existing source, standard animation and matrix metadata.</param>
    /// <param name="document">The validated source with exact clip indices and authored playback intervals.</param>
    /// <param name="cancellationToken">Cancellation observed before inspecting each source clip.</param>
    /// <remarks>
    ///     The reserved multitoolPresentationAnimations object uses version 1 and source-indexed clips
    ///     containing clip, name, duration and optional source extras. Equal names remain separate identities.
    ///     Standard and matrix channels retain their existing representation.
    /// </remarks>
    /// <exception cref="InvalidDataException">
    ///     A presentation clock lacks an explicit interval or source metadata occupies the
    ///     required key.
    /// </exception>
    private static void AddPresentationAnimations(ModelRoot model, ModelDocument document,
        CancellationToken cancellationToken)
    {
        JsonArray? clips = null;
        for (var index = 0; index < document.Animations.Count; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var source = document.Animations[index];
            if (source.MorphTracks.Count > 0 || source.TransformTracks.Count > 0 || source.MatrixTracks.Count > 0 ||
                source.TransformBases.Count > 0)
            {
                continue;
            }

            var duration = source.DurationSeconds ??
                           throw new InvalidDataException(
                               "A presentation animation requires an explicit playback interval.");
            var clip = new JsonObject { ["clip"] = index, ["name"] = source.Name, ["duration"] = duration };
            if (source.ExtrasJson is not null)
            {
                clip["extras"] = CloneExtras(source.ExtrasJson);
            }

            (clips ??= new JsonArray()).Add(clip);
        }

        if (clips is null)
        {
            return;
        }

        var extras = model.Extras?.AsObject() ?? new JsonObject();
        AddReserved(extras, "multitoolPresentationAnimations", new JsonObject { ["version"] = 1, ["clips"] = clips });
        model.Extras = extras;
    }

    /// <summary>Preserves source extras and records rendering effects that standard glTF cannot express.</summary>
    /// <param name="node">The indexed source node whose metadata and presentation are retained independently.</param>
    /// <returns>Owned metadata, or null when the source has neither extras nor nondefault presentation.</returns>
    /// <remarks>
    ///     The reserved multitoolNodePresentation object uses version 1, an isSky Boolean and invariant
    ///     billboard values none, axial-y or camera-plane. Optional flipbook metadata retains groupIdentity,
    ///     frameIndex, frameCount and the authored double-precision periodSeconds. It describes rendering behavior rather than
    ///     baking a particular camera's orientation into the authored node transform.
    /// </remarks>
    /// <exception cref="InvalidDataException">
    ///     An authored effect collides with the reserved metadata key or uses an unknown
    ///     mode.
    /// </exception>
    private static JsonObject? CreateNodeExtras(SceneNode node)
    {
        if (node.Presentation is not { } presentation ||
            (!presentation.IsSky && presentation.Billboard == SceneBillboardMode.None && presentation.Flipbook is null))
        {
            return node.ExtrasJson is null ? null : CloneExtras(node.ExtrasJson);
        }

        var extras = CloneExtras(node.ExtrasJson);
        var rendering = new JsonObject
        {
            ["version"] = 1,
            ["isSky"] = presentation.IsSky,
            ["billboard"] = presentation.Billboard switch
            {
                SceneBillboardMode.None => "none",
                SceneBillboardMode.AxialY => "axial-y",
                SceneBillboardMode.CameraPlane => "camera-plane",
                _ => throw new InvalidDataException("Unsupported node billboard mode.")
            }
        };
        if (presentation.Flipbook is { } flipbook)
        {
            rendering["flipbook"] = new JsonObject
            {
                ["groupIdentity"] = flipbook.GroupIdentity,
                ["frameIndex"] = flipbook.FrameIndex,
                ["frameCount"] = flipbook.FrameCount,
                ["periodSeconds"] = flipbook.PeriodSeconds
            };
        }

        AddReserved(extras, "multitoolNodePresentation", rendering);
        return extras;
    }

    /// <summary>Creates independent mutable output metadata from the immutable source representation.</summary>
    /// <param name="json">Validated object JSON, or null for empty metadata.</param>
    /// <returns>A new mutable JSON object with no source-owned nodes.</returns>
    private static JsonObject CloneExtras(string? json)
    {
        return json is null ? new JsonObject() : JsonNode.Parse(json)!.AsObject();
    }

    /// <summary>Refuses to overwrite application data with a shared metadata key.</summary>
    /// <param name="extras">The output metadata object.</param>
    /// <param name="key">The reserved key to install.</param>
    /// <param name="value">The unattached metadata value transferred to this object.</param>
    /// <exception cref="InvalidDataException">The key is already present.</exception>
    private static void AddReserved(JsonObject extras, string key, JsonNode value)
    {
        if (extras.ContainsKey(key))
        {
            throw new InvalidDataException($"Source extras already contain reserved key '{key}'.");
        }

        extras.Add(key, value);
    }

    /// <summary>Copies exact integer references into the graph seed without serializer reflection.</summary>
    /// <param name="values">The finite ordered references to enumerate once.</param>
    /// <returns>A newly owned array preserving the original reference order.</returns>
    private static JsonArray IntArray(IEnumerable<int> values)
    {
        var array = new JsonArray();
        foreach (var value in values)
        {
            array.Add((JsonNode)value);
        }

        return array;
    }

    /// <summary>Preserves row-vector matrix component order in glTF's column-major JSON convention.</summary>
    /// <param name="matrix">The finite affine source matrix.</param>
    /// <returns>All 16 original components in serialized order.</returns>
    private static JsonArray MatrixJson(Matrix4x4 matrix)
    {
        return new JsonArray(matrix.M11, matrix.M12, matrix.M13, matrix.M14,
            matrix.M21, matrix.M22, matrix.M23, matrix.M24,
            matrix.M31, matrix.M32, matrix.M33, matrix.M34,
            matrix.M41, matrix.M42, matrix.M43, matrix.M44);
    }

    /// <summary>Writes three IEEE single-precision components in little-endian order.</summary>
    /// <param name="destination">A writable span containing at least 12 bytes.</param>
    /// <param name="value">The exact source components.</param>
    private static void WriteVector3(Span<byte> destination, Vector3 value)
    {
        BinaryPrimitives.WriteSingleLittleEndian(destination, value.X);
        BinaryPrimitives.WriteSingleLittleEndian(destination[4..], value.Y);
        BinaryPrimitives.WriteSingleLittleEndian(destination[8..], value.Z);
    }

    /// <summary>Quantizes only when the adapter explicitly requests normalized integer colors.</summary>
    /// <param name="destination">A writable span sized for the selected four-component encoding.</param>
    /// <param name="color">The validated source RGBA components.</param>
    /// <param name="encoding">The source-selected normalized integer or floating-point encoding.</param>
    private static void WriteColor(Span<byte> destination, Vector4 color, SceneColorEncoding encoding)
    {
        Span<float> values = [color.X, color.Y, color.Z, color.W];
        for (var index = 0; index < values.Length; index++)
        {
            switch (encoding)
            {
                case SceneColorEncoding.UnsignedByteNormalized:
                    destination[index] = (byte)MathF.Round(values[index] * byte.MaxValue);
                    break;
                case SceneColorEncoding.UnsignedShortNormalized:
                    BinaryPrimitives.WriteUInt16LittleEndian(destination[(index * 2)..],
                        (ushort)MathF.Round(values[index] * ushort.MaxValue));
                    break;
                default:
                    BinaryPrimitives.WriteSingleLittleEndian(destination[(index * 4)..], values[index]);
                    break;
            }
        }
    }
}
