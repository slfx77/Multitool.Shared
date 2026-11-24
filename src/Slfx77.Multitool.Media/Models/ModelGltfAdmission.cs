// SPDX-License-Identifier: 0BSD

using System.Globalization;
using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Composes metadata-only GLB recipes under the shared fidelity report's count and text limits.</summary>
internal static class ModelGltfAdmission
{
    /// <summary>
    ///     The limitation when a hierarchy certificate would have to cover linear-slot targets, whose written components
    ///     stand in for the exact stored slot.
    /// </summary>
    private const string LinearRestHierarchyLimitation = "The GLB hierarchy proof does not certify linear-slot nodes.";

    /// <summary>The per-clip feature prefix of a reflected linear-slot target's derived scale channel.</summary>
    private const string LinearRestScaleFeature = "animation/linear-rest-scale/";

    /// <summary>Validates source structure and admits each drawn feature before any pixel work or output creation.</summary>
    /// <param name="source">The original owned source document.</param>
    /// <param name="environment">The issuing writer's preparation policy.</param>
    /// <param name="options">The common format, scale and layer choices.</param>
    /// <param name="cancellationToken">Cancels all source scans and bounded report construction.</param>
    /// <returns>A source-bound plan with explicit unsupported and pending features.</returns>
    /// <exception cref="NotSupportedException">A source material still requires reader preparation.</exception>
    /// <remarks>
    ///     A linear-slot node that a component, Euler or basis channel targets is written as its stored translation and
    ///     scale with the slot's polar rotation (<see cref="SceneLinearRestFidelity.WrittenComponents" />). It never
    ///     receives a static two-TRS helper, which would keep applying during clips, and reports the shared linear-rest
    ///     rows instead of a matrix row; those rows are written as reports, never as limitations. The hierarchy proof and
    ///     the Granny 2 conversion do not certify such a node, so either one beside a target is a limitation.
    /// </remarks>
    internal static ModelGlbPlan Plan(ModelDocument source, ModelGlbEnvironment environment,
        ModelConvertOptions options, CancellationToken cancellationToken)
    {
        SceneValidation.ValidateStructure(source, cancellationToken);
        SceneValidation.RequirePreparedMaterials(source, cancellationToken);
        var coordinates = ModelGltfCoordinates.Plan(source, options, cancellationToken);
        var layers = ModelGltfLayers.Plan(source, options.Layers, cancellationToken);
        var draw = ModelGltfDrawSelection.Plan(source, layers, cancellationToken);
        var materials = new Dictionary<int, ModelGltfMaterialPlan>();
        var images = new Dictionary<int, ModelGltfImagePlan>();
        var limitations = new List<string>();
        if (!coordinates.IsSupported)
        {
            limitations.Add(coordinates.Description);
        }

        if (!layers.IsSupported)
        {
            limitations.Add(layers.Limitation!);
        }

        if (!draw.IsSupported)
        {
            limitations.Add(draw.Limitation!);
        }

        var granny2Rows =
            new ModelFidelityReport(ModelGltfGranny2Admission.Rows(source, cancellationToken), cancellationToken);
        ModelDocument? granny2Static = null;
        if (granny2Rows.Rows.Count != 0)
        {
            try
            {
                granny2Static = ModelGltfGranny2StaticLowering.Prepare(source, draw, cancellationToken);
            }
            catch (NotSupportedException error)
            {
                limitations.Add(error.Message);
            }

            if (granny2Static is null)
            {
                return new ModelGlbPlan(source, environment, options, coordinates, layers, draw, materials, images,
                    new Dictionary<int, ModelGltfAffineNode>(), granny2Rows, limitations, cancellationToken);
            }
        }

        var representation = granny2Static ?? source;
        var linearTargets = SceneLinearRestFidelity.Targets(source, cancellationToken);
        var linearTargetSet = new HashSet<int>(linearTargets);
        // An animated slot never receives the static two-TRS helper, which would keep applying during its clips.
        var animatedNodes = ModelGltfGrannySrtAnimation.Targets(source, cancellationToken);
        animatedNodes.UnionWith(linearTargets);
        var staticAffine = ModelGltfAffineLowering.Plan(representation, limitations, cancellationToken, animatedNodes);
        var preparationBudget = new ModelGltfHierarchyWorkBudget(0, 0, 0, 0);
        var grannySrt = ModelGltfGrannySrtAnimation.Plan(representation, staticAffine, limitations, cancellationToken,
            granny2Static is null ? null : preparationBudget.ChargeSourceWork);
        var affineNodes = grannySrt.Recipes;
        ModelGltfHierarchyProof? hierarchy = null;
        string? hierarchyFailure = null;
        if (granny2Static is null && (grannySrt.Targets.Count != 0 ||
                                      source.Nodes.Any(static node =>
                                          node.WorldComposition != SceneWorldComposition.Standard)))
        {
            if (linearTargets.Count != 0)
            {
                hierarchyFailure = LinearRestHierarchyLimitation;
                limitations.Add(LinearRestHierarchyLimitation);
            }
            else
            {
                try
                {
                    hierarchy = ModelGltfHierarchyProof.Analyze(source, coordinates, layers, draw, grannySrt, options,
                        cancellationToken);
                }
                catch (NotSupportedException error)
                {
                    hierarchyFailure = error.Message;
                    limitations.Add(error.Message);
                }
            }
        }
        else if (granny2Static is not null && linearTargets.Count != 0)
        {
            limitations.Add(LinearRestHierarchyLimitation);
        }

        var storedScales = new Dictionary<(int Clip, int Node), Vector3>();
        var negatedScales = new HashSet<(int Clip, int Node)>();
        ReflectedScaleKeys(source, linearTargets, storedScales, negatedScales, cancellationToken);
        var linearRest = SceneLinearRestFidelity.CreateRows(SceneLinearRestFidelity.Measure(source, cancellationToken),
                source.Units is null ? null : coordinates.RoundedFactor, cancellationToken)
            .Concat(ReflectedScaleRows(storedScales, negatedScales, cancellationToken));
        var signedLanes = ModelGltfSignedLanes.Measure(source, draw, cancellationToken);
        var savedPose = SavedPoseChecked(source, layers, granny2Static is not null, limitations, cancellationToken);
        var featureRows = Rows(source, coordinates, layers, draw, materials, images,
            affineNodes, signedLanes, grannySrt, hierarchy, hierarchyFailure, options, limitations, representation,
            linearTargetSet, linearRest, cancellationToken);
        if (granny2Static is not null)
        {
            featureRows = featureRows.Concat(ModelGltfGranny2StaticLowering.Rows(source, cancellationToken));
        }

        if (savedPose)
        {
            featureRows = featureRows.Append(ModelGlbSavedPoseFidelity.Planned(options.Scale));
        }

        var rows = new ModelFidelityReport(featureRows, cancellationToken);
        return new ModelGlbPlan(source, environment, options, coordinates, layers, draw, materials, images, affineNodes,
            rows,
            limitations, cancellationToken)
        {
            SignedLanes = signedLanes, GrannySrt = grannySrt, HierarchyProof = hierarchy,
            Granny2StaticDestination = granny2Static,
            Granny2PreparationWork = SceneSourcePoseBounds.MaximumWorkItems - preparationBudget.RemainingSourceWork,
            LinearRestTargets = linearTargets, LinearRestStoredScales = storedScales,
            LinearRestNegatedScales = negatedScales
        };
    }

    /// <summary>
    ///     Decides at planning whether the writer will sample the saved file, with the same clip selection that
    ///     <see cref="ModelGlbSavedPoseAcceptance.Create" /> uses at write time, so the saved-pose row is planned for
    ///     exactly the documents that the check measures.
    /// </summary>
    /// <param name="source">The validated original document.</param>
    /// <param name="layers">The planned layer selection.</param>
    /// <param name="nativeGranny2">Whether the plan has a native Granny 2 destination.</param>
    /// <param name="limitations">Receives the refusal of a clocked checked clip.</param>
    /// <param name="token">Cancels the clip traversal.</param>
    /// <returns>True when a clip will be sampled; false when none will or a clock refuses the plan.</returns>
    /// <remarks>
    ///     A clock is refused here as a limitation with the same message that Create throws, so the plan reports the
    ///     refusal instead of resolving a report that the write would then refuse.
    /// </remarks>
    private static bool SavedPoseChecked(ModelDocument source, ModelGltfLayerPlan layers, bool nativeGranny2,
        List<string> limitations, CancellationToken token)
    {
        try
        {
            return ModelGlbSavedPoseAcceptance.CheckedClips(source, layers, nativeGranny2, token).Length != 0;
        }
        catch (NotSupportedException error)
        {
            limitations.Add(error.Message);
            return false;
        }
    }

    /// <summary>
    ///     Finds the clips in which a reflected linear-slot target needs derived scale keys. Only a reflected slot's written
    ///     scale differs from its stored scale, and that written scale carries the reflection: a clip that replaces the slot
    ///     (a driven rotation or any Euler channel) without driving scale must key the stored scale, and a clip that drives
    ///     scale without replacing the slot must negate the sampled scale, or those poses are point-mirrored.
    /// </summary>
    /// <param name="source">The validated original document.</param>
    /// <param name="targets">The ascending linear-slot targets.</param>
    /// <param name="storedScales">Receives the stored scale to key, per original clip and node.</param>
    /// <param name="negatedScales">Receives the original clip and node pairs whose scale keys are negated.</param>
    /// <param name="token">Cancels per target, clip and channel.</param>
    private static void ReflectedScaleKeys(ModelDocument source, IReadOnlyList<int> targets,
        Dictionary<(int Clip, int Node), Vector3> storedScales, HashSet<(int Clip, int Node)> negatedScales,
        CancellationToken token)
    {
        var reflected = new SortedDictionary<int, Vector3>();
        foreach (var target in targets)
        {
            token.ThrowIfCancellationRequested();
            if (source.Nodes[target].LocalLinearTrs is { } linear &&
                SceneLinearRestFidelity.WrittenComponents(linear).Scale != linear.Scale)
            {
                reflected.Add(target, linear.Scale);
            }
        }

        if (reflected.Count == 0)
        {
            return;
        }

        var replaced = new HashSet<int>();
        var scaled = new HashSet<int>();
        for (var clip = 0; clip < source.Animations.Count; clip++)
        {
            token.ThrowIfCancellationRequested();
            var animation = source.Animations[clip];
            replaced.Clear();
            scaled.Clear();
            foreach (var track in animation.TransformTracks)
            {
                token.ThrowIfCancellationRequested();
                if (track.State == SceneAnimationChannelState.NotDriven || !reflected.ContainsKey(track.NodeIndex))
                {
                    continue;
                }

                if (track.Property == SceneTransformProperty.Rotation)
                {
                    replaced.Add(track.NodeIndex);
                }
                else if (track.Property == SceneTransformProperty.Scale)
                {
                    scaled.Add(track.NodeIndex);
                }
            }

            foreach (var nodeIndex in animation.EulerRotationTracks.Select(static track => track.NodeIndex))
            {
                token.ThrowIfCancellationRequested();
                if (reflected.ContainsKey(nodeIndex))
                {
                    replaced.Add(nodeIndex);
                }
            }

            foreach (var (node, scale) in reflected)
            {
                if (replaced.Contains(node) && !scaled.Contains(node))
                {
                    storedScales.Add((clip, node), scale);
                }
                else if (scaled.Contains(node) && !replaced.Contains(node))
                {
                    negatedScales.Add((clip, node));
                }
            }
        }
    }

    /// <summary>Reports each derived reflected-slot scale channel, ascending by original clip and node.</summary>
    /// <param name="storedScales">The stored scales keyed in clips that replace the slot without driving scale.</param>
    /// <param name="negatedScales">The clip and node pairs whose scale keys are negated.</param>
    /// <param name="token">Cancels between rows.</param>
    /// <returns>One Converted row per derived channel, targeting the clip.</returns>
    private static IEnumerable<ModelFidelityRow> ReflectedScaleRows(
        Dictionary<(int Clip, int Node), Vector3> storedScales, HashSet<(int Clip, int Node)> negatedScales,
        CancellationToken token)
    {
        foreach (var key in storedScales.Keys.Concat(negatedScales).Order())
        {
            token.ThrowIfCancellationRequested();
            var target = new SceneElementRef(SceneElementKind.Animation, key.Clip);
            var feature = LinearRestScaleFeature + key.Node.ToString(CultureInfo.InvariantCulture);
            if (storedScales.TryGetValue(key, out var scale))
            {
                yield return new ModelFidelityRow(target, feature, ModelFidelityOutcome.Converted,
                    "animation.linear-rest-stored-scale",
                    string.Create(CultureInfo.InvariantCulture,
                        $"Linear-slot node {key.Node} has a reflected slot, so its written scale carries the reflection. This clip replaces the slot without driving scale, so one derived STEP key at time zero holds the stored scale ({scale.X:R}, {scale.Y:R}, {scale.Z:R}) and each rotation sample composes with the source's own scale. No source key changes."));
            }
            else
            {
                yield return new ModelFidelityRow(target, feature, ModelFidelityOutcome.Converted,
                    "animation.linear-rest-negated-scale",
                    string.Create(CultureInfo.InvariantCulture,
                        $"Linear-slot node {key.Node} has a reflected slot, so its written rotation stands in for the negated slot. This clip drives scale without replacing the slot, so every scale key, tangents included, is negated to compose with that rotation; the node's linear-rest row bounds these poses."));
            }
        }
    }

    /// <summary>Streams feature rows so the report stops oversized sources before an unbounded intermediate row list exists.</summary>
    /// <param name="source">The original indexed document.</param>
    /// <param name="coordinates">The output-coordinate recipe.</param>
    /// <param name="layers">The scene/layer selection.</param>
    /// <param name="draw">The drawn-resource maps.</param>
    /// <param name="materials">Receives used material metadata plans.</param>
    /// <param name="images">Receives sampled image and recognized recipe-input metadata plans.</param>
    /// <param name="affineNodes">Measured static matrix factorization recipes.</param>
    /// <param name="signedLanes">The measured displacement of each drawn primitive's signed-lane lowering.</param>
    /// <param name="grannySrt">Exact typed-source factors and local certificates, before hierarchy admission.</param>
    /// <param name="hierarchy">
    ///     Completed selected hierarchy, rigid/skin position and authored-direction evidence, when
    ///     required and supported.
    /// </param>
    /// <param name="hierarchyFailure">The actual missing certificate or exceeded bound, without replacing the source.</param>
    /// <param name="options">Output scaling used by the pending static position budget.</param>
    /// <param name="limitations">Receives unsupported source behaviors.</param>
    /// <param name="token">Cancels feature traversal.</param>
    /// <param name="representation">
    ///     Same-index destination candidate for explicitly converted native rest/skin
    ///     representations.
    /// </param>
    /// <param name="linearTargets">Linear-slot targets, written as components and reported by the linear-rest rows.</param>
    /// <param name="linearRest">The shared linear-rest rows and any derived reflected-slot scale rows.</param>
    /// <returns>Original-indexed fixed feature keys, with pixel work explicitly pending.</returns>
    private static IEnumerable<ModelFidelityRow> Rows(ModelDocument source, ModelGltfCoordinateResult coordinates,
        ModelGltfLayerPlan layers, ModelGltfDrawPlan draw, Dictionary<int, ModelGltfMaterialPlan> materials,
        Dictionary<int, ModelGltfImagePlan> images, IReadOnlyDictionary<int, ModelGltfAffineNode> affineNodes,
        IReadOnlyDictionary<(int Mesh, int Primitive), SceneSkinLaneEvidence> signedLanes,
        ModelGltfGrannySrtPlan grannySrt, ModelGltfHierarchyProof? hierarchy, string? hierarchyFailure,
        ModelConvertOptions options, List<string> limitations, ModelDocument representation,
        HashSet<int> linearTargets, IEnumerable<ModelFidelityRow> linearRest, CancellationToken token)
    {
        foreach (var row in coordinates.Fidelity)
        {
            yield return row;
        }

        foreach (var row in layers.Fidelity)
        {
            yield return row;
        }

        foreach (var row in draw.Fidelity)
        {
            yield return row;
        }

        foreach (var row in grannySrt.Fidelity)
        {
            yield return row;
        }

        if (hierarchy is not null)
        {
            foreach (var row in hierarchy.Rows(options, token))
            {
                yield return row;
            }
        }

        foreach (var row in ModelGltfCarriers.Plan(source, token))
        {
            yield return row;
        }

        foreach (var row in ModelGltfSamplerFidelity.Rows(source, token))
        {
            yield return row;
        }

        foreach (var row in ModelGltfCameras.Plan(source, coordinates.RoundedFactor, limitations, token))
        {
            yield return row;
        }

        foreach (var row in SceneBillboardSourceScaleFidelity.CreateRows(source, token))
        {
            yield return row;
        }

        foreach (var row in linearRest)
        {
            yield return row;
        }

        foreach (var row in ModelGltfReflectedFaces.Plan(source, draw, token))
        {
            yield return row;
        }

        foreach (var meshIndex in draw.UsedMeshIndices)
        {
            token.ThrowIfCancellationRequested();
            var mesh = representation.Meshes[meshIndex];
            foreach (var primitiveIndex in draw.KeptPrimitiveIndices[meshIndex])
            {
                var target = new SceneElementRef(SceneElementKind.Primitive, meshIndex, primitiveIndex);
                var reverse = ModelGltfWinding.RequiresReversal(source, mesh.Primitives[primitiveIndex]);
                // The consuming material decides tangent and vertex-alpha lowering; ModelGltfLowering.Meshes applies the
                // same document overload, which is what the material plans' vertex-alpha promise below relies on.
                var primitive = ModelGltfPrimitives.PlanDetailed(source, mesh.Primitives[primitiveIndex], target,
                    coordinates.IsSupported ? coordinates.RequestedFactor : 1, reverse,
                    signedLanes.GetValueOrDefault((meshIndex, primitiveIndex)), token);
                if (!primitive.IsSupported)
                {
                    limitations.Add(primitive.Limitation!);
                }

                foreach (var row in primitive.Fidelity)
                {
                    yield return ModelGltfWinding.Classify(row, reverse);
                }
            }
        }

        var sourceLighting = false;
        foreach (var index in draw.UsedMaterialIndices)
        {
            token.ThrowIfCancellationRequested();
            var material = ModelGltfMaterials.PlanForWriter(source, index, true, token);
            materials.Add(index, material);
            sourceLighting |= material.RequiresDocumentLightingApproximation;
            foreach (var limitation in material.Limitations)
            {
                limitations.Add(limitation.Description);
            }

            foreach (var row in material.Fidelity)
            {
                yield return row;
            }
        }

        if (sourceLighting)
        {
            yield return new ModelFidelityRow(new SceneElementRef(SceneElementKind.Document), "lighting/model",
                ModelFidelityOutcome.Degraded,
                "lighting.blinn-phong-to-pbr",
                "The source Phong/Blinn-Phong lighting response has no established equivalent metallic-roughness response. Gloss-to-roughness conversion and retained maps do not establish lighting parity.");
        }

        foreach (var index in draw.UsedImageIndices)
        {
            token.ThrowIfCancellationRequested();
            var image = ModelGltfImages.Plan(source.Images[index], index, token);
            images.Add(index, image);
            if (!image.IsSupported)
            {
                limitations.Add(image.Description);
            }

            foreach (var row in image.Fidelity)
            {
                yield return row;
            }
        }

        foreach (var material in materials.Values)
        {
            token.ThrowIfCancellationRequested();
            if (material.ScalarAlphaPlan is { } scalar)
            {
                if (!images.TryGetValue(scalar.Binding.ImageIndex, out var scalarImage))
                {
                    limitations.Add("The scalar-alpha conversion requires a resolved source image.");
                }
                else if (scalarImage.Recipe == "dds-snorm-normal-to-png16")
                {
                    limitations.Add(
                        "Signed normal reconstruction cannot represent an independent signed scalar in unsigned alpha.");
                }
                else if (!scalarImage.CanPrepareNormalPixels)
                {
                    limitations.Add(
                        "The scalar-alpha conversion requires pixels at a precision this writer cannot yet prepare.");
                }
            }

            if (material.NormalMapPlan is not { RequiresPixelChanges: true } normal)
            {
                continue;
            }

            // Draw selection plans no image whose content is unresolved. Material planning omits every binding to such
            // an image, and a packed scalar companion keeps its packing only while both of its images exist, so the two
            // unresolved-image limitations below (normal and companion) restate that invariant and are not expected to
            // fire; the two pixel-precision limitations still apply.
            if (!images.TryGetValue(normal.Normal.ImageIndex, out var normalImage))
            {
                limitations.Add("The normal-map conversion requires a normal image whose content is unresolved.");
            }
            else if (!normalImage.CanPrepareNormalPixels)
            {
                limitations.Add(
                    "The normal-map conversion requires pixels at a precision this writer cannot yet prepare.");
            }

            if (normal.Specular is not { } companion)
            {
                continue;
            }

            if (!images.TryGetValue(companion.ImageIndex, out var companionImage))
            {
                limitations.Add(
                    "The normal-map scalar companion requires an image whose content is unresolved.");
            }
            else if (!companionImage.CanPrepareNormalPixels)
            {
                limitations.Add(
                    "The normal-map scalar companion requires pixels at a precision this writer cannot yet prepare.");
            }
        }

        for (var index = 0; index < source.Nodes.Count; index++)
        {
            token.ThrowIfCancellationRequested();
            var node = representation.Nodes[index];
            if (node.WorldComposition != SceneWorldComposition.Standard || grannySrt.Targets.Contains(index))
            {
                if (!ReferenceEquals(source, representation))
                {
                    yield return new ModelFidelityRow(new SceneElementRef(SceneElementKind.Node, index),
                        "transform/world-composition", ModelFidelityOutcome.Converted,
                        "node.world-composition-geometry-bound",
                        "Ordinary rest and animation helpers retain original node identities. A separate complete rest geometry row bounds the retained drawn placements against original native worlds at rest, and clip positions are measured in the saved file and reported in the saved-pose row; neither establishes independent matrix equality or geometry fidelity for detached nodes. Original policies and controls remain source metadata.");
                }
                else if (hierarchy is null)
                {
                    var reason = hierarchyFailure ??
                                 "No complete native GLB hierarchy and geometry bound is established.";
                    limitations.Add(reason);
                    yield return new ModelFidelityRow(new SceneElementRef(SceneElementKind.Node, index),
                        "transform/world-composition", ModelFidelityOutcome.Degraded,
                        "node.world-composition-unsupported", reason);
                }
                else if (!hierarchy.Contains(index))
                {
                    yield return new ModelFidelityRow(new SceneElementRef(SceneElementKind.Node, index),
                        "transform/world-composition", ModelFidelityOutcome.Metadata,
                        "node.world-composition-unselected",
                        "The node is outside all selected scenes. Its original policy is retained as nonexecuting source metadata; no output-space hierarchy or position bound is claimed for this detached node.");
                }
            }

            if (!node.Visible)
            {
                yield return new ModelFidelityRow(new SceneElementRef(SceneElementKind.Node, index), "visibility/rest",
                    ModelFidelityOutcome.Converted,
                    "node.visibility-extension",
                    "KHR_node_visibility retains the authored hidden rest state and hides descendants without deleting geometry, transforms or animation targets. The extension is declared used; a viewer without it displays this subtree.");
            }

            // A linear-slot target is written as components and reported by its linear-rest row, never as a matrix.
            if (!linearTargets.Contains(index) && ModelGltfAffineLowering.RequiresLowering(node))
            {
                affineNodes.TryGetValue(index, out var recipe);
                yield return ModelGltfAffineLowering.NodeRow(index, recipe,
                    source.Nodes[index].Granny2Transform is not null);
            }

            if (node.Billboard is not null || node.Presentation is { IsSky: true } ||
                node.Presentation?.Billboard is not (null or SceneBillboardMode.None))
            {
                yield return new ModelFidelityRow(new SceneElementRef(SceneElementKind.Node, index),
                    "presentation/static", ModelFidelityOutcome.Degraded,
                    "presentation.static-source-pose",
                    "The original rest transform is retained. Camera-facing billboard and camera-centered sky behavior is not reproduced by ordinary static GLB presentation. Declared billboard state is retained separately in multitoolBillboard without claiming dynamic behavior.");
            }

            if (node.Presentation?.Flipbook is not null)
            {
                const string reason =
                    "Flipbook visibility needs animation-pointer/visibility integration before model GLB export.";
                limitations.Add(reason);
                yield return new ModelFidelityRow(new SceneElementRef(SceneElementKind.Node, index),
                    "presentation/flipbook", ModelFidelityOutcome.Degraded,
                    "presentation.flipbook-unsupported", reason);
            }
        }

        if (affineNodes.Count != 0)
        {
            yield return ModelGltfAffineLowering.PositionRow(options);
        }

        var usedSkins = new bool[source.Skins.Count];
        for (var index = 0; index < source.Nodes.Count; index++)
        {
            token.ThrowIfCancellationRequested();
            if (draw.NodeMeshIndices[index] is not null && source.Nodes[index].SkinIndex is { } skin)
            {
                usedSkins[skin] = true;
            }
        }

        for (var index = 0; index < source.Skins.Count; index++)
        {
            token.ThrowIfCancellationRequested();
            var skin = source.Skins[index];
            if (!usedSkins[index])
            {
                if (!ReferenceEquals(source, representation) && source.Animations.Count != 0)
                {
                    yield return new ModelFidelityRow(new SceneElementRef(SceneElementKind.Skin, index), "skin/bind",
                        ModelFidelityOutcome.Metadata, "skin.unbound-palette-metadata",
                        "No selected draw node binds this palette. Original joint order, inverse-bind bits and binding policy remain in the native animation source carrier without an executing output skin.");
                }
                else
                {
                    yield return new ModelFidelityRow(new SceneElementRef(SceneElementKind.Skin, index), "skin/bind",
                        ModelFidelityOutcome.Dropped,
                        "skin.unbound-palette-omitted",
                        "No selected draw node binds this palette, so its inverse-bind payload is excluded from GLB.");
                }

                continue;
            }

            yield return new ModelFidelityRow(new SceneElementRef(SceneElementKind.Skin, index), "skin/bind",
                skin.BindMode == SceneSkinBindMode.JointLocalIdentity
                    ? ModelFidelityOutcome.Converted
                    : ModelFidelityOutcome.Exact, "skin.bind-preserved",
                skin.BindMode == SceneSkinBindMode.JointLocalIdentity
                    ? "Joint-local source positions use explicit identity inverse binds; every joint index and influence remains unchanged."
                    : "Every authored inverse bind and joint index is retained in original order.");
        }

        var splineBudget = new ModelGltfSplineBudget();
        for (var index = 0; index < source.Animations.Count; index++)
        {
            token.ThrowIfCancellationRequested();
            var animation = source.Animations[index];
            // Gamebryo Squad is admitted per track by its own certificate under either normalization policy (in the transform
            // channels); a track the certificate refuses becomes a Degraded row and a limitation carrying the certificate's reason.
            var eulerSupported = true;
            foreach (var row in ModelGltfEulerChannels.Plan(animation, index, splineBudget, limitations, token))
            {
                eulerSupported &= row.Outcome != ModelFidelityOutcome.Degraded;
                yield return row;
            }

            if (!eulerSupported)
            {
                const string reason =
                    "One or more Euler rotations require unsupported GLB lowering; mixed clips cannot be published partially.";
                var target = new SceneElementRef(SceneElementKind.Animation, index);
                yield return UnsupportedCurveTracks(target, "animation/euler-rotation-tracks", reason);
                yield return UnsupportedCurveTracks(target, "animation/channels", reason);
                continue;
            }

            var propertiesSupported = true;
            foreach (var row in ModelGltfPropertyChannels.Plan(source, animation, index, draw, materials, splineBudget,
                         limitations, token))
            {
                propertiesSupported &= row.Outcome != ModelFidelityOutcome.Degraded;
                yield return row;
            }

            if (!propertiesSupported)
            {
                const string reason =
                    "One or more property channels require unsupported GLB lowering; mixed clips cannot be published partially.";
                var target = new SceneElementRef(SceneElementKind.Animation, index);
                yield return UnsupportedCurveTracks(target, "animation/property-tracks", reason);
                yield return UnsupportedCurveTracks(target, "animation/channels", reason);
                continue;
            }

            foreach (var row in ModelGltfMorphTargetChannels.Plan(source, animation, index, splineBudget, limitations,
                         token))
            {
                yield return row;
            }

            foreach (var row in ModelGltfAnimationMetadata.Plan(animation, index,
                         coordinates.IsSupported ? coordinates.RequestedFactor : 1, splineBudget, limitations,
                         token))
            {
                yield return row;
            }

            var clocked = ModelGltfClockLowering.HasClock(animation, token);
            var declaredChannels = ModelGltfAnimationMetadata.HasChannelMetadata(animation, token) ||
                                   animation.Clock is not null;
            var selectedAnimation = ModelGltfExclusiveMorphs.Filter(animation, layers, token);
            var selectionChanged = !ReferenceEquals(selectedAnimation, animation);
            var playback = ModelGltfTransformChannels.HasPlayback(selectedAnimation, token);
            string? selectionBudgetLimit = null;
            if (selectionChanged && playback)
            {
                try
                {
                    splineBudget.Reserve(1);
                }
                catch (NotSupportedException exception)
                {
                    selectionBudgetLimit = exception.Message;
                }
            }

            if (selectionBudgetLimit is not null)
            {
                limitations.Add(selectionBudgetLimit);
                yield return new ModelFidelityRow(new SceneElementRef(SceneElementKind.Animation, index),
                    "animation/selection-timeline",
                    ModelFidelityOutcome.Degraded, "animation.selection-timeline-budget", selectionBudgetLimit);
            }

            var metadataOnly = (selectionChanged || animation.Clock is not null || animation.Events.Count != 0 ||
                                declaredChannels) &&
                               animation.MatrixTracks.Count == 0 && animation.TransformBases.Count == 0 && !playback;
            var unsupported = animation.MatrixTracks.Any(static track =>
                                  track.GrannySrt is null && track.Granny2Srt is null &&
                                  !ModelGltfSingletonMatrix.IsSupported(track)) ||
                              animation.TransformBases.Count != 0 ||
                              (!playback && !metadataOnly);
            if (unsupported)
            {
                limitations.Add(
                    "Matrix, affine-basis and presentation-only animation require their admitted GLB extension integration.");
            }

            yield return new ModelFidelityRow(new SceneElementRef(SceneElementKind.Animation, index),
                "animation/channels",
                unsupported ? ModelFidelityOutcome.Degraded :
                metadataOnly ? ModelFidelityOutcome.Metadata :
                declaredChannels || selectionChanged ? ModelFidelityOutcome.Converted : ModelFidelityOutcome.Exact,
                unsupported ? "animation.extension-unsupported" :
                metadataOnly ? "animation.metadata-only" :
                selectionChanged ? "animation.selected-layer-channels" :
                declaredChannels ? "animation.channels-lowered" : "animation.standard-channels",
                unsupported
                    ? "Matrix/basis/presentation channels are retained in the source but cannot be published by this writer yet; no keys are dropped or converted to guessed TRS."
                    : metadataOnly
                        ? "The nonplaying source clip is retained by original index, name and optional duration in root metadata; no standard animation channel is invented."
                        : selectionChanged
                            ? "Only the reported unselected exclusive-layer morph tracks are omitted. Surviving tracks retain original node identities and the original clip's clock window. If selection would shorten that window, one retained channel holds its last value to the original endpoint without changing earlier curve values. Source declarations remain metadata; other required curve and clock conversions retain separate fidelity rows."
                            : declaredChannels
                                ? "Ordinary keys remain unchanged unless a clock retimes them. Source Hermite/TBC tangents use explicit derivative conversion, transform B-splines use bounded analytic-span conversion, constants use duration-preserving STEP keys, NotDriven channels are omitted, admitted per-target morph curves are packed by node, and Euler XYZ axes use continuously bounded quaternion conversion. Declared clocks follow their clock rows. Source interpolation, state, fallback, supplied TBC declarations and clocks remain indexed metadata."
                                : "Original morph and TRS keys, interpolation, cubic tangents and exact target node indices are retained.");
            // A clocked clip's interval is the clock's; the clock stage refuses a competing authored duration.
            if (animation.DurationSeconds is { } duration && (!clocked || metadataOnly))
            {
                if (metadataOnly)
                {
                    yield return new ModelFidelityRow(new SceneElementRef(SceneElementKind.Animation, index),
                        "animation/duration", ModelFidelityOutcome.Metadata,
                        "animation.duration-metadata",
                        "The nonplaying clip's authored duration is retained as metadata without inventing playback channels.");
                    continue;
                }

                if (declaredChannels && !ModelGltfTransformChannels.HasKeyedPlayback(animation, token))
                {
                    yield return new ModelFidelityRow(new SceneElementRef(SceneElementKind.Animation, index),
                        "animation/duration", ModelFidelityOutcome.Converted,
                        "animation.constant-duration",
                        "A positive authored duration becomes a derived final constant STEP key, preserving the standard output interval while source state and values remain metadata.");
                    continue;
                }

                var end = LastKey(animation, token);
                if (duration != end)
                {
                    limitations.Add(
                        "An authored clip duration differing from its last standard key requires explicit timeline lowering.");
                    yield return new ModelFidelityRow(new SceneElementRef(SceneElementKind.Animation, index),
                        "animation/duration", ModelFidelityOutcome.Degraded,
                        "animation.duration-unsupported",
                        "The authored clip interval differs from the standard key interval; no end keys or playback clock are invented.");
                }
            }
        }

        foreach (var row in ScenePaletteFidelity.CreateOmissionRows(source, token))
        {
            yield return row;
        }

        yield return new ModelFidelityRow(new SceneElementRef(SceneElementKind.Document), "source/opaque-metadata",
            ModelFidelityOutcome.Dropped,
            "source.opaque-payloads-omitted",
            "Arbitrary source extras and native payloads remain in the input document and are excluded from GLB, except camera, lens and camera-placement metadata. Admitted typed presentation and bounded root provenance/fidelity metadata are emitted.");
    }

    /// <summary>Names an unsupported typed animation collection without treating it as optional metadata.</summary>
    /// <param name="target">The original clip identity.</param>
    /// <param name="feature">The present collection or aggregate channel feature.</param>
    /// <param name="reason">The explicit publication refusal.</param>
    /// <returns>A degraded row retained in an unsupported plan.</returns>
    private static ModelFidelityRow UnsupportedCurveTracks(SceneElementRef target, string feature, string reason)
    {
        return new ModelFidelityRow(target, feature, ModelFidelityOutcome.Degraded,
            "animation.curve-tracks-unsupported", reason);
    }

    /// <summary>Finds the last already validated key while observing cancellation between channels.</summary>
    /// <param name="animation">The source clip with strictly ordered key times.</param>
    /// <param name="token">Cancels channel traversal.</param>
    /// <returns>The final standard key time, or zero when no standard channels exist.</returns>
    private static float LastKey(SceneAnimation animation, CancellationToken token)
    {
        var end = 0f;
        foreach (var track in animation.MorphTracks)
        {
            token.ThrowIfCancellationRequested();
            if (track.Times.Count != 0)
            {
                end = Math.Max(end, track.Times[^1]);
            }
        }

        foreach (var track in animation.MorphTargetTracks)
        {
            token.ThrowIfCancellationRequested();
            var curve = track.Weight;
            if (curve.Times.Count != 0)
            {
                end = Math.Max(end, curve.Times[^1]);
            }

            if (curve.Spline is { } spline)
            {
                end = Math.Max(end, spline.StopSeconds);
            }
        }

        foreach (var track in animation.TransformTracks)
        {
            token.ThrowIfCancellationRequested();
            if (track.Times.Count != 0)
            {
                end = Math.Max(end, track.Times[^1]);
            }

            if (track.Spline is { } spline)
            {
                end = Math.Max(end, spline.StopSeconds);
            }

            // Granny lowering explicitly covers the authored closed interval, including extrapolated endpoints.
            if (track.GrannyCurve is { } granny)
            {
                end = Math.Max(end, animation.DurationSeconds ?? Math.Max(0, granny.Times[^1]));
            }
        }

        foreach (var track in animation.MatrixTracks)
        {
            token.ThrowIfCancellationRequested();
            if (track.GrannySrt is { } source)
            {
                end = Math.Max(end, animation.DurationSeconds ?? Math.Max(0, source.StopSeconds));
            }
            else if (track.Granny2Srt is not null)
            {
                end = Math.Max(end, (float)ModelGltfGrannySrtInput.Window(animation, token).Seconds);
            }
            else if (ModelGltfSingletonMatrix.IsSupported(track))
            {
                end = Math.Max(end, animation.DurationSeconds ?? Math.Max(0, track.Times[0]));
            }
        }

        foreach (var track in animation.PropertyTracks)
        {
            token.ThrowIfCancellationRequested();
            if (track.Curve.Times.Count != 0)
            {
                end = Math.Max(end, track.Curve.Times[^1]);
            }

            if (track.Curve.Spline is { } spline)
            {
                end = Math.Max(end, spline.StopSeconds);
            }
        }

        foreach (var track in animation.EulerRotationTracks)
        {
            token.ThrowIfCancellationRequested();
            end = Math.Max(end, Math.Max(AxisEnd(track.X), Math.Max(AxisEnd(track.Y), AxisEnd(track.Z))));
        }

        return end;
    }

    /// <summary>Finds an authored scalar axis endpoint without treating a static fallback as an extra source key.</summary>
    private static float AxisEnd(SceneCurve curve)
    {
        return curve.Spline?.StopSeconds ??
               (curve.Times.Count == 0 ? 0 : curve.Times[^1]);
    }
}
