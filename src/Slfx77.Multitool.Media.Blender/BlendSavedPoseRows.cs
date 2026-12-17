// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>
///     Builds the native geometry and node world rows of a write whose saved file is sampled instead of proved, as the
///     write packages them before Blender runs.
/// </summary>
/// <remarks>
///     <para>
///         Both native routes plan the same pending identities: four geometry rows (position, normal, normal amplitude
///         and zero normals) for the rest phase and for every clip, and one transform/world-composition row per node.
///         Without a proof, the write resolves them in two steps. Before Blender runs, each row receives the form built
///         here. After the save, <see cref="BlendSavedPoseMeasurement" /> replaces each row this class marks as pending
///         a sample with the measured row; every other row is final as built here.
///     </para>
///     <para>
///         Pending a sample (outcome Degraded, no observed error, replaced before the write returns): each clip's
///         position row, on the direct route each clip's normal row too (its sampling reads corner normals, see
///         <see cref="BlendSavedPoseRequest.FromSource" />), and the world row of every node whose world placement moves
///         a compared vertex when the document has a clip. Not measured (final): the rest-phase position and normal
///         rows, because only clip playback is sampled; on the matrix-controller route every normal row, because its
///         sampling compares positions only; every normal-amplitude and zero-normal row, because no route compares raw
///         stored normal lengths or counts stored-zero pairs; and the world row of every other node.
///     </para>
///     <para>
///         A row that is not measured is Metadata with no bounds, and its description begins "Not measured: ". No
///         measurement exists that could be Approximated within a bound, and nothing is known to be wrong to call it
///         Degraded, so it neither claims nor denies a bound; a limit it names is stated in its text only, because a
///         bound without an observed error reads as a measurement that missed its limit. Its feature identity and
///         reason code are kept, so the feature census does not change.
///     </para>
///     <para>
///         Reason codes carry the route's prefix (direct-, native- or ordinary-), so the importer of each route checks
///         only its own form. The ordinary route plans its own rows (<see cref="BlendOrdinarySampling" />) with the
///         same reason composition; this class only names them for it.
///     </para>
/// </remarks>
internal static class BlendSavedPoseRows
{
    /// <summary>The per-phase position feature.</summary>
    internal const string PositionFeature = "geometry/native-position";

    /// <summary>The per-phase normal-direction feature.</summary>
    internal const string NormalFeature = "geometry/native-normal";

    /// <summary>The per-phase raw normal amplitude feature.</summary>
    internal const string AmplitudeFeature = "geometry/native-normal-amplitude";

    /// <summary>The per-phase stored-zero normal count feature.</summary>
    internal const string ZeroFeature = "geometry/native-zero-normals";

    /// <summary>The per-node world composition feature.</summary>
    internal const string WorldFeature = "transform/world-composition";

    private const string PendingPositionText =
        "The saved .blend is opened in Blender after it is written and before it is published, and every vertex is " +
        "compared with its source at every key time of this clip and at 32 equal steps between adjacent key times. " +
        "The writer replaces this row with that measurement before it returns, so a package or saved file that " +
        "carries this row has not been measured yet.";

    private const string NotMeasured =
        " Nothing here is known to be wrong; the row is Metadata because no measurement exists that could be " +
        "Approximated or Degraded.";

    private const string RestText =
        "Not measured: the true rest pose, with no clip playing, is not compared with the source. The saved file " +
        "always plays one of its clips, and only clip playback is sampled; each clip's position row states that " +
        "measurement. This row states no position bound and none is implied: the 0.5 mm limit the clip rows are " +
        "held to is not applied to the rest pose." + NotMeasured;

    private const string NormalText =
        "Not measured: normal directions are not compared with the source in this phase; the saved-file sampling " +
        "compares vertex positions only. This row states no angular bound and none is implied: the 0.1 degree " +
        "limit a normal comparison would be held to is not applied here." + NotMeasured;

    private const string PendingNormalText =
        "The saved .blend is opened in Blender after it is written and before it is published, and the corner " +
        "normals Blender evaluates are compared with the source normals at every key time of this clip and at 32 " +
        "equal steps between adjacent key times. The writer replaces this row with that measurement before it " +
        "returns, so a package or saved file that carries this row has not been measured yet.";

    private const string DirectRestNormalText =
        "Not measured: the true rest pose, with no clip playing, is not sampled, so its normal directions are not " +
        "compared with the source; each clip's normal row states the measured worst angle of that clip. This row " +
        "states no angular bound and none is implied: the 0.1 degree limit the clip rows are held to is not applied " +
        "to the rest pose." + NotMeasured;

    private const string AmplitudeText =
        "Not measured: the change of raw stored normal length toward unit length is not compared in this phase; " +
        "the saved-file sampling compares vertex positions only. This row states no bound." + NotMeasured;

    private const string ZeroText =
        "Not measured: stored-zero normal pairs are not counted in this phase, so the direction Blender gives such a " +
        "pair is not checked; the saved-file sampling compares vertex positions only. This row states no count." +
        NotMeasured;

    private const string DirectAmplitudeText =
        "Not measured: the change of raw stored normal length toward unit length is not compared in this phase; " +
        "the saved-file sampling compares positions and normal directions, not stored lengths. This row states no " +
        "bound." + NotMeasured;

    private const string DirectZeroText =
        "Not measured: stored-zero normal pairs are not counted in this phase; the saved-file sampling compares " +
        "positions and normal directions, and a corner whose source normal has no direction is skipped and counted " +
        "on the clip's normal row. This row states no count." + NotMeasured;

    private const string PendingWorldText =
        "This node's world placement moves compared vertices. Its world matrix is not compared on its own; after the " +
        "save this row states the largest distance of any compared vertex from its source over every sampled clip.";

    private const string UnmeasuredWorldText =
        "Not measured: this node's world matrix is not compared with the source, and no compared vertex depends on " +
        "its world placement, so the saved-file sampling does not reach it. This row states no bound and none is " +
        "implied. The node is still written by this route." + NotMeasured;

    /// <summary>Returns the reason-code prefix of a sampled route.</summary>
    /// <param name="route">The direct, matrix-controller or ordinary route.</param>
    /// <returns>direct-, native- or ordinary-.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The route is not a known route.</exception>
    internal static string Prefix(BlendExportRoute route)
    {
        return route switch
        {
            BlendExportRoute.DirectActions => "direct-",
            BlendExportRoute.MatrixControllers => "native-",
            BlendExportRoute.Ordinary => "ordinary-",
            _ => throw new ArgumentOutOfRangeException(nameof(route), route, "The route is not known.")
        };
    }

    /// <summary>The reason of a clip position row pending its sample.</summary>
    internal static string PendingPositionReason(string prefix) => prefix + "geometry-position-sample-pending";

    /// <summary>The reason of a sampled clip position row within the limit.</summary>
    internal static string SampledPositionReason(string prefix) => prefix + "geometry-position-sampled";

    /// <summary>The reason of a sampled clip position row beyond the limit.</summary>
    internal static string ExceededPositionReason(string prefix) => prefix + "geometry-saved-position-exceeded";

    /// <summary>The reason of a clip position row that is not measured.</summary>
    internal static string UnmeasuredPositionReason(string prefix) => prefix + "geometry-position-unmeasured";

    /// <summary>The reason of a clip normal row pending its sample.</summary>
    internal static string PendingNormalReason(string prefix) => prefix + "geometry-normal-sample-pending";

    /// <summary>The reason of a sampled clip normal row within the limit.</summary>
    internal static string SampledNormalReason(string prefix) => prefix + "geometry-normal-sampled";

    /// <summary>The reason of a sampled clip normal row beyond the limit.</summary>
    internal static string ExceededNormalReason(string prefix) => prefix + "geometry-saved-normal-exceeded";

    /// <summary>The reason of a rest or clip normal row that is not measured.</summary>
    internal static string UnmeasuredNormalReason(string prefix) => prefix + "geometry-normal-unmeasured";

    /// <summary>The reason of a rest position row that is not measured.</summary>
    internal static string UnmeasuredRestReason(string prefix) => prefix + "geometry-rest-position-unmeasured";

    /// <summary>The reason of a node world row pending its sample.</summary>
    internal static string PendingWorldReason(string prefix) => prefix + "world-composition-sample-pending";

    /// <summary>The reason of a sampled node world row within the limit.</summary>
    internal static string SampledWorldReason(string prefix) => prefix + "world-composition-sampled";

    /// <summary>The reason of a sampled node world row beyond the limit.</summary>
    internal static string ExceededWorldReason(string prefix) => prefix + "world-composition-saved-position-exceeded";

    /// <summary>The reason of a node world row that is not measured.</summary>
    internal static string UnmeasuredWorldReason(string prefix) => prefix + "world-composition-unmeasured";

    /// <summary>Builds the pre-sampling form of one planned rest or clip geometry row.</summary>
    /// <param name="pending">The planned pending row, keeping its identity.</param>
    /// <param name="route">The native route.</param>
    /// <param name="optionScale">The finite positive output scale of the position limit.</param>
    /// <returns>The row the package carries.</returns>
    /// <exception cref="InvalidOperationException">The row is not a rest or clip geometry row.</exception>
    internal static ModelFidelityRow Phase(ModelFidelityRow pending, BlendExportRoute route, double optionScale)
    {
        ArgumentNullException.ThrowIfNull(pending);
        var prefix = Prefix(route);
        var clip = pending.Target.Kind == SceneElementKind.Animation;
        if (!clip && pending.Target.Kind != SceneElementKind.Document)
        {
            throw new InvalidOperationException("A native geometry row must belong to the rest phase or a clip.");
        }

        // The direct route's sampling reads corner normals (BlendSavedPoseRequest.FromSource); the matrix route's
        // reads positions only.
        var direct = route == BlendExportRoute.DirectActions;
        return pending.FeatureId switch
        {
            PositionFeature when clip => Row(pending, ModelFidelityOutcome.Degraded, PendingPositionReason(prefix),
                PendingPositionText, BlendFidelityBounds.Position(optionScale)),
            PositionFeature => Unmeasured(pending, UnmeasuredRestReason(prefix), RestText),
            NormalFeature when clip && direct => Row(pending, ModelFidelityOutcome.Degraded,
                PendingNormalReason(prefix), PendingNormalText, BlendFidelityBounds.Angle()),
            NormalFeature when direct => Unmeasured(pending, UnmeasuredNormalReason(prefix), DirectRestNormalText),
            NormalFeature => Unmeasured(pending, UnmeasuredNormalReason(prefix), NormalText),
            AmplitudeFeature => Unmeasured(pending, prefix + "geometry-normal-amplitude-unmeasured",
                direct ? DirectAmplitudeText : AmplitudeText),
            ZeroFeature => Unmeasured(pending, prefix + "geometry-zero-normals-unmeasured",
                direct ? DirectZeroText : ZeroText),
            _ => throw new InvalidOperationException("A native geometry row names an unknown phase feature.")
        };
    }

    /// <summary>Builds the pre-sampling form of one planned node world row.</summary>
    /// <param name="pending">The planned pending row, keeping its identity.</param>
    /// <param name="route">The native route.</param>
    /// <param name="sampled">Whether the node moves a compared vertex and the document has a clip to sample.</param>
    /// <returns>A row pending its sample, or a final row that is not measured.</returns>
    internal static ModelFidelityRow World(ModelFidelityRow pending, BlendExportRoute route, bool sampled)
    {
        ArgumentNullException.ThrowIfNull(pending);
        var prefix = Prefix(route);
        return sampled
            ? Row(pending, ModelFidelityOutcome.Degraded, PendingWorldReason(prefix), PendingWorldText, null)
            : Unmeasured(pending, UnmeasuredWorldReason(prefix), UnmeasuredWorldText);
    }

    /// <summary>Marks every node whose world placement moves a vertex the saved-pose check compares.</summary>
    /// <param name="document">The exact source.</param>
    /// <param name="token">Cancels the traversal.</param>
    /// <returns>For each node, whether it is such a node.</returns>
    /// <remarks>
    ///     A skinned draw moves with the joints that carry a nonzero weight in it and their ancestors (an inverse-bind
    ///     skin ignores its mesh node's own placement); an unskinned draw moves with its node and that node's
    ///     ancestors, which includes the joint a rigid binding is attached under.
    /// </remarks>
    internal static bool[] PlacingNodes(ModelDocument document, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(document);
        var parents = new int[document.Nodes.Count];
        Array.Fill(parents, -1);
        for (var index = 0; index < parents.Length; index++)
        {
            foreach (var child in document.Nodes[index].Children)
            {
                if ((uint)child < (uint)parents.Length)
                {
                    parents[child] = index;
                }
            }
        }

        var placing = new bool[parents.Length];
        for (var index = 0; index < parents.Length; index++)
        {
            token.ThrowIfCancellationRequested();
            var node = document.Nodes[index];
            if (node.MeshIndex is not { } mesh)
            {
                continue;
            }

            if (node.SkinIndex is not { } skin)
            {
                Mark(placing, parents, index);
                continue;
            }

            var joints = document.Skins[skin].JointNodeIndices;
            foreach (var primitive in document.Meshes[mesh].Primitives)
            {
                if (primitive.SkinInfluences is not { } influences)
                {
                    continue;
                }

                for (var lane = 0; lane < influences.JointIndices.Count; lane++)
                {
                    var palette = influences.JointIndices[lane];
                    if (influences.Weights[lane] != 0 && (uint)palette < (uint)joints.Count)
                    {
                        Mark(placing, parents, joints[palette]);
                    }
                }
            }
        }

        return placing;
    }

    /// <summary>Marks a node and every unmarked ancestor; a marked node's ancestors are already marked.</summary>
    private static void Mark(bool[] placing, int[] parents, int node)
    {
        while (node >= 0 && node < placing.Length && !placing[node])
        {
            placing[node] = true;
            node = parents[node];
        }
    }

    /// <summary>Keeps the planned identity of a row that is not measured: Metadata, with no bounds.</summary>
    private static ModelFidelityRow Unmeasured(ModelFidelityRow pending, string reason, string description)
    {
        return Row(pending, ModelFidelityOutcome.Metadata, reason, description, null);
    }

    /// <summary>Keeps the planned identity and replaces its assessment.</summary>
    private static ModelFidelityRow Row(ModelFidelityRow pending, ModelFidelityOutcome outcome, string reason,
        string description, ModelFidelityBounds? bounds)
    {
        return new ModelFidelityRow(pending.Target, pending.FeatureId, outcome, reason, description, bounds);
    }
}
