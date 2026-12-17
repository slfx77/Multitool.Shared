// SPDX-License-Identifier: 0BSD

using System.Globalization;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>
///     Decides at planning whether the saved file of an animated ordinary-route document is sampled before it is
///     published, and builds the ordinary route's saved-pose rows.
/// </summary>
/// <remarks>
///     <para>
///         The ordinary route writes node objects, armatures and stashed actions (Python/blender_import/actions.py),
///         so its saved file is sampled like the matrix-controller route's: the same schedule rule, the same pairing of
///         mesh objects with source draws, and in addition every corner normal of an unwelded Vertex-normal draw
///         (<see cref="BlendSavedPoseNormals" />). The decision is made once, here, so the plan and the write report
///         the same rows: <see cref="Request" /> is the request the write samples, or <see cref="Unmeasured" /> says
///         why nothing is sampled. A document is not sampled when it draws no mesh, has a camera-facing node (the
///         saved file turns it toward the scene camera, which the source pose does not), draws a mesh outside its
///         default scene, has a skinned node with a primitive without influences (left undeformed by the importer),
///         when its clips cannot be scheduled within the dense-sampling bound, when one time block exceeds the receipt
///         bound, or when the source pose evaluator refuses it. Such a file is published as before, with its rows
///         stating "Not measured" and the reason; it is never refused for it. Only the clips the package writes are
///         sampled and only they receive these rows: a clip the base admission drops (later-cut) has no action in the
///         file and keeps only its own Dropped rows, and a document whose clips are all dropped gets no saved-pose row
///         at all, as a document without clips.
///     </para>
///     <para>
///         Rows, identities kept from planning to the result so the registry's feature census holds:
///         <see cref="RestPositionFeature" /> and <see cref="RestNormalFeature" /> on the document (named as the GLB
///         writer's saved rest rows) are Metadata "Not measured", because the saved file holds no rest pose to play;
///         <see cref="PositionFeature" /> and <see cref="NormalFeature" /> on each clip are planned
///         Approximated with the limit as their observed error (the GLB writer's planned saved-pose row does the same),
///         marked pending the sample, and the write replaces them with the measurement
///         (<see cref="BlendSavedPoseMeasurement" />): Approximated within the limit, Degraded beyond it, the file
///         published either way. Unsampled, the clip rows are Metadata "Not measured" with the reason.
///     </para>
///     <para>
///         Once the saved file was measured, the planning-time hierarchy certificate rows
///         (transform/world-composition, node-world-composition-bounded or -partly-bounded) no longer decide anything
///         about clip playback, so <see cref="Restate" /> turns them into plain Metadata statements of the
///         certificate's number. They stay certificate rows in the plan and the package, because the importer reads
///         them as the authority for its direct-matrix hierarchy layout (blender_import/hierarchy.py,
///         _animation_hierarchy_bounds).
///     </para>
/// </remarks>
internal sealed class BlendOrdinarySampling
{
    /// <summary>The per-clip saved-file position feature of the ordinary route.</summary>
    internal const string PositionFeature = "geometry/saved-pose-position";

    /// <summary>The per-clip saved-file normal feature of the ordinary route.</summary>
    internal const string NormalFeature = "geometry/saved-pose-normal";

    /// <summary>The document's saved rest position feature, as the GLB writer names it.</summary>
    internal const string RestPositionFeature = "geometry/saved-rest-position";

    /// <summary>The document's saved rest normal feature, as the GLB writer names it.</summary>
    internal const string RestNormalFeature = "geometry/saved-rest-normal";

    /// <summary>The reason of a world certificate row restated after the saved file was measured.</summary>
    internal const string WorldStatementReason = "ordinary-world-composition-certificate-stated";

    private const string WorldFeature = "transform/world-composition";

    private const string NotMeasured =
        " Nothing here is known to be wrong; the row is Metadata because no measurement exists that could be " +
        "Approximated or Degraded.";

    private const string RestPositionText =
        "Not measured: the saved file holds no rest pose to play. Every animated object takes its pose from the " +
        "active clip's action, its stored transform holds that clip's first frame, and the rest values of animated " +
        "components survive only as metadata (mt_local_matrix and the source carrier), which a readback would " +
        "reconstruct rather than measure. Each clip's rows state the measurement of playback. This row states no " +
        "position bound and none is implied." + NotMeasured;

    private const string RestNormalText =
        "Not measured: the saved file holds no rest pose to play, so rest normals are not compared; each clip's " +
        "normal row states the measurement of playback. This row states no angular bound and none is implied." +
        NotMeasured;

    private const string PlannedPositionText =
        "Planned: the saved .blend is opened in Blender after it is written and before it is published, and every " +
        "vertex is compared with its source at every key time of this clip and at 32 equal steps between adjacent " +
        "key times. The writer replaces this row with that measurement before it returns: Approximated with the " +
        "measured distance within 0.5 mm times the export scale, Degraded beyond it, the file published either way. " +
        "Until then the observed error is the limit the measurement is held to, not a measurement; the saved file's " +
        "own carrier holds this planned row.";

    private const string PlannedNormalText =
        "Planned: the same samples compare every corner normal Blender evaluates for an unwelded Vertex-normal draw " +
        "with its source vertex normal, carried by the inverse transposes of its joint matrices blended by the " +
        "vertex weights. The writer replaces this row with that measurement before it returns: Approximated within " +
        "0.1 degree, Degraded beyond it, Not measured when no corner is compared. Until then the observed error is " +
        "the limit, not a measurement; the saved file's own carrier holds this planned row.";

    private readonly HashSet<int> _written;

    private BlendOrdinarySampling(BlendSavedPoseRequest? request, string? unmeasured, IEnumerable<int> written)
    {
        Request = request;
        Unmeasured = unmeasured;
        _written = [..written];
    }

    /// <summary>The request the write samples, or null when the file is not sampled.</summary>
    internal BlendSavedPoseRequest? Request { get; }

    /// <summary>Why the file is not sampled, as a sentence fragment, or null when it is sampled.</summary>
    internal string? Unmeasured { get; }

    /// <summary>Decides whether an ordinary-route document's saved file is sampled.</summary>
    /// <param name="document">The exact structurally validated source.</param>
    /// <param name="preparation">The plan's candidate owner, whose keys the package writes.</param>
    /// <param name="token">Cancels scheduling and evaluator preparation.</param>
    /// <returns>
    ///     Null for a document that writes no clip; otherwise the request or the reason it is not sampled.
    /// </returns>
    internal static BlendOrdinarySampling? Plan(ModelDocument document, BlendGrannySrtPreparation preparation,
        CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(preparation);
        if (document.Animations.Count == 0)
        {
            return null;
        }

        // A clip the base admission drops is not packaged, so the saved file holds no action for it.
        var skins = BlendAnimationSkinAdmission.Create(document, token);
        var presentation = BlendAnimationPresentationAdmission.Create(document, token);
        var written = Enumerable.Range(0, document.Animations.Count).Where(clip =>
            BlendAnimationAdmission.Unsupported(document, document.Animations[clip], skins, presentation, token) is
                null).ToArray();
        if (written.Length == 0)
        {
            return null;
        }

        if (Qualify(document, token) is { } reason)
        {
            return new BlendOrdinarySampling(null, reason, written);
        }

        BlendSavedPoseRequest request;
        try
        {
            request = BlendSavedPoseRequest.FromOrdinary(document, preparation, written, token);
        }
        catch (NotSupportedException error)
        {
            return new BlendOrdinarySampling(null, "its clips cannot be scheduled for sampling: " + error.Message,
                written);
        }

        if (BlendSavedPoseAcceptance.Unaffordable(document, request, token) is { } bound)
        {
            return new BlendOrdinarySampling(null, bound, written);
        }

        try
        {
            _ = BlendSavedPoseSession.CreateEvaluator(document, BlendExportRoute.Ordinary, token);
        }
        catch (InvalidDataException error)
        {
            return new BlendOrdinarySampling(null,
                "the source pose evaluator the comparison needs refuses this document: " + error.Message, written);
        }

        return new BlendOrdinarySampling(request, null, written);
    }

    /// <summary>Adds the rest-phase rows and every written clip's planned or not-measured rows.</summary>
    /// <param name="document">The exact source.</param>
    /// <param name="optionScale">The finite positive output scale of the position limit.</param>
    /// <param name="rows">The plan's rows.</param>
    internal void AddRows(ModelDocument document, double optionScale, List<ModelFidelityRow> rows)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(rows);
        var prefix = BlendSavedPoseRows.Prefix(BlendExportRoute.Ordinary);
        var rest = new SceneElementRef(SceneElementKind.Document);
        rows.Add(new ModelFidelityRow(rest, RestPositionFeature, ModelFidelityOutcome.Metadata,
            BlendSavedPoseRows.UnmeasuredRestReason(prefix), RestPositionText));
        rows.Add(new ModelFidelityRow(rest, RestNormalFeature, ModelFidelityOutcome.Metadata,
            BlendSavedPoseRows.UnmeasuredNormalReason(prefix), RestNormalText));
        var limit = BlendFidelityBounds.PositionMaximumMeters * optionScale;
        for (var clip = 0; clip < document.Animations.Count; clip++)
        {
            // A dropped clip has no action in the file, so nothing about its saved playback can be stated.
            if (!_written.Contains(clip))
            {
                continue;
            }

            var target = new SceneElementRef(SceneElementKind.Animation, clip);
            if (Request is null)
            {
                var because = " " + char.ToUpperInvariant(Unmeasured![0]) + Unmeasured[1..] + ".";
                rows.Add(new ModelFidelityRow(target, PositionFeature, ModelFidelityOutcome.Metadata,
                    BlendSavedPoseRows.UnmeasuredPositionReason(prefix),
                    "Not measured: the saved file of this clip is not sampled, so no vertex is compared with its " +
                    "source." + because + " This row states no position bound and none is implied; the clip is " +
                    "still written as its animation rows describe." + NotMeasured));
                rows.Add(new ModelFidelityRow(target, NormalFeature, ModelFidelityOutcome.Metadata,
                    BlendSavedPoseRows.UnmeasuredNormalReason(prefix),
                    "Not measured: the saved file of this clip is not sampled, so no normal is compared with its " +
                    "source." + because + " This row states no angular bound and none is implied." + NotMeasured));
                continue;
            }

            rows.Add(new ModelFidelityRow(target, PositionFeature, ModelFidelityOutcome.Approximated,
                BlendSavedPoseRows.PendingPositionReason(prefix), PlannedPositionText,
                BlendFidelityBounds.Position(optionScale, limit)));
            rows.Add(new ModelFidelityRow(target, NormalFeature, ModelFidelityOutcome.Approximated,
                BlendSavedPoseRows.PendingNormalReason(prefix), PlannedNormalText,
                BlendFidelityBounds.Angle(BlendFidelityBounds.AngleMaximumDegrees)));
        }
    }

    /// <summary>
    ///     Restates every planning-time hierarchy certificate row as a plain statement once the saved file was
    ///     measured, keeping its identity.
    /// </summary>
    /// <param name="report">The measured report.</param>
    /// <param name="token">Cancels copying the rows.</param>
    /// <returns>The same identities in the same order.</returns>
    internal static ModelFidelityReport Restate(ModelFidelityReport report, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(report);
        var rows = new ModelFidelityRow[report.Rows.Count];
        for (var index = 0; index < rows.Length; index++)
        {
            token.ThrowIfCancellationRequested();
            var row = report.Rows[index];
            if (row.FeatureId == WorldFeature && row.Target.Kind == SceneElementKind.Node &&
                row.ReasonCode is BlendReasonCodes.NodeWorldCompositionBounded or
                    BlendReasonCodes.NodeWorldCompositionPartlyBounded)
            {
                var bound = row.Bounds is { } bounds
                    ? string.Format(CultureInfo.InvariantCulture, " bounded this node's {0} by {1:R} {2}",
                        bounds.Domain, bounds.MaximumError, bounds.Unit)
                    : " bounded this node's output world matrix";
                row = new ModelFidelityRow(row.Target, row.FeatureId, ModelFidelityOutcome.Metadata,
                    WorldStatementReason,
                    "Planning statement, not a bound: the Blender hierarchy certificate" + bound + ", and the " +
                    "importer built this node's direct-matrix layout on that certificate. The saved file's clip " +
                    "playback was then measured; its clip rows " + PositionFeature + " and " + NormalFeature +
                    " decide this file's fidelity, so this row claims no bound.");
            }

            rows[index] = row;
        }

        return new ModelFidelityReport(rows, token);
    }

    /// <summary>States why a document's saved file cannot be compared draw by draw, or returns null.</summary>
    private static string? Qualify(ModelDocument document, CancellationToken token)
    {
        var reached = Reached(document, token);
        var draws = 0;
        for (var index = 0; index < document.Nodes.Count; index++)
        {
            token.ThrowIfCancellationRequested();
            var node = document.Nodes[index];
            if (node.Billboard is not null || BlendBillboardConstraints.IsCameraFacing(node))
            {
                return string.Format(CultureInfo.InvariantCulture,
                    "node {0} is camera-facing, and the saved file turns it toward the scene camera, a placement the " +
                    "source pose does not include", index);
            }

            if (node.MeshIndex is not { } mesh)
            {
                continue;
            }

            if (!reached[index])
            {
                return string.Format(CultureInfo.InvariantCulture,
                    "node {0} draws a mesh outside the default scene, which the source pose evaluator does not pose",
                    index);
            }

            var primitives = document.Meshes[mesh].Primitives;
            for (var primitive = 0; primitive < primitives.Count; primitive++)
            {
                if (node.SkinIndex is not null && primitives[primitive].SkinInfluences is null)
                {
                    return string.Format(CultureInfo.InvariantCulture,
                        "skinned node {0} draws primitive {1} without influences, which the importer leaves " +
                        "undeformed", index, primitive);
                }

                draws++;
            }
        }

        return draws == 0 ? "the document draws no mesh, so no vertex can be compared" : null;
    }

    /// <summary>Marks every node the default scene reaches from its roots.</summary>
    private static bool[] Reached(ModelDocument document, CancellationToken token)
    {
        var reached = new bool[document.Nodes.Count];
        var pending = new Stack<int>(document.Scenes[document.DefaultSceneIndex].RootNodeIndices);
        while (pending.Count != 0)
        {
            token.ThrowIfCancellationRequested();
            var node = pending.Pop();
            if ((uint)node >= (uint)reached.Length || reached[node])
            {
                continue;
            }

            reached[node] = true;
            foreach (var child in document.Nodes[node].Children)
            {
                pending.Push(child);
            }
        }

        return reached;
    }
}
