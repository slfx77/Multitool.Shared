// SPDX-License-Identifier: 0BSD

using System.Collections.ObjectModel;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using static Slfx77.Multitool.Media.Blender.Package.BlenderPackageValues;

namespace Slfx77.Multitool.Media.Blender.Package;

/// <summary>Builds the complete package layout from a request, validating the document and failing before any byte exists.</summary>
/// <remarks>
///     The build is pure: it reads the document, plans every entry and returns the manifest. Nothing is written,
///     decoded or launched. Structural validation runs first so every parallel domain the mappers rely on holds.
/// </remarks>
internal static class BlenderPackageManifestBuilder
{
    /// <summary>Validates the document and plans the manifest, streams and images.</summary>
    /// <param name="request">The bound document, options, report and packing decisions.</param>
    /// <param name="cancellationToken">Cancellation checked throughout the traversal.</param>
    /// <returns>The complete layout.</returns>
    /// <exception cref="InvalidDataException">
    ///     The document is structurally invalid, a selected layer or feature target is
    ///     absent, or a packing decision does not fit its image.
    /// </exception>
    /// <exception cref="NotSupportedException">
    ///     A source material still requires reader preparation or a typed
    ///     animation collection or node world-composition policy has no implemented importer representation.
    /// </exception>
    internal static BlenderPackageLayout Build(BlenderPackageRequest request, CancellationToken cancellationToken)
    {
        request.RequireCurrentHierarchy(cancellationToken);
        var document = request.Document;
        SceneValidation.ValidateStructure(document, cancellationToken);
        SceneValidation.RequirePreparedMaterials(document, cancellationToken);
        BlenderPackageDirectRigMapper.Require(request, cancellationToken);
        var direct = request.DirectRigs;
        var geometry = request.NativeGeometryResult;
        geometry?.RequireSource(document, request.NativeHierarchyResult, request.GrannySrtPreparation);
        if (geometry is not null)
        {
            BlendNativeFidelity.RequireComplete(geometry, request.Fidelity, request.Options.Scale, cancellationToken);
        }

        // A sampled matrix-controller write, or the diagnostic test seam, admits the explicit layout's preparation
        // without completed evidence. A sampled write's rows must be its preparation's own rows pending the sample.
        request.SampledNative?.Require(request.Fidelity, cancellationToken);
        var unverifiedLayout = request.UnverifiedRefusal is not null || request.SampledNative is not null
            ? request.NativeHierarchyLayout
            : null;
        var nativeAnimation = direct is not null || (unverifiedLayout is not null
            ? BlendAnimationAdmission.ValidateForNativePreparation(document, unverifiedLayout,
                request.GrannySrtPreparation,
                cancellationToken)
            : BlendAnimationAdmission.Validate(document, cancellationToken, request.GrannySrtPreparation, geometry));
        var nativeHierarchy = direct is null && (geometry is not null || unverifiedLayout is not null ||
                              BlendWorldComposition.RequireSupported(document, request.Options.Scale, cancellationToken)
                                  is not null);
        var explicitLayout = request.NativeHierarchyLayout;
        explicitLayout?.RequireSource(document);
        if (unverifiedLayout is null)
        {
            explicitLayout?.RequireFidelity(request.Fidelity, cancellationToken);
        }

        if (nativeAnimation && request.BindProjections.Any(static projection => projection is not null))
        {
            throw new NotSupportedException("Animated Blender bindings cannot use a static rest-only bind projection.");
        }

        if ((nativeHierarchy || explicitLayout is not null) &&
            request.BindProjections.Any(static projection => projection is not null))
        {
            throw new NotSupportedException(
                "Native direct-matrix hierarchy layout cannot change a static rest-only bind projection; this combination requires a separate binding certificate.");
        }

        ValidateLayerSelection(document, request.Options.Layers, cancellationToken);

        var streams = new List<BlenderPackageEntry> { BlenderPackageSourceSnapshot.CreateEntry(document) };
        var images = new SortedDictionary<string, BlenderPackageEntry>(StringComparer.Ordinal);

        var units = document.Units is { } declaredUnits
            ? new BlenderPackageUnitsManifest(declaredUnits.MetersPerUnit, Name(declaredUnits.Provenance),
                declaredUnits.Evidence, true)
            : new BlenderPackageUnitsManifest(1, Name(SceneValueProvenance.Unknown), null, false);
        var basis = document.SourceBasis is { } declaredBasis
            ? new BlenderPackageBasisManifest(ToOptionalArray(declaredBasis.Up), ToOptionalArray(declaredBasis.Forward),
                ToOptionalArray(declaredBasis.Right), Name(declaredBasis.Handedness), declaredBasis.NormalizedByReader,
                Name(declaredBasis.Provenance), declaredBasis.Evidence, true)
            : new BlenderPackageBasisManifest(null, null, null, Name(SceneHandedness.Unknown), false,
                Name(SceneValueProvenance.Unknown), null, false);
        var root = BlenderPackageRootManifest.FromDocument(document, request.Options.Scale);
        var layerSelection =
            new BlenderPackageLayerSelectionManifest(Name(request.Options.Layers.Mode), request.Options.Layers.Ids);

        var scenes = new List<BlenderPackageSceneManifest>();
        if (!request.UseWorkerDocument)
        {
            scenes.EnsureCapacity(document.Scenes.Count);
            foreach (var scene in document.Scenes)
            {
                cancellationToken.ThrowIfCancellationRequested();
                scenes.Add(new BlenderPackageSceneManifest(scene.Name, scene.RootNodeIndices, scene.ExtrasJson));
            }
        }

        var nodes = MapNodes(document, explicitLayout, cancellationToken);
        var meshes = BlenderPackageGeometryMapper.Map(document, streams, out var primitiveCount, cancellationToken,
            request.StaticArmatureBounds, request.NativeGeometryResult?.SkinLanes, directNormalTransport: direct is not null,
            readDocumentGeometry: request.UseWorkerDocument);
        var materials = BlenderPackageMaterialMapper.Map(document, request.DisplayBlends, cancellationToken);
        var imageRows = BlenderPackageImageMapper.Map(document, request.ImagePacking, images, cancellationToken);

        var samplers = new List<BlenderPackageSamplerManifest>(document.Samplers.Count);
        foreach (var sampler in document.Samplers)
        {
            cancellationToken.ThrowIfCancellationRequested();
            samplers.Add(new BlenderPackageSamplerManifest(Name(sampler.WrapU), Name(sampler.WrapV),
                Name(sampler.MinFilter),
                Name(sampler.MagFilter), sampler.UsesMipmaps)
            {
                Anisotropy = sampler.Anisotropy is { } anisotropy
                    ? new BlenderPackageAnisotropyManifest(anisotropy.Maximum)
                    : null
            });
        }

        var skins = new List<BlenderPackageSkinManifest>(document.Skins.Count);
        for (var skinIndex = 0; skinIndex < document.Skins.Count; skinIndex++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var skin = document.Skins[skinIndex];
            var binds = new List<IReadOnlyList<float>>(skin.InverseBindMatrices.Count);
            foreach (var matrix in skin.InverseBindMatrices)
            {
                binds.Add(ToArray(matrix));
            }

            skins.Add(new BlenderPackageSkinManifest(skin.Name, skin.JointNodeIndices, binds.AsReadOnly(),
                Name(skin.BindMode),
                skin.SkeletonRootNodeIndex, skin.ExtrasJson, request.BindProjections[skinIndex])
            {
                StaticBounds = request.StaticArmatureBounds?[skinIndex]
            });
        }

        var layerSets = new List<BlenderPackageLayerSetManifest>(document.LayerSets.Count);
        foreach (var layer in document.LayerSets)
        {
            cancellationToken.ThrowIfCancellationRequested();
            layerSets.Add(new BlenderPackageLayerSetManifest(layer.Id, layer.Label, layer.Members, layer.DefaultOn,
                layer.ExclusiveGroup, layer.SourceKind));
        }

        var nativeStates = new List<BlenderPackageNativeStateManifest>(document.NativeStates.Count);
        foreach (var state in document.NativeStates)
        {
            cancellationToken.ThrowIfCancellationRequested();
            nativeStates.Add(new BlenderPackageNativeStateManifest(MapTarget(document, state.Target), state.Kind,
                state.Version,
                state.PayloadJson, BlenderPackageImageMapper.MapLocation(state.SourceLocation), state.HasRawContent,
                state.RawByteLength));
        }

        var fidelity = new List<BlenderPackageFidelityManifest>(request.Fidelity.Rows.Count);
        foreach (var row in request.Fidelity.Rows)
        {
            cancellationToken.ThrowIfCancellationRequested();
            fidelity.Add(new BlenderPackageFidelityManifest(MapTarget(document, row.Target), row.FeatureId,
                row.IsPending,
                OptionalName(row.Outcome), row.ReasonCode, row.Description, row.Bounds?.Domain, row.Bounds?.Unit,
                row.Bounds?.MaximumError, row.Bounds?.ObservedError));
        }

        IReadOnlyList<BlenderPackageAnimationManifest> animations = direct is null
            ? BlenderPackageAnimationMapper.Map(document, streams, cancellationToken,
                request.GrannySrtPreparation, geometry, unverifiedLayout)
            : [];
        var animationSources =
            BlenderPackageAnimationSourceMapper.Map(document.Animations, animations, cancellationToken);
        if (direct is not null)
        {
            animationSources = animationSources.Select(static source =>
                source with { DirectActionIndex = source.SourceIndex }).ToArray();
        }
        var directRigs = direct is null ? null : BlenderPackageDirectRigMapper.Map(direct, streams, cancellationToken);
        var evaluationVersion = direct is not null || animations.Count != 0 || nativeHierarchy || explicitLayout is not null
            ? BlenderPackageManifest.AnimationPackageVersion
            : request.BindProjections.Any(static projection => projection is not null)
                ? BlenderPackageManifest.BindProjectionPackageVersion
                : BlenderPackageManifest.CurrentPackageVersion;
        var extendedFacing = document.ReflectedFaces is not null || document.Nodes.Any(static node =>
            node.Billboard is { } billboard && BlendBillboardConstraints.RequiresFacingLowering(billboard));
        var typedFacing = document.Nodes.Any(static node => node.Billboard is { } billboard &&
                                                            BlendBillboardConstraints.ExtendedKind(billboard) !=
                                                            BlendTypedBillboardKind.None);
        var paletteNativeStates =
            document.NativeStates.Any(static state => state.Target.Kind == SceneElementKind.Palette);
        var hiddenRest = document.Nodes.Any(static node => !node.Visible);
        var cameras = MapCameras(document, root.Scale, cancellationToken);
        var sourceTransmission = document.Materials.Any(BlendTransmission.HasSourceDeclaration);
        int version;
        if (request.StaticArmatureBounds?.Any(static bounds => bounds.RestChannels is not null) == true)
        {
            version = BlenderPackageManifest.MeasuredRestChannelsPackageVersion;
        }
        else if (request.StaticArmatureBounds?.Any(static bounds => bounds.EvaluatedRoot is not null) == true)
        {
            version = BlenderPackageManifest.MeasuredRootPackageVersion;
        }
        else if (meshes.Any(static mesh =>
                     mesh.Primitives.Any(static primitive => primitive.NormalInfluences is not null)))
        {
            version = BlenderPackageManifest.NormalTransportPackageVersion;
        }
        else if (request.StaticArmatureBounds is not null)
        {
            version = BlenderPackageManifest.StaticArmatureBoundsPackageVersion;
        }
        else if (explicitLayout is not null)
        {
            version = BlenderPackageManifest.NativeHierarchyLayoutPackageVersion;
        }
        else if (animationSources.Count != 0)
        {
            version = BlenderPackageManifest.AnimationSourceMetadataPackageVersion;
        }
        else if (sourceTransmission)
        {
            version = BlenderPackageManifest.SourceTransmissionPackageVersion;
        }
        else if (cameras.Count != 0)
        {
            version = BlenderPackageManifest.CameraPackageVersion;
        }
        else if (hiddenRest)
        {
            version = BlenderPackageManifest.NodeVisibilityPackageVersion;
        }
        else if (paletteNativeStates)
        {
            version = BlenderPackageManifest.PaletteNativeStatePackageVersion;
        }
        else if (document.ReflectedFaces is not null)
        {
            version = BlenderPackageManifest.ReflectedFacesPackageVersion;
        }
        else if (typedFacing)
        {
            version = BlenderPackageManifest.TypedFacingPackageVersion;
        }
        else if (extendedFacing)
        {
            version = BlenderPackageManifest.FacingDeclarationPackageVersion;
        }
        else
        {
            version = evaluationVersion;
        }

        var clearcoat = document.Materials.Any(BlendClearcoat.IsDeclared);
        var manifest = new BlenderPackageManifest(direct is not null ? BlenderPackageManifest.DirectRigPackageVersion :
            clearcoat ? BlenderPackageManifest.ClearcoatPackageVersion : version,
            request.UseWorkerDocument ? null : document.Name, request.UseWorkerDocument ? null : document.SourceFormat,
            request.UseWorkerDocument ? null : document.SourceIdentity, units, basis, root, layerSelection, document.DefaultSceneIndex,
            scenes.AsReadOnly(), nodes,
            meshes, materials, imageRows, samplers.AsReadOnly(), skins.AsReadOnly(), layerSets.AsReadOnly(),
            nativeStates.AsReadOnly(),
            document.Animations.Count, fidelity.AsReadOnly(), document.ExtrasJson,
            animations.Count == 0 ? null : animations)
        {
            PackageType = direct is not null ? BlenderPackageManifest.DirectRigPackageType : null,
            DirectRigs = directRigs,
            DirectHierarchy = direct is null ? null : BlenderPackageDirectHierarchyMapper.Map(document, cancellationToken),
            ConstructionVersion = direct is null && clearcoat ? version : null,
            SourceSnapshotSchemaVersion = 1,
            ReadDocumentSceneHeader = request.UseWorkerDocument ? true : null,
            ReadDocumentGeometry = request.UseWorkerDocument ? true : null,
            SourceSnapshotPath = BlenderPackageSourceSnapshot.EntryName,
            AnimationSources = animationSources.Count == 0 ? null : animationSources,
            Cameras = cameras.Count == 0 ? null : cameras,
            EvaluationVersion =
                direct is not null || explicitLayout is not null || animationSources.Count != 0 || sourceTransmission || cameras.Count != 0 ||
                hiddenRest || paletteNativeStates || typedFacing ||
                extendedFacing
                    ? evaluationVersion
                    : null,
            ReflectedFaces = document.ReflectedFaces is { } reflected
                ? new BlenderPackageReflectedFacesManifest(Name(reflected.Rule), Name(reflected.Provenance),
                    reflected.Evidence)
                : null
        };
        var imageEntries = new List<BlenderPackageEntry>(images.Count);
        foreach (var entry in images.Values)
        {
            imageEntries.Add(entry);
        }

        request.RequireCurrentHierarchy(cancellationToken);
        return new BlenderPackageLayout(manifest, streams.AsReadOnly(), imageEntries.AsReadOnly(), primitiveCount);
    }

    /// <summary>Maps nodes with their parents derived once from the document's child lists.</summary>
    /// <param name="document">The validated document.</param>
    /// <param name="layout">The independently validated optional per-node execution layout.</param>
    /// <param name="cancellationToken">Cancellation checked per node.</param>
    /// <returns>Node manifests in index order.</returns>
    /// <exception cref="InvalidDataException">A child index is out of range or a node is claimed by two parents.</exception>
    /// <remarks>
    ///     A linear-slot node that a component, Euler or basis channel targets (<see cref="SceneLinearRestFidelity.Targets" />
    ///     )
    ///     carries <see cref="SceneLinearRestFidelity.WrittenComponents" /> as its TRS, so the importer builds it on its
    ///     ordinary TRS path and keys its channels there; its local matrix stays the exact stored composite and no direct
    ///     matrix is declared. The shared linear-rest rows report the difference; the source snapshot keeps the exact slot.
    /// </remarks>
    private static ReadOnlyCollection<BlenderPackageNodeManifest> MapNodes(ModelDocument document,
        BlendNativeHierarchyLayout? layout,
        CancellationToken cancellationToken)
    {
        var targets = new HashSet<int>(SceneLinearRestFidelity.Targets(document, cancellationToken));
        var parents = new int?[document.Nodes.Count];
        for (var index = 0; index < document.Nodes.Count; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            foreach (var child in document.Nodes[index].Children)
            {
                if ((uint)child >= (uint)parents.Length)
                {
                    Fail("Node " + Invariant(index) + " references the absent child " + Invariant(child) + ".");
                }

                if (parents[child] is not null)
                {
                    Fail("Node " + Invariant(child) + " has more than one parent.");
                }

                parents[child] = index;
            }
        }

        var nodes = new List<BlenderPackageNodeManifest>(document.Nodes.Count);
        for (var index = 0; index < document.Nodes.Count; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var node = document.Nodes[index];
            var authored = node.LocalTrs;
            if (authored is null && targets.Contains(index) && node.LocalLinearTrs is { } linear)
            {
                authored = SceneLinearRestFidelity.WrittenComponents(linear);
            }

            var trs = authored is { } components
                ? new BlenderPackageTrsManifest(ToArray(components.Translation), ToArray(components.Rotation),
                    ToArray(components.Scale))
                : null;
            var billboard = node.Billboard is { } source
                ? new BlenderPackageBillboardManifest(OptionalName(source.Aim), ToOptionalArray(source.LockedAxis),
                    source.Rigid,
                    ToArray(source.Pivot), ToArray(source.Anchor), source.RawMode, ToOptionalArray(source.Front),
                    ToOptionalArray(source.Up), OptionalName(source.Roll))
                {
                    LockedAxisFrame = OptionalName(source.LockedAxisFrame),
                    Reflection = ToOptionalArray(source.Reflection),
                    PlaneFallbackCosine = source.PlaneFallbackCosine,
                    UnfacedDistanceSquared = source.UnfacedDistanceSquared,
                    PlaneFallbackEdge = source.PlaneFallbackEdge,
                    FacingProvenance = source.FacingProvenance == SceneValueProvenance.Unknown
                        ? null
                        : Name(source.FacingProvenance),
                    FacingEvidence = source.FacingEvidence,
                    ScheduleProvenance = source.ScheduleProvenance == SceneValueProvenance.Unknown
                        ? null
                        : Name(source.ScheduleProvenance),
                    ScheduleEvidence = source.ScheduleEvidence,
                    SourceScale = source.SourceScale is { } scale
                        ? new BlenderPackageBillboardSourceScaleManifest(scale.RestWorldScale, Name(scale.Provenance),
                            scale.Evidence)
                        : null
                }
                : null;
            BlenderPackagePresentationManifest? presentation = null;
            if (node.Presentation is { } rules)
            {
                var flipbook = rules.Flipbook is { } frame
                    ? new BlenderPackageFlipbookManifest(frame.GroupIdentity, frame.FrameIndex, frame.FrameCount,
                        frame.PeriodSeconds)
                    : null;
                presentation = new BlenderPackagePresentationManifest(rules.IsSky, Name(rules.Billboard), flipbook);
            }

            nodes.Add(new BlenderPackageNodeManifest(node.Name, parents[index], node.Children,
                ToArray(layout?.GetDestinationRestMatrix(index) ?? node.LocalTransform), trs,
                node.MeshIndex, node.SkinIndex, OptionalName(node.Role), node.MorphWeights?.ToArray(), billboard,
                presentation,
                node.ExtrasJson)
            {
                Visible = node.Visible ? null : false,
                Camera = node.CameraIndex,
                WorldComposition = node.WorldComposition == SceneWorldComposition.Standard
                    ? null
                    : Name(node.WorldComposition),
                Granny2Transform = node.Granny2Transform is { } rawRest
                    ? BlendGranny2RestMetadata.Create(rawRest, cancellationToken)
                    : null,
                RigidSkinBinding = node.RigidSkinBinding,
                DirectMatrix = layout?.IsDirectMatrix(index) == true ? true : null
            });
        }

        return nodes.AsReadOnly();
    }

    /// <summary>Retains exact lens declarations and the same qualified native recipe used by admission.</summary>
    private static ReadOnlyCollection<BlenderPackageCameraManifest> MapCameras(ModelDocument document, double rootScale,
        CancellationToken cancellationToken)
    {
        var cameras = new List<BlenderPackageCameraManifest>(document.Cameras.Count);
        foreach (var camera in document.Cameras)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var perspective = camera.Perspective is { } p
                ? new BlenderPackagePerspectiveCameraManifest(
                    p.VerticalFieldOfViewRadians, p.NearPlane, p.FarPlane, p.AspectRatio, p.ExtrasJson)
                : null;
            var orthographic = camera.Orthographic is { } o
                ? new BlenderPackageOrthographicCameraManifest(
                    o.XMagnitude, o.YMagnitude, o.NearPlane, o.FarPlane, o.ExtrasJson)
                : null;
            cameras.Add(new BlenderPackageCameraManifest(camera.Name, perspective, orthographic,
                BlendCameraProjection.Create(camera, rootScale, out _), camera.ExtrasJson));
        }

        return cameras.AsReadOnly();
    }

    /// <summary>Maps an element reference after checking that it addresses an existing element of this document.</summary>
    /// <param name="document">The document supplying index bounds.</param>
    /// <param name="target">The exact reference.</param>
    /// <returns>The target row.</returns>
    /// <exception cref="InvalidDataException">The reference is outside its domain.</exception>
    private static BlenderPackageTargetManifest MapTarget(ModelDocument document, SceneElementRef target)
    {
        if (target.Kind != SceneElementKind.Document)
        {
            var count = target.Kind switch
            {
                SceneElementKind.Scene => document.Scenes.Count,
                SceneElementKind.Node => document.Nodes.Count,
                SceneElementKind.Mesh or SceneElementKind.Primitive or SceneElementKind.MorphTarget => document.Meshes
                    .Count,
                SceneElementKind.Material => document.Materials.Count,
                SceneElementKind.Image => document.Images.Count,
                SceneElementKind.Sampler => document.Samplers.Count,
                SceneElementKind.Camera => document.Cameras.Count,
                SceneElementKind.Skin => document.Skins.Count,
                SceneElementKind.Animation => document.Animations.Count,
                SceneElementKind.Palette => document.Palettes.Count,
                _ => throw new InvalidDataException("The element reference domain " + target.Kind + " is unknown.")
            };
            var index = target.Index ?? -1;
            if ((uint)index >= (uint)count)
            {
                Fail("An element reference is outside its " + target.Kind + " domain.");
            }

            if (target.PrimitiveIndex is { } primitiveIndex)
            {
                var mesh = document.Meshes[index];
                if ((uint)primitiveIndex >= (uint)mesh.Primitives.Count)
                {
                    Fail("An element reference names an absent primitive.");
                }

                if (target.MorphTargetIndex is { } morphIndex &&
                    (uint)morphIndex >= (uint)mesh.Primitives[primitiveIndex].MorphTargets.Count)
                {
                    Fail("An element reference names an absent morph target.");
                }
            }
        }

        return new BlenderPackageTargetManifest(Name(target.Kind), target.Index, target.PrimitiveIndex,
            target.MorphTargetIndex);
    }

    /// <summary>Rejects an explicit layer selection naming a set the document does not declare.</summary>
    /// <param name="document">The document whose layer sets are consulted.</param>
    /// <param name="selection">The conversion's layer policy.</param>
    /// <param name="cancellationToken">Cancellation checked per identity.</param>
    /// <exception cref="InvalidDataException">A selected identity is absent.</exception>
    private static void ValidateLayerSelection(ModelDocument document, ModelLayerSelection selection,
        CancellationToken cancellationToken)
    {
        if (selection.Mode != ModelLayerSelectionMode.Explicit)
        {
            return;
        }

        var available = new HashSet<string>(StringComparer.Ordinal);
        foreach (var layer in document.LayerSets)
        {
            cancellationToken.ThrowIfCancellationRequested();
            available.Add(layer.Id);
        }

        foreach (var id in selection.Ids)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!available.Contains(id))
            {
                Fail("The selected layer '" + id + "' is not in this model.");
            }
        }
    }
}
