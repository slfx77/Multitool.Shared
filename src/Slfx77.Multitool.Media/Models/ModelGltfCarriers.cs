using System.Numerics;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using SharpGLTF.Schema2;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Writes bounded, typed metadata for the model-writer GLB profile without copying native source payloads.</summary>
/// <remarks>
///     Source indices identify the original document. An optional layer plan separately identifies actual output
///     selection.
///     This helper replaces root extras only; it neither changes graph extensions nor admits unsupported rendering.
/// </remarks>
internal static class ModelGltfCarriers
{
    /// <summary>The maximum conservative metadata reservation and serialized UTF-8 extent, in bytes.</summary>
    internal const int MaximumMetadataBytes = 4 * 1024 * 1024;

    /// <summary>The stable document feature for explicitly supplied original-input provenance.</summary>
    internal const string SourceProvenanceFeatureId = "carriers/source-provenance";

    /// <summary>
    ///     Creates bounded animation-only carriers without replacing a viewer graph's native matrix or presentation
    ///     extras.
    /// </summary>
    /// <param name="source">The unchanged original scene supplying exact numeric payloads and source indices.</param>
    /// <param name="report">The completed, scoped animation conversion report.</param>
    /// <param name="token">Cancels reservations, row validation and JSON construction.</param>
    /// <returns>Unparented carrier objects ready to merge after reserved-key collision checks.</returns>
    /// <exception cref="NotSupportedException">The new carriers exceed the existing four MiB metadata allowance.</exception>
    internal static (JsonObject? Metadata, JsonObject Fidelity) CreateAnimationCarriers(ModelDocument source,
        ModelFidelityReport report, CancellationToken token)
    {
        long reserved = 512;
        Reserve(ref reserved, ModelGltfAnimationMetadata.Reservation(source, null, token));
        foreach (var row in report.Rows)
        {
            token.ThrowIfCancellationRequested();
            ValidateTarget(source, row.Target);
            ReserveFidelityRow(ref reserved, row);
        }

        var metadata = ModelGltfAnimationMetadata.Create(source, token);
        var fidelity = Fidelity(source, report.Rows, null, token);
        fidelity["schemaVersion"] = 1;
        fidelity["scope"] = "GrannyNumericAnimation";
        var bytes = (long)Encoding.UTF8.GetByteCount(fidelity.ToJsonString()) +
                    (metadata is null ? 0 : Encoding.UTF8.GetByteCount(metadata.ToJsonString())) + 128;
        if (bytes > MaximumMetadataBytes)
        {
            throw new NotSupportedException(
                "The GLB animation conversion carriers exceed the four MiB metadata budget.");
        }

        token.ThrowIfCancellationRequested();
        return (metadata, fidelity);
    }

    /// <summary>Describes whether the source supplies the approved relative path and original-payload digest.</summary>
    /// <param name="source">The borrowed source document; opaque source identity is never interpreted.</param>
    /// <param name="cancellationToken">Cancellation observed before returning the plan.</param>
    /// <returns>One stable metadata row, or a degraded row identifying unknown provenance.</returns>
    /// <exception cref="ArgumentNullException">The document is null.</exception>
    /// <exception cref="OperationCanceledException">Cancellation is requested.</exception>
    internal static IReadOnlyList<ModelFidelityRow> Plan(ModelDocument source,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(source);
        cancellationToken.ThrowIfCancellationRequested();
        var rows = new List<ModelFidelityRow>
        {
            source.SourceProvenance is null
                ? new ModelFidelityRow(new SceneElementRef(SceneElementKind.Document), SourceProvenanceFeatureId,
                    ModelFidelityOutcome.Degraded, "carriers.source-provenance-unknown",
                    "Original relative path and SHA-256 are unknown. Opaque SourceIdentity is not parsed or used as a digest.")
                : new ModelFidelityRow(new SceneElementRef(SceneElementKind.Document), SourceProvenanceFeatureId,
                    ModelFidelityOutcome.Metadata, "carriers.source-provenance-retained",
                    "The reader-supplied relative path and original-payload SHA-256 are retained without filesystem lookup or inferred provenance.")
        };
        if (source.ReflectedFaces is { } reflected)
        {
            rows.Add(new ModelFidelityRow(new SceneElementRef(SceneElementKind.Document), "reflectedFaces",
                ModelFidelityOutcome.Metadata,
                "reflected-face-declaration-retained",
                FormattableString.Invariant(
                    $"The declared {reflected.Rule} rule ({reflected.Provenance}) and exact evidence are retained in multitoolReflectedFaces. Per-placement visibility and shading rows separately report actual lowering and remaining limits.")));
        }

        return rows.AsReadOnly();
    }

    /// <summary>Atomically replaces root extras with the approved typed carriers after validating their bounded extent.</summary>
    /// <param name="graph">The prepared output graph; structural extensions and non-root content are untouched.</param>
    /// <param name="source">The immutable original document supplying units, basis, layers and typed material state.</param>
    /// <param name="resolvedFidelity">The writer's complete feature rows, using original-document target identities.</param>
    /// <param name="cancellationToken">Cancellation observed during bounded preparation and before publication.</param>
    /// <exception cref="ArgumentNullException">An argument is null.</exception>
    /// <exception cref="ArgumentException">Fidelity contains duplicate identities or targets outside the source.</exception>
    /// <exception cref="NotSupportedException">The conservative metadata reservation or serialized extent exceeds four MiB.</exception>
    /// <exception cref="OperationCanceledException">Cancellation is requested before root extras are replaced.</exception>
    internal static void Apply(ModelRoot graph, ModelDocument source, IReadOnlyList<ModelFidelityRow> resolvedFidelity,
        CancellationToken cancellationToken = default)
    {
        ApplyCore(graph, source, resolvedFidelity, null, null, null, cancellationToken);
    }

    /// <summary>Writes the approved carriers together with the actual layer selection and output-scene correspondence.</summary>
    /// <param name="graph">The prepared graph whose scene order matches the applied layer plan.</param>
    /// <param name="source">The exact original document retained by the layer plan.</param>
    /// <param name="resolvedFidelity">The writer's complete source-indexed feature evidence.</param>
    /// <param name="layers">The supported layer plan already applied to the output graph.</param>
    /// <param name="cancellationToken">Cancellation observed during bounded preparation and before publication.</param>
    /// <exception cref="ArgumentNullException">A required argument is null.</exception>
    /// <exception cref="ArgumentException">
    ///     The layer plan belongs to another source, scene counts differ, or fidelity is
    ///     invalid.
    /// </exception>
    /// <exception cref="NotSupportedException">Layer application is unsupported or the metadata budget is exceeded.</exception>
    /// <exception cref="OperationCanceledException">Cancellation is requested before root extras are replaced.</exception>
    internal static void Apply(ModelRoot graph, ModelDocument source, IReadOnlyList<ModelFidelityRow> resolvedFidelity,
        ModelGltfLayerPlan layers, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(layers);
        ApplyCore(graph, source, resolvedFidelity, layers, null, null, cancellationToken);
    }

    /// <summary>Retains original static affine matrices and exact helper correspondence alongside the applied layer plan.</summary>
    /// <param name="graph">The completed ordinary graph, including coordinate parents.</param>
    /// <param name="source">The original document with unchanged matrix and node identities.</param>
    /// <param name="resolvedFidelity">Complete source-indexed measurement results.</param>
    /// <param name="layers">The applied scene and layer selection.</param>
    /// <param name="affineNodes">The static factorization recipes applied before coordinate wrapping.</param>
    /// <param name="cancellationToken">Cancels bounded validation and metadata preparation.</param>
    internal static void Apply(ModelRoot graph, ModelDocument source, IReadOnlyList<ModelFidelityRow> resolvedFidelity,
        ModelGltfLayerPlan layers, IReadOnlyDictionary<int, ModelGltfAffineNode> affineNodes,
        CancellationToken cancellationToken = default)
    {
        Apply(graph, source, resolvedFidelity, layers, affineNodes, null, cancellationToken);
    }

    /// <summary>Retains original carriers using the actual prepared-to-final animation correspondence.</summary>
    /// <param name="graph">The completed ordinary output graph.</param>
    /// <param name="source">The unchanged original document and clip identities.</param>
    /// <param name="resolvedFidelity">Complete source-indexed measurement results.</param>
    /// <param name="layers">The applied scene and layer selection.</param>
    /// <param name="affineNodes">Applied static factorization recipes.</param>
    /// <param name="animationMap">Exact emitted correspondence, or null for legacy source/layer inference.</param>
    /// <param name="cancellationToken">Cancels bounded validation before graph publication.</param>
    internal static void Apply(ModelRoot graph, ModelDocument source, IReadOnlyList<ModelFidelityRow> resolvedFidelity,
        ModelGltfLayerPlan layers, IReadOnlyDictionary<int, ModelGltfAffineNode> affineNodes,
        ModelGltfAnimationMap? animationMap, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(layers);
        ArgumentNullException.ThrowIfNull(affineNodes);
        ApplyCore(graph, source, resolvedFidelity, layers, affineNodes, animationMap, cancellationToken);
    }

    /// <summary>Prepares both carrier profiles while keeping all validation and JSON allocation before graph mutation.</summary>
    /// <param name="graph">The prepared output graph.</param>
    /// <param name="source">The original document supplying typed metadata.</param>
    /// <param name="resolvedFidelity">The complete source-indexed feature rows.</param>
    /// <param name="layers">Optional applied layer selection; absence emits only source declarations.</param>
    /// <param name="affineNodes">Optional applied static affine recipes and their original matrices.</param>
    /// <param name="cancellationToken">Cancellation observed while preparing metadata.</param>
    /// <param name="animationMap">Exact emitted clip correspondence, or null for legacy source/layer playback inference.</param>
    /// <exception cref="ArgumentNullException">A required input is null.</exception>
    /// <exception cref="ArgumentException">The plan/source/graph correspondence or fidelity is invalid.</exception>
    /// <exception cref="NotSupportedException">The layer plan or bounded metadata is unsupported.</exception>
    /// <exception cref="OperationCanceledException">Cancellation is requested before publication.</exception>
    private static void ApplyCore(ModelRoot graph, ModelDocument source,
        IReadOnlyList<ModelFidelityRow> resolvedFidelity,
        ModelGltfLayerPlan? layers, IReadOnlyDictionary<int, ModelGltfAffineNode>? affineNodes,
        ModelGltfAnimationMap? animationMap, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(graph);
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(resolvedFidelity);
        cancellationToken.ThrowIfCancellationRequested();
        animationMap?.RequireCounts(source.Animations.Count, animationMap.PreparedCount, graph.LogicalAnimations.Count);
        if (layers is not null)
        {
            if (!ReferenceEquals(source, layers.Source))
            {
                throw new ArgumentException("The layer plan belongs to a different original document.", nameof(layers));
            }

            if (!layers.IsSupported)
            {
                throw new NotSupportedException(layers.Limitation);
            }

            if (graph.LogicalScenes.Count != layers.Scenes.Count)
            {
                throw new ArgumentException("The output scene count does not match the applied layer plan.",
                    nameof(graph));
            }
        }

        var billboardEvidence = ModelGltfBillboardEvidence.Create(source, cancellationToken);
        var report = new ModelFidelityReport(resolvedFidelity, cancellationToken);
        foreach (var row in report.Rows)
        {
            cancellationToken.ThrowIfCancellationRequested();
            ValidateTarget(source, row.Target);
        }

        var rows = report.Rows.OrderBy(row => row.Target.Kind).ThenBy(row => row.Target.Index)
            .ThenBy(row => row.Target.PrimitiveIndex).ThenBy(row => row.Target.MorphTargetIndex)
            .ThenBy(row => row.FeatureId, StringComparer.Ordinal).ToArray();
        ModelGltfFidelitySummary? summary = null;
        try
        {
            ReserveMetadata(source, rows, layers, affineNodes, billboardEvidence, cancellationToken);
        }
        catch (NotSupportedException)
        {
            // All other carriers undergo the same reservation again. Compaction changes only repeated fidelity. The
            // morph-only summary comes first, so every carrier it fits keeps its exact schema-2 form; element groups are
            // used only when it does not fit (or groups nothing).
            summary = ModelGltfFidelitySummary.Create(rows, cancellationToken);
            if (!TryReserveSummary(source, summary, layers, affineNodes, billboardEvidence, cancellationToken))
            {
                summary = ModelGltfFidelitySummary.CreateWithElements(rows, row => NormalProvenance(source, row),
                    row => ReservesRenderState(source, row), cancellationToken);
                if (!TryReserveSummary(source, summary, layers, affineNodes, billboardEvidence, cancellationToken))
                {
                    // The six-bytes-per-character estimate can still reject ordinary text in a large world mesh.
                    // Keep all structure and other carrier reservations; measure only bounded fidelity strings using
                    // the same default JSON escaping as publication. Existing successful schemas remain unchanged.
                    if (summary.Groups.Count == 0)
                    {
                        summary = null;
                    }

                    ReserveMetadata(source, summary?.Rows ?? rows, layers, affineNodes, billboardEvidence,
                        cancellationToken, summary?.Groups, true);
                }
            }
        }

        var extras = new JsonObject
        {
            ["multitoolUnits"] = Units(source.Units),
            ["multitoolBasis"] = Basis(source.SourceBasis),
            ["multitoolLayers"] = Layers(source, layers, cancellationToken),
            ["multitoolRenderState"] = RenderStates(source, rows, cancellationToken),
            ["multitoolFidelity"] = Fidelity(source, summary?.Rows ?? rows, summary, cancellationToken)
        };
        if (ModelGltfAnimationMetadata.Create(source, layers, cancellationToken, animationMap) is { } animationMetadata)
        {
            extras[ModelGltfAnimationMetadata.ExtrasName] = animationMetadata;
        }

        if (Billboards(source, billboardEvidence, cancellationToken) is { } billboards)
        {
            extras["multitoolBillboard"] = billboards;
        }

        if (source.ReflectedFaces is { } reflected)
        {
            extras["multitoolReflectedFaces"] = new JsonObject
            {
                ["rule"] = reflected.Rule.ToString(), ["provenance"] = reflected.Provenance.ToString(),
                ["evidence"] = reflected.Evidence
            };
        }

        if (affineNodes is { Count: > 0 })
        {
            extras["multitoolAffineTransforms"] = AffineTransforms(graph, source, affineNodes, cancellationToken);
        }

        if (source.SourceProvenance is { } provenance)
        {
            extras["multitoolSource"] = new JsonObject
            {
                ["relativePath"] = provenance.RelativePath,
                ["sha256"] = provenance.Sha256
            };
        }

        cancellationToken.ThrowIfCancellationRequested();
        if (Encoding.UTF8.GetByteCount(extras.ToJsonString()) > MaximumMetadataBytes)
        {
            throw new NotSupportedException("The GLB metadata exceeds the four MiB carrier budget.");
        }

        cancellationToken.ThrowIfCancellationRequested();
        graph.Extras = extras;
    }

    /// <summary>Reserves a summary's carriers, reporting an oversized or empty summary instead of throwing.</summary>
    /// <param name="source">The original metadata source.</param>
    /// <param name="summary">The candidate summary.</param>
    /// <param name="layers">Optional actual output selection.</param>
    /// <param name="affineNodes">Optional source matrices and helper identities.</param>
    /// <param name="billboardEvidence">The bounded exact-text billboard table.</param>
    /// <param name="cancellationToken">Cancellation observed for each row and layer.</param>
    /// <returns>True when the summary groups something and fits the carrier budget.</returns>
    private static bool TryReserveSummary(ModelDocument source, ModelGltfFidelitySummary summary,
        ModelGltfLayerPlan? layers, IReadOnlyDictionary<int, ModelGltfAffineNode>? affineNodes,
        ModelGltfBillboardEvidence billboardEvidence, CancellationToken cancellationToken)
    {
        if (summary.Groups.Count == 0)
        {
            return false;
        }

        try
        {
            ReserveMetadata(source, summary.Rows, layers, affineNodes, billboardEvidence, cancellationToken,
                summary.Groups);
            return true;
        }
        catch (NotSupportedException)
        {
            return false;
        }
    }

    /// <summary>
    ///     Whether a row adds a material render-state reservation of its own (a degraded material with render state),
    ///     which only an ungrouped row is charged, so such a row never joins an element group.
    /// </summary>
    /// <param name="source">The original document.</param>
    /// <param name="row">A validated fidelity row.</param>
    /// <returns>True for a degraded material row whose material carries render state.</returns>
    private static bool ReservesRenderState(ModelDocument source, ModelFidelityRow row)
    {
        return row.Target.Kind == SceneElementKind.Material && row.Outcome == ModelFidelityOutcome.Degraded &&
               source.Materials[row.Target.Index!.Value].RenderState is not null;
    }

    /// <summary>Bounds source text, collection overhead and worst-case JSON escaping before allocating a JSON tree.</summary>
    /// <param name="source">The original metadata source.</param>
    /// <param name="rows">Fidelity rows to reserve and validate.</param>
    /// <param name="layers">Optional actual output selection, including repeated per-scene layer IDs.</param>
    /// <param name="affineNodes">Optional source matrices and helper identities with fixed numeric metadata.</param>
    /// <param name="billboardEvidence">The bounded exact-text table shared by repeated billboard evidence fields.</param>
    /// <param name="cancellationToken">Cancellation observed for each row and layer.</param>
    /// <param name="groups">Optional compact morph declarations with exact source-target ranges.</param>
    /// <param name="exactFidelityText">Whether to count actual JSON escaping for already bounded fidelity strings.</param>
    /// <exception cref="ArgumentException">A fidelity row is null or targets a missing element.</exception>
    /// <exception cref="NotSupportedException">The conservative reservation exceeds the carrier budget.</exception>
    /// <exception cref="OperationCanceledException">Cancellation is requested.</exception>
    private static void ReserveMetadata(ModelDocument source, IReadOnlyList<ModelFidelityRow> rows,
        ModelGltfLayerPlan? layers,
        IReadOnlyDictionary<int, ModelGltfAffineNode>? affineNodes, ModelGltfBillboardEvidence billboardEvidence,
        CancellationToken cancellationToken, IReadOnlyList<ModelGltfFidelityGroup>? groups = null,
        bool exactFidelityText = false)
    {
        long reserved = 4096;
        Reserve(ref reserved, ModelGltfAnimationMetadata.Reservation(source, layers, cancellationToken));
        Reserve(ref reserved, (long)(affineNodes?.Count ?? 0) * 1024);
        ReserveText(ref reserved, source.Units?.Evidence);
        ReserveText(ref reserved, source.SourceBasis?.Evidence);
        ReserveText(ref reserved, source.ReflectedFaces?.Evidence);
        ReserveText(ref reserved, source.SourceProvenance?.RelativePath);
        ReserveText(ref reserved, source.SourceProvenance?.Sha256);
        Reserve(ref reserved, billboardEvidence.TableReservation);
        var degradedMaterials = new HashSet<int>();
        foreach (var row in rows)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (row is null)
            {
                throw new ArgumentException("A fidelity row is null.", nameof(rows));
            }

            ValidateTarget(source, row.Target);
            ReserveFidelityRow(ref reserved, row, exactFidelityText);
            if (NormalProvenance(source, row) is { } normals)
            {
                ReserveText(ref reserved, normals.RuleId);
            }

            if (row.Target.Kind == SceneElementKind.Material && row.Outcome == ModelFidelityOutcome.Degraded &&
                degradedMaterials.Add(row.Target.Index!.Value) &&
                source.Materials[row.Target.Index.Value].RenderState is { } state)
            {
                // All numeric fields, enum names and JSON structure fit this fixed reservation; evidence is separate.
                Reserve(ref reserved, 8192);
                if (state.ViewDepthOffset is not null)
                {
                    Reserve(ref reserved, 256);
                }

                ReserveText(ref reserved, state.ViewAngleOpacity?.Evidence);
            }
        }

        if (groups is not null)
        {
            foreach (var group in groups)
            {
                cancellationToken.ThrowIfCancellationRequested();
                ReserveFidelityRow(ref reserved, group.Row, exactFidelityText);
                // Includes the summary header, target descriptor and worst-case decimal Int32 range pairs.
                Reserve(ref reserved, 512 + (long)group.Ranges.Count * 32);
                if (group.NormalProvenance is { } normals)
                {
                    ReserveText(ref reserved, normals.RuleId);
                }

                // A token is 64 hex characters, quoted and separated; each target adds its own array.
                if (group.DescriptionValues is { } values)
                {
                    Reserve(ref reserved, 128 + values.Sum(static target => 8 + (long)target.Count * 72));
                }
            }
        }

        foreach (var node in source.Nodes)
        {
            cancellationToken.ThrowIfCancellationRequested();
            // The fixed typed schema has only enum names, numeric vectors and booleans.
            if (HasBillboard(node))
            {
                Reserve(ref reserved, 2048);
                Reserve(ref reserved, billboardEvidence.OccurrenceReservation(node.Billboard?.FacingEvidence));
                Reserve(ref reserved, billboardEvidence.OccurrenceReservation(node.Billboard?.ScheduleEvidence));
                Reserve(ref reserved, billboardEvidence.OccurrenceReservation(node.Billboard?.SourceScale?.Evidence));
            }
        }

        foreach (var layer in source.LayerSets)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Reserve(ref reserved, 256 + (long)layer.Members.Count * 12);
            ReserveText(ref reserved, layer.Id);
            ReserveText(ref reserved, layer.Label);
            ReserveText(ref reserved, layer.SourceKind);
            ReserveText(ref reserved, layer.ExclusiveGroup);
        }

        if (layers is null)
        {
            return;
        }

        Reserve(ref reserved, 256);
        foreach (var id in layers.Selection.Ids)
        {
            cancellationToken.ThrowIfCancellationRequested();
            ReserveText(ref reserved, id);
        }

        foreach (var scene in layers.Scenes)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Reserve(ref reserved, 256 + (long)scene.RootNodeIndices.Count * 12);
            ReserveText(ref reserved, scene.LayerId);
            foreach (var id in scene.SelectedLayerIds)
            {
                cancellationToken.ThrowIfCancellationRequested();
                ReserveText(ref reserved, id);
            }
        }
    }

    /// <summary>Reserves the fixed feature structure and the JSON escaping of its original bounded text.</summary>
    /// <param name="reserved">The accumulated bounded metadata reservation.</param>
    /// <param name="row">An original singleton or one representative compact declaration.</param>
    /// <param name="exactText">Whether to count actual default JSON escaping instead of its worst-case expansion.</param>
    /// <exception cref="NotSupportedException">The conservative four MiB reservation is exceeded.</exception>
    private static void ReserveFidelityRow(ref long reserved, ModelFidelityRow row, bool exactText = false)
    {
        Reserve(ref reserved, 1024);
        ReserveFidelityText(ref reserved, row.FeatureId, exactText);
        ReserveFidelityText(ref reserved, row.ReasonCode, exactText);
        ReserveFidelityText(ref reserved, row.Description, exactText);
        ReserveFidelityText(ref reserved, row.Bounds?.Domain, exactText);
        ReserveFidelityText(ref reserved, row.Bounds?.Unit, exactText);
    }

    /// <summary>Counts one fidelity string with the same default escaping used by the published JSON.</summary>
    /// <param name="reserved">The accumulated bounded metadata reservation.</param>
    /// <param name="value">A validated fidelity field, or null; never arbitrary source evidence.</param>
    /// <param name="exactText">Whether to use its escaped UTF-8 length instead of six bytes per UTF-16 character.</param>
    /// <remarks>
    ///     ModelFidelityRow and ModelFidelityBounds validate these fields before reservation. The largest is an
    ///     8,192-character description, whose escaped representation is at most 49,152 bytes. Every row and
    ///     group observes cancellation before entering this bounded operation. Other carriers keep their reservations.
    /// </remarks>
    /// <exception cref="NotSupportedException">The four MiB metadata reservation is exceeded.</exception>
    private static void ReserveFidelityText(ref long reserved, string? value, bool exactText)
    {
        if (!exactText)
        {
            ReserveText(ref reserved, value);
            return;
        }

        Reserve(ref reserved, 4 + (value is null ? 0 : JsonEncodedText.Encode(value).EncodedUtf8Bytes.Length));
    }

    /// <summary>Copies all sixteen original matrix values under exact source/output/helper indices.</summary>
    /// <param name="graph">The prepared graph used to check helper-parent correspondence.</param>
    /// <param name="source">The original matrix domain, never normalized in place.</param>
    /// <param name="recipes">The already budgeted static lowering recipes.</param>
    /// <param name="token">Cancels per node before root metadata publication.</param>
    /// <returns>A versioned row-major carrier; ordinary transforms already provide the rendered geometry.</returns>
    /// <exception cref="InvalidDataException">A helper or original node does not match the prepared graph.</exception>
    private static JsonObject AffineTransforms(ModelRoot graph, ModelDocument source,
        IReadOnlyDictionary<int, ModelGltfAffineNode> recipes, CancellationToken token)
    {
        var nodes = new JsonArray();
        foreach (var (index, recipe) in recipes)
        {
            token.ThrowIfCancellationRequested();
            if ((uint)index >= (uint)source.Nodes.Count || (uint)index >= (uint)graph.LogicalNodes.Count ||
                (uint)recipe.HelperNodeIndex >= (uint)graph.LogicalNodes.Count ||
                graph.LogicalNodes[index].VisualParent != graph.LogicalNodes[recipe.HelperNodeIndex] ||
                graph.LogicalNodes[index].LocalMatrix != recipe.Child.ToMatrix() ||
                graph.LogicalNodes[recipe.HelperNodeIndex].LocalMatrix != recipe.Parent.ToMatrix())
            {
                throw new InvalidDataException("The affine matrix carrier does not match its output helper hierarchy.");
            }

            var node = source.Nodes[index];
            var matrix = node.Granny2Transform is { } granny2
                ? granny2.ComposeWorld(Matrix4x4.Identity, token)
                : node.LocalTransform;
            var entry = new JsonObject
            {
                ["sourceNode"] = index, ["outputNode"] = index, ["helperNode"] = recipe.HelperNodeIndex,
                ["matrix"] = new JsonArray(matrix.M11, matrix.M12, matrix.M13, matrix.M14,
                    matrix.M21, matrix.M22, matrix.M23, matrix.M24, matrix.M31, matrix.M32, matrix.M33, matrix.M34,
                    matrix.M41, matrix.M42, matrix.M43, matrix.M44),
                ["maximumElementError"] = recipe.MaximumElementError
            };
            if (node.Granny2Transform is not null)
            {
                entry["matrixScope"] = "flagsAwareStaticDestinationCandidate";
            }

            nodes.Add(entry);
        }

        return new JsonObject { ["version"] = 1, ["convention"] = "row-vector row-major", ["nodes"] = nodes };
    }

    /// <summary>Reserves six UTF-8 JSON bytes per UTF-16 code unit, including quoted-string overhead.</summary>
    /// <param name="reserved">The running conservative reservation.</param>
    /// <param name="value">Optional source text, whose contents are never interpreted as JSON.</param>
    /// <exception cref="NotSupportedException">The reservation exceeds the carrier budget.</exception>
    private static void ReserveText(ref long reserved, string? value)
    {
        Reserve(ref reserved, 4 + (long)(value?.Length ?? 0) * 6);
    }

    /// <summary>Adds a bounded metadata reservation without truncating any source field.</summary>
    /// <param name="reserved">The running reservation, bounded after every addition.</param>
    /// <param name="additional">Nonnegative worst-case JSON bytes to add.</param>
    /// <exception cref="NotSupportedException">The reservation exceeds the carrier budget.</exception>
    private static void Reserve(ref long reserved, long additional)
    {
        reserved += additional;
        if (reserved > MaximumMetadataBytes)
        {
            throw new NotSupportedException("The GLB metadata exceeds the conservative four MiB carrier budget.");
        }
    }

    /// <summary>Rejects identities that cannot refer to the original document rather than emitting misleading targets.</summary>
    /// <param name="source">The document defining target domains.</param>
    /// <param name="target">The shape-validated original element reference.</param>
    /// <exception cref="ArgumentException">An index is outside its source domain.</exception>
    private static void ValidateTarget(ModelDocument source, SceneElementRef target)
    {
        var count = target.Kind switch
        {
            SceneElementKind.Document => 0,
            SceneElementKind.Scene => source.Scenes.Count,
            SceneElementKind.Node => source.Nodes.Count,
            SceneElementKind.Mesh or SceneElementKind.Primitive or SceneElementKind.MorphTarget => source.Meshes.Count,
            SceneElementKind.Material => source.Materials.Count,
            SceneElementKind.Image => source.Images.Count,
            SceneElementKind.Sampler => source.Samplers.Count,
            SceneElementKind.Skin => source.Skins.Count,
            SceneElementKind.Animation => source.Animations.Count,
            SceneElementKind.Palette => source.Palettes.Count,
            SceneElementKind.Camera => source.Cameras.Count,
            _ => throw new ArgumentException("The fidelity target domain is unknown.", nameof(target))
        };
        if ((target.Index is { } index && index >= count) ||
            (target.PrimitiveIndex is { } primitive &&
             primitive >= source.Meshes[target.Index!.Value].Primitives.Count) ||
            (target.MorphTargetIndex is { } morph && morph >= source.Meshes[target.Index!.Value]
                .Primitives[target.PrimitiveIndex!.Value].MorphTargets.Count))
        {
            throw new ArgumentException("A fidelity target is outside the original document.", nameof(target));
        }
    }

    /// <summary>Serializes source scale declarations without inventing meters for an undeclared source.</summary>
    /// <param name="units">Optional source units.</param>
    /// <returns>A small declaration object independent of output geometry scaling.</returns>
    private static JsonObject Units(SceneUnits? units)
    {
        return new JsonObject
        {
            ["scope"] = "SourceDeclaration", ["metersPerUnit"] = units?.MetersPerUnit,
            ["provenance"] = (units?.Provenance ?? SceneValueProvenance.Unknown).ToString(),
            ["evidence"] = units?.Evidence
        };
    }

    /// <summary>Serializes exact source directions without normalizing or inferring absent axes.</summary>
    /// <param name="basis">Optional source basis.</param>
    /// <returns>Source coordinate declarations and explicit unknown provenance where absent.</returns>
    private static JsonObject Basis(SceneSourceBasis? basis)
    {
        return new JsonObject
        {
            ["scope"] = "SourceDeclaration", ["up"] = Vector(basis?.Up), ["forward"] = Vector(basis?.Forward),
            ["right"] = Vector(basis?.Right),
            ["handedness"] = (basis?.Handedness ?? SceneHandedness.Unknown).ToString(),
            ["normalizedByReader"] = basis?.NormalizedByReader,
            ["provenance"] = (basis?.Provenance ?? SceneValueProvenance.Unknown).ToString(),
            ["evidence"] = basis?.Evidence
        };
    }

    /// <summary>Checks for a typed source billboard or a declared legacy presentation policy without guessing native kinds.</summary>
    /// <param name="node">The original indexed node.</param>
    /// <returns>Whether a billboard declaration needs a metadata carrier.</returns>
    private static bool HasBillboard(SceneNode node)
    {
        return node.Billboard is not null ||
               node.Presentation?.Billboard is not (null or SceneBillboardMode.None);
    }

    /// <summary>Retains exact billboard declarations separately from the static transforms drawn by generic GLB viewers.</summary>
    /// <param name="source">The original document defining node identities and source coordinates.</param>
    /// <param name="evidence">The deterministic exact-text interning decision.</param>
    /// <param name="cancellationToken">Cancellation observed for each node.</param>
    /// <returns>A source-indexed carrier, or null when no billboard is declared.</returns>
    /// <remarks>
    ///     Source pivots, directions and raw modes are not normalized, scaled or interpreted. Legacy
    ///     normalized presentation remains a distinct declaration and does not invent absent source state.
    /// </remarks>
    private static JsonObject? Billboards(ModelDocument source, ModelGltfBillboardEvidence evidence,
        CancellationToken cancellationToken)
    {
        JsonArray? nodes = null;
        for (var index = 0; index < source.Nodes.Count; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var node = source.Nodes[index];
            if (!HasBillboard(node))
            {
                continue;
            }

            nodes ??= new JsonArray();
            nodes.Add(new JsonObject
            {
                ["sourceNodeIndex"] = index,
                ["source"] = node.Billboard is { } billboard ? BillboardSource(billboard, evidence) : null,
                ["presentation"] = node.Presentation is { } presentation
                    ? new JsonObject
                    {
                        ["coordinateConvention"] = "YUpZFront",
                        ["billboard"] = presentation.Billboard.ToString(), ["isSky"] = presentation.IsSky
                    }
                    : null
            });
        }

        if (nodes is null)
        {
            return null;
        }

        var result = new JsonObject { ["scope"] = "SourceDeclarations", ["nodes"] = nodes };
        if (evidence.HasReferences)
        {
            result["schemaVersion"] = 2;
            result["evidence"] = evidence.ToJson(cancellationToken);
        }

        return result;
    }

    /// <summary>Retains exact source billboard semantics without adding undeclared fields to legacy carriers.</summary>
    /// <param name="billboard">The immutable source declaration, without normalized axes or inferred provenance.</param>
    /// <param name="evidence">The bounded string table used by reference fields.</param>
    /// <returns>Original carrier fields plus explicitly supplied extended semantics and evidence.</returns>
    private static JsonObject BillboardSource(SceneBillboard billboard, ModelGltfBillboardEvidence evidence)
    {
        var result = new JsonObject
        {
            ["coordinateScope"] = "SourceDeclaration",
            ["aim"] = billboard.Aim?.ToString(), ["lockedAxis"] = Vector(billboard.LockedAxis),
            ["rigid"] = billboard.Rigid, ["pivot"] = Vector(billboard.Pivot),
            ["anchor"] = Vector(billboard.Anchor), ["rawMode"] = billboard.RawMode,
            ["front"] = Vector(billboard.Front), ["up"] = Vector(billboard.Up),
            ["roll"] = billboard.Roll?.ToString()
        };
        if (billboard.LockedAxisFrame is { } frame)
        {
            result["lockedAxisFrame"] = frame.ToString();
        }

        if (billboard.Reflection is { } reflection)
        {
            result["reflection"] = Vector(reflection);
        }

        if (billboard.PlaneFallbackCosine is { } cosine)
        {
            result["planeFallbackCosine"] = cosine;
        }

        if (billboard.UnfacedDistanceSquared is { } distance)
        {
            result["unfacedDistanceSquared"] = distance;
        }

        if (billboard.PlaneFallbackEdge is { } edge)
        {
            result["planeFallbackEdge"] = edge;
        }

        if (billboard.FacingProvenance != SceneValueProvenance.Unknown)
        {
            result["facingProvenance"] = billboard.FacingProvenance.ToString();
        }

        evidence.Write(result, "facingEvidence", billboard.FacingEvidence);
        if (billboard.ScheduleProvenance != SceneValueProvenance.Unknown)
        {
            result["scheduleProvenance"] = billboard.ScheduleProvenance.ToString();
        }

        evidence.Write(result, "scheduleEvidence", billboard.ScheduleEvidence);
        if (billboard.SourceScale is { } scale)
        {
            var sourceScale = new JsonObject
            {
                ["restWorldScale"] = scale.RestWorldScale,
                ["provenance"] = scale.Provenance.ToString()
            };
            evidence.Write(sourceScale, "evidence", scale.Evidence);
            result["sourceScale"] = sourceScale;
        }

        return result;
    }

    /// <summary>Retains source declarations and, when supplied, the separately applied output-layer selection.</summary>
    /// <param name="source">The original layer declarations and node domain.</param>
    /// <param name="plan">Optional source-bound layer plan defining actual output scene order and membership.</param>
    /// <param name="cancellationToken">Cancellation checked during membership traversal.</param>
    /// <returns>Source-ordered declarations with explicitly source-relative node indices.</returns>
    /// <exception cref="ArgumentException">A layer member is outside the source node domain.</exception>
    /// <exception cref="OperationCanceledException">Cancellation is requested.</exception>
    private static JsonObject Layers(ModelDocument source, ModelGltfLayerPlan? plan,
        CancellationToken cancellationToken)
    {
        var layers = new JsonArray();
        for (var index = 0; index < source.LayerSets.Count; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var layer = source.LayerSets[index];
            var members = new JsonArray();
            foreach (var member in layer.Members)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (member >= source.Nodes.Count)
                {
                    throw new ArgumentException("A layer member is outside the source document.", nameof(source));
                }

                members.Add(JsonValue.Create(member));
            }

            layers.Add(new JsonObject
            {
                ["sourceIndex"] = index, ["id"] = layer.Id, ["label"] = layer.Label,
                ["sourceNodeIndices"] = members, ["defaultOn"] = layer.DefaultOn,
                ["sourceKind"] = layer.SourceKind, ["exclusiveGroup"] = layer.ExclusiveGroup
            });
        }

        var result = new JsonObject { ["scope"] = "SourceDeclarations", ["layers"] = layers };
        if (plan is not null)
        {
            result["outputSelection"] = LayerSelection(plan, cancellationToken);
        }

        return result;
    }

    /// <summary>Serializes the chosen mode and exact output-scene to source-scene/layer correspondence.</summary>
    /// <param name="plan">The already validated source-bound output plan.</param>
    /// <param name="cancellationToken">Cancellation observed for every repeated ID and root reference.</param>
    /// <returns>Selection metadata within the existing layer carrier, without duplicating geometry or source payloads.</returns>
    /// <exception cref="OperationCanceledException">Cancellation is requested.</exception>
    private static JsonObject LayerSelection(ModelGltfLayerPlan plan, CancellationToken cancellationToken)
    {
        var ids = new JsonArray();
        foreach (var id in plan.Selection.Ids)
        {
            cancellationToken.ThrowIfCancellationRequested();
            ids.Add(JsonValue.Create(id));
        }

        var scenes = new JsonArray();
        for (var index = 0; index < plan.Scenes.Count; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var scene = plan.Scenes[index];
            var selected = new JsonArray();
            foreach (var id in scene.SelectedLayerIds)
            {
                cancellationToken.ThrowIfCancellationRequested();
                selected.Add(JsonValue.Create(id));
            }

            var roots = new JsonArray();
            foreach (var root in scene.RootNodeIndices)
            {
                cancellationToken.ThrowIfCancellationRequested();
                roots.Add(JsonValue.Create(root));
            }

            scenes.Add(new JsonObject
            {
                ["outputSceneIndex"] = index, ["sourceSceneIndex"] = scene.SourceSceneIndex,
                ["layerId"] = scene.LayerId, ["selectedLayerIds"] = selected, ["sourceRootNodeIndices"] = roots
            });
        }

        return new JsonObject { ["mode"] = plan.Selection.Mode.ToString(), ["ids"] = ids, ["scenes"] = scenes };
    }

    /// <summary>Emits exact typed render declarations only for degraded source material identities.</summary>
    /// <param name="source">The source material domain.</param>
    /// <param name="rows">Canonically sorted fidelity rows.</param>
    /// <param name="cancellationToken">Cancellation checked for each candidate.</param>
    /// <returns>A material-index-ordered array, without native states or material extras.</returns>
    /// <exception cref="OperationCanceledException">Cancellation is requested.</exception>
    private static JsonArray RenderStates(ModelDocument source, IReadOnlyList<ModelFidelityRow> rows,
        CancellationToken cancellationToken)
    {
        var result = new JsonArray();
        var emitted = new HashSet<int>();
        foreach (var row in rows)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (row.Target.Kind != SceneElementKind.Material || row.Outcome != ModelFidelityOutcome.Degraded)
            {
                continue;
            }

            var index = row.Target.Index!.Value;
            if (!emitted.Add(index) || source.Materials[index].RenderState is not { } state)
            {
                continue;
            }

            result.Add(new JsonObject
                { ["target"] = Target(row.Target), ["scope"] = "SourceDeclaration", ["state"] = RenderState(state) });
        }

        return result;
    }

    /// <summary>Serializes a fixed typed render-state schema; future source metadata is not automatically admitted.</summary>
    /// <param name="state">The immutable source raster/shader declarations.</param>
    /// <returns>Explicit fields, retaining null declarations independently from disabled state.</returns>
    private static JsonObject RenderState(SceneRenderState state)
    {
        return new JsonObject
        {
            ["blend"] = state.Blend is { } blend
                ? new JsonObject
                {
                    ["enabled"] = blend.Enabled, ["colorEquation"] = Equation(blend.ColorEquation),
                    ["alphaEquation"] = Equation(blend.AlphaEquation)
                }
                : null,
            ["alphaTest"] = state.AlphaTest is { } alpha
                ? new JsonObject
                {
                    ["enabled"] = alpha.Enabled, ["compare"] = alpha.Compare.ToString(),
                    ["reference"] = alpha.Reference, ["rawReference"] = alpha.RawReference
                }
                : null,
            ["depth"] = state.Depth is { } depth
                ? new JsonObject
                {
                    ["test"] = depth.Test, ["write"] = depth.Write, ["compare"] = depth.Compare.ToString(),
                    ["constantBias"] = depth.ConstantBias, ["slopeBias"] = depth.SlopeBias
                }
                : null,
            ["viewDepthOffset"] = state.ViewDepthOffset is { } viewDepth
                ? new JsonObject
                {
                    ["perspectiveScale"] = viewDepth.PerspectiveScale,
                    ["perspectiveOffset"] = viewDepth.PerspectiveOffset,
                    ["orthographicOffset"] = viewDepth.OrthographicOffset
                }
                : null,
            ["stencil"] = state.Stencil is { } stencil
                ? new JsonObject
                {
                    ["drawMode"] = stencil.DrawMode.ToString(), ["test"] = StencilTest(stencil.Test)
                }
                : null,
            ["cull"] = state.Cull?.ToString(), ["frontFace"] = state.FrontFace?.ToString(),
            ["drawOrder"] = state.DrawOrder is { } order
                ? new JsonObject { ["priority"] = order.Priority, ["sort"] = order.Sort.ToString() }
                : null,
            ["vertexColorUse"] = state.VertexColorUse is { } color
                ? new JsonObject
                {
                    ["source"] = color.Source.ToString(), ["lighting"] = color.Lighting.ToString(),
                    ["neutralScale"] = Vector(color.NeutralScale), ["useAlphaForOpacity"] = color.UseAlphaForOpacity
                }
                : null,
            ["viewAngleOpacity"] = state.ViewAngleOpacity is { } opacity
                ? new JsonObject
                {
                    ["startCosine"] = opacity.StartCosine, ["stopCosine"] = opacity.StopCosine,
                    ["startOpacity"] = opacity.StartOpacity, ["stopOpacity"] = opacity.StopOpacity,
                    ["absoluteDot"] = opacity.AbsoluteDot, ["enabled"] = opacity.Enabled,
                    ["degenerateSpanTolerance"] = opacity.DegenerateSpanTolerance,
                    ["degenerateWeight"] = opacity.DegenerateWeight,
                    ["provenance"] = opacity.Provenance.ToString(), ["evidence"] = opacity.Evidence
                }
                : null
        };
    }

    /// <summary>Serializes both affine terms of a blend equation without reducing it to a named blend mode.</summary>
    /// <param name="equation">The exact typed equation.</param>
    /// <returns>The factors, operation and final clamping declaration.</returns>
    private static JsonObject Equation(SceneBlendEquation equation)
    {
        return new JsonObject
        {
            ["sourceFactor"] = Term(equation.SourceFactor), ["destinationFactor"] = Term(equation.DestinationFactor),
            ["operation"] = equation.Operation.ToString(), ["clamp"] = equation.Clamp
        };
    }

    /// <summary>Retains a blend factor's signed constants, scale and input expression.</summary>
    /// <param name="term">The immutable affine factor.</param>
    /// <returns>The exact component values and typed input selector.</returns>
    private static JsonObject Term(SceneBlendTerm term)
    {
        return new JsonObject
        {
            ["constant"] = Vector(term.Constant), ["scale"] = Vector(term.Scale), ["input"] = term.Input.ToString()
        };
    }

    /// <summary>Retains stencil masks and operations without narrowing their unsigned source width.</summary>
    /// <param name="test">The optional source test.</param>
    /// <returns>The typed state, or null when undeclared.</returns>
    private static JsonObject? StencilTest(SceneStencilTest? test)
    {
        return test is null
            ? null
            : new JsonObject
            {
                ["enabled"] = test.Enabled, ["compare"] = test.Compare.ToString(), ["reference"] = test.Reference,
                ["readMask"] = test.ReadMask, ["writeMask"] = test.WriteMask,
                ["failOperation"] = test.FailOperation.ToString(),
                ["depthFailOperation"] = test.DepthFailOperation.ToString(),
                ["passOperation"] = test.PassOperation.ToString()
            };
    }

    /// <summary>Serializes canonically ordered feature rows with exact source targets and explicit pending outcomes.</summary>
    /// <param name="source">The document establishing whether original-input provenance was supplied.</param>
    /// <param name="rows">Validated, sorted feature rows.</param>
    /// <param name="summary">Optional compact projection; absence preserves the original carrier schema.</param>
    /// <param name="cancellationToken">Cancellation checked for each row.</param>
    /// <returns>A typed fidelity summary without arbitrary source extras or raw payloads.</returns>
    /// <exception cref="OperationCanceledException">Cancellation is requested.</exception>
    private static JsonObject Fidelity(ModelDocument source, IReadOnlyList<ModelFidelityRow> rows,
        ModelGltfFidelitySummary? summary, CancellationToken cancellationToken)
    {
        var features = new JsonArray();
        foreach (var row in rows)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var feature = FidelityRow(row);
            if (NormalProvenance(source, row) is { } normals)
            {
                feature["sourceNormalProvenance"] = new JsonObject
                {
                    ["kind"] = normals.Kind.ToString(), ["ruleId"] = normals.RuleId
                };
            }

            features.Add(feature);
        }

        var result = new JsonObject
        {
            ["sourceProvenance"] = source.SourceProvenance is null ? "Unknown" : "ReaderSupplied", ["rows"] = features
        };
        if (summary is null)
        {
            return result;
        }

        result["schemaVersion"] = summary.Groups.Any(static group => group.IsElementGroup) ? 3 : 2;
        result["mode"] = "Summarized";
        result["sourceRowCount"] = summary.SourceRowCount;
        var groups = new JsonArray();
        foreach (var group in summary.Groups)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var ranges = new JsonArray();
            foreach (var (first, last) in group.Ranges)
            {
                cancellationToken.ThrowIfCancellationRequested();
                ranges.Add(new JsonArray(first, last));
            }

            var feature = FidelityRow(group.Row);
            feature.Remove("target");
            feature["targets"] = group.IsElementGroup
                ? new JsonObject
                {
                    ["kind"] = group.Row.Target.Kind.ToString(), ["primitiveIndex"] = group.Row.Target.PrimitiveIndex,
                    ["count"] = group.TargetCount, ["indexRanges"] = ranges
                }
                : new JsonObject
                {
                    ["kind"] = group.Row.Target.Kind.ToString(), ["index"] = group.Row.Target.Index,
                    ["primitiveIndex"] = group.Row.Target.PrimitiveIndex, ["count"] = group.TargetCount,
                    ["morphTargetRanges"] = ranges
                };
            if (group.NormalProvenance is { } normals)
            {
                feature["sourceNormalProvenance"] = new JsonObject
                {
                    ["kind"] = normals.Kind.ToString(), ["ruleId"] = normals.RuleId
                };
            }

            if (group.DescriptionValues is { } values)
            {
                var perTarget = new JsonArray();
                foreach (var target in values)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    var tokens = new JsonArray();
                    foreach (var value in target)
                    {
                        tokens.Add(JsonValue.Create(value));
                    }

                    perTarget.Add(tokens);
                }

                feature["descriptionValues"] = new JsonObject
                {
                    ["placeholder"] = ModelGltfFidelitySummary.HashPlaceholder, ["values"] = perTarget
                };
            }

            groups.Add(feature);
        }

        result["groups"] = groups;
        return result;
    }

    /// <summary>Serializes the declaration shared by a singleton or an explicitly grouped target set.</summary>
    /// <param name="row">The exact declaration, whose observed bound is a maximum only for a summarized group.</param>
    /// <returns>Fresh row JSON; grouped serialization replaces its representative target with an explicit target set.</returns>
    private static JsonObject FidelityRow(ModelFidelityRow row)
    {
        return new JsonObject
        {
            ["target"] = Target(row.Target), ["featureId"] = row.FeatureId,
            ["outcome"] = row.Outcome?.ToString() ?? "Pending",
            ["reasonCode"] = row.ReasonCode, ["description"] = row.Description,
            ["bounds"] = row.Bounds is { } bounds
                ? new JsonObject
                {
                    ["domain"] = bounds.Domain, ["unit"] = bounds.Unit, ["maximumError"] = bounds.MaximumError,
                    ["observedError"] = bounds.ObservedError
                }
                : null
        };
    }

    /// <summary>Resolves only the fixed normal-provenance feature to its exact original primitive declaration.</summary>
    /// <param name="source">The original source defining validated primitive targets.</param>
    /// <param name="row">A source-indexed fidelity row already checked by the metadata reservation.</param>
    /// <returns>The small typed provenance record, or null for any other feature.</returns>
    private static SceneNormalProvenance? NormalProvenance(ModelDocument source, ModelFidelityRow row)
    {
        return row.Target.Kind == SceneElementKind.Primitive && row.FeatureId == "geometry/source-normal-provenance"
            ? source.Meshes[row.Target.Index!.Value].Primitives[row.Target.PrimitiveIndex!.Value].NormalProvenance
            : null;
    }

    /// <summary>Serializes an original document target without substituting names for its nested identity.</summary>
    /// <param name="target">The validated source target.</param>
    /// <returns>A fixed-key identity object with null inapplicable indices.</returns>
    private static JsonObject Target(SceneElementRef target)
    {
        return new JsonObject
        {
            ["kind"] = target.Kind.ToString(), ["index"] = target.Index,
            ["primitiveIndex"] = target.PrimitiveIndex, ["morphTargetIndex"] = target.MorphTargetIndex
        };
    }

    /// <summary>Serializes an optional direction in explicit XYZ order.</summary>
    /// <param name="value">A source direction, or an unknown direction.</param>
    /// <returns>Three unchanged components, or null.</returns>
    private static JsonArray? Vector(Vector3? value)
    {
        return value is { } actual ? new JsonArray(actual.X, actual.Y, actual.Z) : null;
    }

    /// <summary>Serializes a source coefficient in explicit RGBA order.</summary>
    /// <param name="value">The exact finite component coefficients.</param>
    /// <returns>Four unchanged components.</returns>
    private static JsonArray Vector(Vector4 value)
    {
        return new JsonArray(value.X, value.Y, value.Z, value.W);
    }
}
