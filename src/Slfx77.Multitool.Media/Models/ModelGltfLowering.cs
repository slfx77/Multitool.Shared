// SPDX-License-Identifier: 0BSD

using System.Collections.ObjectModel;
using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Composes admitted source geometry, images and presentation into the strict builder's document.</summary>
internal static class ModelGltfLowering
{
    /// <summary>Prepares selected content without changing source indices used by animation or mutating the input.</summary>
    /// <param name="plan">The exact source-bound writer admission.</param>
    /// <param name="maximumImageWorkingBytes">The aggregate source and image-processing budget.</param>
    /// <param name="token">Cancels between conversions and source-copy iterations.</param>
    /// <returns>A derived ordinary document and completely resolved original-index fidelity rows.</returns>
    /// <exception cref="NotSupportedException">A required feature or pixel conversion is unsupported.</exception>
    /// <exception cref="InvalidDataException">Content, memory admission or feature accounting fails.</exception>
    internal static ModelGltfLoweringResult Apply(ModelGlbPlan plan, long maximumImageWorkingBytes,
        CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        SceneValidation.RequirePreparedMaterials(plan.Document, token);
        if (!plan.IsSupported)
        {
            throw new NotSupportedException(string.Join(" ", plan.Limitations));
        }

        var source = plan.Document;
        var layered = ModelGltfLayers.Apply(source, plan.Layers, token);
        var fidelity = new ModelGltfFidelityResolution(plan.Fidelity, token);
        var images = new ModelGltfImageWorkspace(plan, maximumImageWorkingBytes, token);
        try
        {
            images.PrepareImages(token);
            foreach (var row in images.Fidelity)
            {
                fidelity.Replace(row);
            }

            var materials = Materials(plan, images, fidelity, token);
            var meshes = Meshes(plan, images, fidelity, token);
            ModelGltfBlendPreparation.Apply(plan, materials, meshes, images, fidelity, token);
            var skinMap = new int[source.Skins.Count];
            Array.Fill(skinMap, -1);
            var skins = Skins(plan, skinMap, token);
            var nodes = Nodes(layered, plan.Granny2StaticDestination ?? layered, plan.Draw, skinMap,
                plan.HierarchyProof is not null, plan.LinearRestTargets, token);
            var resources = ModelGltfResources.Compact(materials, images.OutputImages, source.Samplers, token);
            ResolveImageRetention(plan, images, resources.Images, fidelity, token);
            var animations = Animations(plan, token, out var preparedSources);
            var derived = new ModelDocument(source.SourceFormat, source.Name, Scenes(layered, token), nodes, meshes,
                resources.Materials, resources.Images, resources.Samplers,
                animations,
                layered.DefaultSceneIndex, source.SourceIdentity, skins: skins,
                units: source.Units, sourceBasis: source.SourceBasis, palettes: source.Palettes,
                cameras: source.Cameras) { SourceProvenance = source.SourceProvenance };
            if (plan.AffineNodes.Count != 0)
            {
                var affine = ModelGltfAffineLowering.Apply(derived, plan.AffineNodes, token);
                var error = ModelGltfAffineMeasurement.Measure(derived, affine,
                    plan.Coordinates.RoundedFactor!.Value, token);
                if (error > 0.0005 * plan.Options.Scale)
                {
                    throw new InvalidDataException("Affine helper rounding exceeds the static output-position budget.");
                }

                fidelity.Replace(ModelGltfAffineLowering.PositionRow(plan.Options, error));
                derived = affine;
            }

            derived = ModelGltfCoordinates.Apply(derived, plan.Coordinates, token);
            derived = ModelGltfReflectedFaces.Apply(source, derived, plan.Draw, fidelity, token);
            var properties = ModelGltfPropertyChannels.Lower(plan, token);
            var visibility = ModelGltfVisibilityChannels.Lower(plan, token);
            var animationMap = ModelGltfAnimationMap.Create(source.Animations.Count, preparedSources,
                properties.Select(static channel => channel.SourceAnimation)
                    .Concat(visibility.Select(static channel => channel.SourceAnimation)), token);
            // Native Granny 2 clips were lowered above from their planned native-key factors and keep those keys:
            // no clip is proved or refined here. The saved file is sampled against the source before publication.
            if (plan.Granny2StaticDestination is not null)
            {
                var completed = ModelGltfGranny2DestinationCompletion.Apply(plan, derived, animationMap, token);
                derived = completed.Document;
                foreach (var row in completed.Rows)
                {
                    fidelity.Replace(row);
                }
            }

            var prepared =
                new ModelGltfLoweringResult(derived, fidelity.Complete(token), properties, visibility, animationMap)
                {
                    GrannySrt = plan.GrannySrt,
                    SourceDocument = source,
                    SkinSourceIndices = Array.AsReadOnly(Enumerable.Range(0, skinMap.Length)
                        .Where(index => skinMap[index] >= 0).ToArray())
                };
            prepared = ModelGltfExclusiveMorphTimeline.Apply(source, plan.Layers, prepared, token);
            SceneValidation.ValidateWithVertexAttributes(prepared.Document, token);
            prepared.AnimationMap.RequireCounts(source.Animations.Count, prepared.Document.Animations.Count);
            return prepared;
        }
        finally
        {
            images.ReleasePixels();
        }
    }

    /// <summary>Accounts for original prepared PNGs replaced in every final sampled occurrence.</summary>
    /// <param name="plan">The exact original image domain and initial output mapping.</param>
    /// <param name="prepared">The initial PNGs, material replacements and their source contribution records.</param>
    /// <param name="retained">The final sampled images whose immutable object identities remain unchanged.</param>
    /// <param name="fidelity">Receives a conversion row when no byte-identical initial PNG survives.</param>
    /// <param name="token">Cancels final image traversal.</param>
    private static void ResolveImageRetention(ModelGlbPlan plan, ModelGltfImageWorkspace prepared,
        IReadOnlyList<SceneImage> retained, ModelGltfFidelityResolution fidelity, CancellationToken token)
    {
        var remaining = new HashSet<SceneImage>(ReferenceEqualityComparer.Instance);
        foreach (var image in retained)
        {
            token.ThrowIfCancellationRequested();
            remaining.Add(image);
        }

        foreach (var original in plan.Draw.UsedImageIndices)
        {
            token.ThrowIfCancellationRequested();
            if (remaining.Contains(prepared.OutputImages[plan.Draw.ImageMap[original]]))
            {
                continue;
            }

            var derived = prepared.HasDerivedOutput(original);
            fidelity.Replace(new ModelFidelityRow(new SceneElementRef(SceneElementKind.Image, original), "pixels",
                derived ? ModelFidelityOutcome.Converted : ModelFidelityOutcome.Dropped,
                derived ? "image.only-derived-output" : "image.eliminated-by-blend",
                derived
                    ? "Every final sampled occurrence uses a material-specific prepared image. The initial PNG is omitted after resource compaction; byte-identical source PNG preservation is not claimed. Exact channel changes are reported on the consuming materials."
                    : "The prepared blend has no sampled contribution from this original image. Its pixels are omitted from the output, not represented by a derived replacement."));
        }
    }

    /// <summary>Applies admitted materials and any required normal-image conversion once per original material.</summary>
    /// <param name="plan">The original ordered material selection.</param>
    /// <param name="images">The shared bounded image workspace.</param>
    /// <param name="fidelity">Receives resolved normal-processing evidence.</param>
    /// <param name="token">Cancels processing between materials.</param>
    /// <returns>Portable materials in the draw plan's output order.</returns>
    private static List<SceneMaterial> Materials(ModelGlbPlan plan, ModelGltfImageWorkspace images,
        ModelGltfFidelityResolution fidelity, CancellationToken token)
    {
        var result = new List<SceneMaterial>(plan.Draw.UsedMaterialIndices.Count);
        foreach (var index in plan.Draw.UsedMaterialIndices)
        {
            token.ThrowIfCancellationRequested();
            var material = plan.Materials[index];
            int? normalIndex = null;
            if (material.NormalMapPlan is { RequiresPixelChanges: true } normal)
            {
                var prepared = images.AddPreparedNormal(normal, token);
                normalIndex = prepared.OutputImageIndex;
                foreach (var row in prepared.Fidelity)
                {
                    fidelity.Replace(row);
                }
            }

            int? scalarIndex = null;
            if (material.ScalarAlphaPlan is { } scalar)
            {
                var prepared = images.AddPreparedScalar(scalar, token);
                scalarIndex = prepared.OutputImageIndex;
                fidelity.Replace(prepared.Fidelity);
            }

            result.Add(ModelGltfMaterials.Apply(material, images.ImageMapRemap, normalIndex, token, scalarIndex));
        }

        return result;
    }

    /// <summary>Composes each selected primitive and remaps only its material identity.</summary>
    /// <param name="plan">The source geometry and resource selection.</param>
    /// <param name="images">Provides independently cached base-color pixels for stored-value measurements.</param>
    /// <param name="fidelity">Receives exact source-feature results.</param>
    /// <param name="token">Cancels per primitive and inside geometry conversion.</param>
    /// <returns>Reusable meshes retaining morph domains and complete original influence buffers.</returns>
    private static List<SceneMesh> Meshes(ModelGlbPlan plan, ModelGltfImageWorkspace images,
        ModelGltfFidelityResolution fidelity, CancellationToken token)
    {
        var result = new List<SceneMesh>(plan.Draw.UsedMeshIndices.Count);
        foreach (var meshIndex in plan.Draw.UsedMeshIndices)
        {
            token.ThrowIfCancellationRequested();
            var mesh = (plan.Granny2StaticDestination ?? plan.Document).Meshes[meshIndex];
            var primitives = new List<ScenePrimitive>();
            foreach (var primitiveIndex in plan.Draw.KeptPrimitiveIndices[meshIndex])
            {
                token.ThrowIfCancellationRequested();
                var original = mesh.Primitives[primitiveIndex];
                var target = new SceneElementRef(SceneElementKind.Primitive, meshIndex, primitiveIndex);
                var reverse = ModelGltfWinding.RequiresReversal(plan.Document, original);
                // The same document overload as admission: the consuming material decides tangent omission, and this
                // call writes the unit COLOR_0 alpha on which the material plan's vertex-alpha promise depends.
                var prepared = ModelGltfPrimitives.Apply(plan.Document, original, target,
                    plan.Coordinates.RequestedFactor, reverse,
                    plan.SignedLanes.GetValueOrDefault((meshIndex, primitiveIndex)), token);
                foreach (var row in prepared.Fidelity)
                {
                    fidelity.Replace(ModelGltfWinding.Classify(row, reverse));
                }

                var shading = Shading(original, target, plan, images, token);
                if (shading is not null)
                {
                    fidelity.Replace(shading);
                }

                var value = prepared.Primitive;
                var material = value.MaterialIndex is { } index ? (int?)plan.Draw.MaterialMap[index] : null;
                primitives.Add(new ScenePrimitive(value.Name, value.Vertices,
                    ModelGltfWinding.Indices(value.Indices, reverse, token), material,
                    value.ColorEncoding, value.MorphTargets, value.ExtrasJson, value.SkinInfluences,
                    value.Tangents, value.AdditionalTextureCoordinates,
                    value.NormalMode) { Attributes = value.Attributes });
            }

            result.Add(new SceneMesh(mesh.Name, primitives, morphWeights: mesh.MorphWeights));
        }

        return result;
    }

    /// <summary>Resolves stored-value color multiplication without substituting white for unavailable texture pixels.</summary>
    /// <param name="primitive">The original primitive retaining its declared primary stream.</param>
    /// <param name="target">Its exact source identity.</param>
    /// <param name="plan">The source material and image metadata.</param>
    /// <param name="images">The bounded pixel workspace.</param>
    /// <param name="token">Cancels sampling and comparison.</param>
    /// <returns>The scoped result, or null for legacy colors with no source transfer declaration.</returns>
    private static ModelFidelityRow? Shading(ScenePrimitive primitive, SceneElementRef target, ModelGlbPlan plan,
        ModelGltfImageWorkspace images, CancellationToken token)
    {
        if (primitive.PrimaryColorAttributeIndex is not { } colorIndex)
        {
            return null;
        }

        if (ModelGltfMaterials.WritesUnitVertexColor(plan.Document, primitive.MaterialIndex))
        {
            return new ModelFidelityRow(target, ModelGltfVertexColors.ShadingFeatureId, ModelFidelityOutcome.Exact,
                "colors.shading-ignored",
                "The consuming material ignores vertex RGB and does not use vertex alpha for opacity. Output COLOR_0 is neutral RGBA one; no source vertex-color multiplication is performed or claimed. Source-value omission is reported separately by vertex-colors/ignored.");
        }

        if (primitive.Attributes[colorIndex].ColorSpace == SceneColorSpace.Linear)
        {
            return ModelGltfVertexShading.Apply(primitive, null, target, token);
        }

        var binding = primitive.MaterialIndex is { } materialIndex
            ? plan.Materials[materialIndex].PortableMaterial.Texture
            : null;
        if (binding is not { } texture)
        {
            return ModelGltfVertexShading.Apply(primitive, null, target, token);
        }

        if (plan.Document.Images[texture.ImageIndex].Source is { } sourceImage &&
            sourceImage.Descriptor.ColorSpace != SceneColorSpace.Srgb)
        {
            return new ModelFidelityRow(target, ModelGltfVertexColors.ShadingFeatureId, ModelFidelityOutcome.Degraded,
                "colors.shading-texture-space-unresolved",
                "The original texture does not declare sRGB samples. No gamma-space multiplication measurement or texture-space equivalence is asserted.");
        }

        var pixels = images.GetPixels(texture.ImageIndex, token);
        if (pixels is null)
        {
            return new ModelFidelityRow(target, ModelGltfVertexColors.ShadingFeatureId, ModelFidelityOutcome.Degraded,
                "colors.shading-pixels-unavailable",
                "The base-color image remains at its original encoded precision. Stored-value multiplication was not measured because RGBA8 preparation is unsupported; a white substitute is not used.");
        }

        return ModelGltfVertexShading.Apply(primitive, pixels, target, token);
    }

    /// <summary>Retains only palettes bound by selected draw nodes and makes joint-local identity binds explicit.</summary>
    /// <param name="plan">The source and selected node meshes.</param>
    /// <param name="map">Receives original-to-output skin indices; unbound skins retain minus one.</param>
    /// <param name="token">Cancels node and palette traversal.</param>
    /// <returns>Skins preserving joint node identities, palette order and authored matrices.</returns>
    private static List<SceneSkin> Skins(ModelGlbPlan plan, int[] map, CancellationToken token)
    {
        var used = new bool[map.Length];
        for (var index = 0; index < plan.Document.Nodes.Count; index++)
        {
            token.ThrowIfCancellationRequested();
            if (plan.Draw.NodeMeshIndices[index] is not null && plan.Document.Nodes[index].SkinIndex is { } skin)
            {
                used[skin] = true;
            }

            if (plan.Draw.NodeMeshIndices[index] is not null &&
                plan.Document.Nodes[index].RigidSkinBinding is { } rigid)
            {
                used[rigid.SkinIndex] = true;
            }
        }

        var result = new List<SceneSkin>();
        for (var index = 0; index < map.Length; index++)
        {
            token.ThrowIfCancellationRequested();
            if (!used[index])
            {
                continue;
            }

            map[index] = result.Count;
            var source = plan.Document.Skins[index];
            IEnumerable<Matrix4x4> matrices = source.InverseBindMatrices;
            if (source.BindMode == SceneSkinBindMode.JointLocalIdentity && source.InverseBindMatrices.Count == 0)
            {
                matrices = Enumerable.Repeat(Matrix4x4.Identity, source.JointNodeIndices.Count);
            }

            result.Add(new SceneSkin(source.Name, source.JointNodeIndices, matrices, source.SkeletonRootNodeIndex));
        }

        return result;
    }

    /// <summary>Copies static node presentation while retaining exact node indices and authored TRS versus matrix form.</summary>
    /// <param name="layered">The source hierarchy after admitted visibility selection.</param>
    /// <param name="representation">Same-index node representations; selected children remain owned by the layer result.</param>
    /// <param name="draw">The compact output mesh bindings.</param>
    /// <param name="skins">The compact output skin bindings.</param>
    /// <param name="standardHierarchy">Whether completed hierarchy evidence permits the ordinary destination policy.</param>
    /// <param name="linearTargets">Linear-slot nodes written as their reported components.</param>
    /// <param name="token">Cancels copying between nodes.</param>
    /// <returns>
    ///     Nodes without already-accounted source roles or presentation extensions; camera placement metadata remains
    ///     intact. A linear-slot target becomes its stored translation and scale bits with the slot's polar rotation
    ///     (<see cref="SceneLinearRestFidelity.WrittenComponents" />), which its linear-rest rows report; any other
    ///     linear-slot node keeps its exact matrix.
    /// </returns>
    private static IEnumerable<SceneNode> Nodes(ModelDocument layered, ModelDocument representation,
        ModelGltfDrawPlan draw, int[] skins, bool standardHierarchy, IReadOnlyList<int> linearTargets,
        CancellationToken token)
    {
        var targets = new HashSet<int>(linearTargets);
        for (var index = 0; index < layered.Nodes.Count; index++)
        {
            token.ThrowIfCancellationRequested();
            var node = representation.Nodes[index];
            var children = layered.Nodes[index].Children;
            var mesh = draw.NodeMeshIndices[index];
            var skin = mesh is not null && node.SkinIndex is { } oldSkin ? (int?)skins[oldSkin] : null;
            if (node.RigidSkinBinding is { } retained && (mesh is null || skins[retained.SkinIndex] < 0))
            {
                throw new NotSupportedException(
                    "A retained rigid palette binding cannot lose its mesh or referenced skin before transform lowering.");
            }

            var rigid = node.RigidSkinBinding is { } binding
                ? new SceneRigidSkinBinding(skins[binding.SkinIndex], binding.JointIndex)
                : null;
            var weights = mesh is not null ? node.MorphWeights : null;
            var extras = node.CameraIndex is not null ? node.ExtrasJson : null;
            if (node.Granny2Transform is { } granny2)
            {
                yield return new SceneNode(node.Name, granny2, children, mesh, extras, skin,
                    morphWeights: weights, cameraIndex: node.CameraIndex)
                {
                    Visible = node.Visible, RestPoseProvenance = node.RestPoseProvenance,
                    WorldComposition = node.WorldComposition, RigidSkinBinding = rigid
                };
                continue;
            }

            var composition = standardHierarchy ? SceneWorldComposition.Standard : node.WorldComposition;
            if (targets.Contains(index) && node.LocalLinearTrs is { } linear)
            {
                yield return new SceneNode(node.Name, SceneLinearRestFidelity.WrittenComponents(linear), children, mesh,
                        extras, skin, morphWeights: weights, cameraIndex: node.CameraIndex)
                    { Visible = node.Visible, WorldComposition = composition, RigidSkinBinding = rigid };
                continue;
            }

            yield return node.LocalTrs is { } trs
                ? new SceneNode(node.Name, trs, children, mesh, extras, skin,
                        morphWeights: weights, cameraIndex: node.CameraIndex)
                    { Visible = node.Visible, WorldComposition = composition, RigidSkinBinding = rigid }
                : new SceneNode(node.Name, node.LocalTransform, children, mesh, extras, skin,
                        morphWeights: weights, cameraIndex: node.CameraIndex)
                    { Visible = node.Visible, WorldComposition = composition, RigidSkinBinding = rigid };
        }
    }

    /// <summary>Copies scene names and selected roots without unbounded source metadata.</summary>
    /// <param name="source">The selected scene definitions.</param>
    /// <param name="token">Cancels scene traversal.</param>
    /// <returns>The same ordered scene membership with ordinary metadata only.</returns>
    private static IEnumerable<SceneDefinition> Scenes(ModelDocument source, CancellationToken token)
    {
        foreach (var scene in source.Scenes)
        {
            token.ThrowIfCancellationRequested();
            yield return new SceneDefinition(scene.Name, scene.RootNodeIndices);
        }
    }

    /// <summary>Retains admitted standard channels and authored durations without clip extras.</summary>
    /// <param name="plan">
    ///     The original animation domain whose unsupported extensions were rejected in planning, its reported static
    ///     exclusive-layer morph omissions, completed helper channels retaining exact original clip identities, the same
    ///     rounded translation-unit factor used during admission and the planned reflected linear-slot scale keys.
    /// </param>
    /// <param name="token">Cancels clip copying.</param>
    /// <param name="preparedSources">Original source indices in the returned standard-object order.</param>
    /// <returns>Clips sharing immutable channel payloads with unchanged node targets.</returns>
    private static ReadOnlyCollection<SceneAnimation> Animations(ModelGlbPlan plan, CancellationToken token,
        out IReadOnlyList<int> preparedSources)
    {
        var source = plan.Document;
        var result = new List<SceneAnimation>();
        var sources = new List<int>();
        for (var index = 0; index < source.Animations.Count; index++)
        {
            token.ThrowIfCancellationRequested();
            var animation = source.Animations[index];
            // Source-only declarations remain root metadata; an empty standard animation is not a carrier.
            var selected = ModelGltfExclusiveMorphs.Filter(animation, plan.Layers, token);
            if (!ModelGltfTransformChannels.HasStandardPlayback(selected, token))
            {
                continue;
            }

            var prepared = Animation(plan, index, plan.GrannySrt, token);
            if (prepared.MorphTracks.Count == 0 && prepared.TransformTracks.Count == 0)
            {
                throw new InvalidDataException("An admitted standard clip produced no prepared playback channels.");
            }

            result.Add(prepared);
            sources.Add(index);
        }

        token.ThrowIfCancellationRequested();
        preparedSources = sources.AsReadOnly();
        return result.AsReadOnly();
    }

    /// <summary>Emits one original clip through the existing shared channel lowerers using its final factor owner.</summary>
    private static SceneAnimation Animation(ModelGlbPlan plan, int index, ModelGltfGrannySrtPlan factors,
        CancellationToken token)
    {
        var source = plan.Document;
        var animation = source.Animations[index];
        var ordinary = ModelGltfTransformChannels.Lower(animation, token, plan.Coordinates.RoundedFactor!.Value)
            .Concat(ModelGltfEulerChannels.Lower(animation, token));
        return new SceneAnimation(animation.Name, ModelGltfMorphChannels.Lower(animation, plan.Layers, token)
                .Concat(ModelGltfMorphTargetChannels.Lower(source, animation, plan.Layers, token)),
            transformTracks: ModelGltfGrannySrtAnimation.Channels(source, index, factors,
                LinearRestScales(plan, index, ordinary, token).ToArray(), token),
            durationSeconds: animation.DurationSeconds);
    }

    /// <summary>
    ///     Applies the planned reflected linear-slot scale keys to one clip's lowered channels. A reflected target's written
    ///     scale carries the reflection, so a clip that replaces its slot without driving scale gains one STEP key at time
    ///     zero holding the stored scale, and a clip that drives its scale without replacing the slot has every scale value
    ///     and tangent negated. Every other channel is returned unchanged and in order.
    /// </summary>
    /// <param name="plan">The admitted plan holding the reflected keys by original clip and node.</param>
    /// <param name="clip">The original clip index.</param>
    /// <param name="ordinary">The clip's lowered transform and Euler channels.</param>
    /// <param name="token">Cancels per channel.</param>
    /// <returns>The lowered channels, negated where planned, followed by the derived stored-scale channels by node.</returns>
    private static IEnumerable<SceneTransformTrack> LinearRestScales(ModelGlbPlan plan, int clip,
        IEnumerable<SceneTransformTrack> ordinary, CancellationToken token)
    {
        foreach (var track in ordinary)
        {
            token.ThrowIfCancellationRequested();
            yield return track.Property == SceneTransformProperty.Scale &&
                         plan.LinearRestNegatedScales.Contains((clip, track.NodeIndex))
                ? SceneTransformTrack.CreateKeyedWithSharedTimes(track, track.NodeIndex, track.Property,
                    track.Values.Select(static value => -value), track.Interpolation)
                : track;
        }

        foreach (var entry in plan.LinearRestStoredScales.Where(pair => pair.Key.Clip == clip)
                     .OrderBy(static pair => pair.Key.Node))
        {
            token.ThrowIfCancellationRequested();
            var scale = entry.Value;
            yield return new SceneTransformTrack(entry.Key.Node, SceneTransformProperty.Scale, [0f],
                [scale.X, scale.Y, scale.Z], SceneInterpolation.Step);
        }
    }

    /// <summary>Replaces only a refined clip, reusing prepared geometry, images and the already written helper hierarchy.</summary>
    /// <param name="plan">Original source and unchanged output options.</param>
    /// <param name="derived">Current actual destination.</param>
    /// <param name="factors">Refined factors with unchanged helper identities.</param>
    /// <param name="map">Original-to-prepared mapping.</param>
    /// <param name="clip">Original clip to regenerate.</param>
    /// <param name="token">Cancels copying and channel emission.</param>
    /// <returns>A document sharing resource payloads and all unaffected animation objects.</returns>
    internal static ModelDocument WithAnimation(ModelGlbPlan plan, ModelDocument derived,
        ModelGltfGrannySrtPlan factors, ModelGltfAnimationMap map, int clip, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        map.RequireCounts(plan.Document.Animations.Count, derived.Animations.Count);
        var index = map.PreparedIndex(clip) ??
                    throw new NotSupportedException("A refined native clip has no prepared identity.");
        var animations = derived.Animations.ToArray();
        animations[index] = Animation(plan, clip, factors, token);
        token.ThrowIfCancellationRequested();
        return new ModelDocument(derived.SourceFormat, derived.Name, derived.Scenes, derived.Nodes, derived.Meshes,
                derived.Materials, derived.Images, derived.Samplers, animations, derived.DefaultSceneIndex,
                derived.SourceIdentity, derived.ExtrasJson, derived.Skins, derived.Diagnostics, derived.Units,
                derived.SourceBasis, derived.NativeStates, derived.LayerSets, derived.Palettes, derived.Cameras)
            { SourceProvenance = derived.SourceProvenance, ReflectedFaces = derived.ReflectedFaces };
    }
}
