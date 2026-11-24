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
///         position row, and the world row of every node whose world placement moves a compared vertex when the
///         document has a clip. Unmeasured (final): the rest-phase position row, because only clip playback is
///         sampled; every normal, normal-amplitude and zero-normal row, because the sampling compares positions only;
///         and the world row of every other node. Unmeasured geometry rows are Degraded, as every row without an
///         established bound is in this writer, except the zero-normal count, which stays Metadata; an unmeasured world
///         row is Converted, because that node moves no compared vertex.
///     </para>
///     <para>
///         Reason codes carry the route's prefix (direct- or native-), so the importer of each route checks only its
///         own form.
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

    private const string RestText =
        "The true rest pose, with no clip playing, is not sampled: the saved file always plays one of its clips, and " +
        "only clip playback is compared with the source. No position bound is established for the rest pose; the " +
        "fixed limit is stated for reference.";

    private const string NormalText =
        "Normal directions are not compared: the saved-file sampling measures vertex positions only. No angular " +
        "bound is established for this phase; the fixed limit is stated for reference.";

    private const string AmplitudeText =
        "The change of raw stored normal length toward unit length is not measured: the saved-file sampling compares " +
        "vertex positions only.";

    private const string ZeroText =
        "Stored-zero normal pairs are not counted: the saved-file sampling compares vertex positions only, so the " +
        "direction Blender gives such a pair is not checked.";

    private const string PendingWorldText =
        "This node's world placement moves compared vertices. Its world matrix is not compared on its own; after the " +
        "save this row states the largest distance of any compared vertex from its source over every sampled clip.";

    private const string UnmeasuredWorldText =
        "No compared vertex depends on this node's world placement and its world matrix is not compared, so no bound " +
        "is stated. The node is still written by this route.";

    /// <summary>Returns the reason-code prefix of a native route.</summary>
    /// <param name="route">The direct or matrix-controller route.</param>
    /// <returns>direct- or native-.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The route is the ordinary route.</exception>
    internal static string Prefix(BlendExportRoute route)
    {
        return route switch
        {
            BlendExportRoute.DirectActions => "direct-",
            BlendExportRoute.MatrixControllers => "native-",
            _ => throw new ArgumentOutOfRangeException(nameof(route), route, "The ordinary route is not sampled.")
        };
    }

    /// <summary>The reason of a clip position row pending its sample.</summary>
    internal static string PendingPositionReason(string prefix) => prefix + "geometry-position-sample-pending";

    /// <summary>The reason of a sampled clip position row within the limit.</summary>
    internal static string SampledPositionReason(string prefix) => prefix + "geometry-position-sampled";

    /// <summary>The reason of a sampled clip position row beyond the limit.</summary>
    internal static string ExceededPositionReason(string prefix) => prefix + "geometry-saved-position-exceeded";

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

        return pending.FeatureId switch
        {
            PositionFeature when clip => Row(pending, ModelFidelityOutcome.Degraded, PendingPositionReason(prefix),
                PendingPositionText, BlendFidelityBounds.Position(optionScale)),
            PositionFeature => Row(pending, ModelFidelityOutcome.Degraded,
                prefix + "geometry-rest-position-unmeasured", RestText, BlendFidelityBounds.Position(optionScale)),
            NormalFeature => Row(pending, ModelFidelityOutcome.Degraded, prefix + "geometry-normal-unmeasured",
                NormalText, BlendFidelityBounds.Angle()),
            AmplitudeFeature => Row(pending, ModelFidelityOutcome.Degraded,
                prefix + "geometry-normal-amplitude-unmeasured", AmplitudeText, null),
            ZeroFeature => Row(pending, ModelFidelityOutcome.Metadata, prefix + "geometry-zero-normals-unmeasured",
                ZeroText, null),
            _ => throw new InvalidOperationException("A native geometry row names an unknown phase feature.")
        };
    }

    /// <summary>Builds the pre-sampling form of one planned node world row.</summary>
    /// <param name="pending">The planned pending row, keeping its identity.</param>
    /// <param name="route">The native route.</param>
    /// <param name="sampled">Whether the node moves a compared vertex and the document has a clip to sample.</param>
    /// <returns>A row pending its sample, or a final unmeasured row.</returns>
    internal static ModelFidelityRow World(ModelFidelityRow pending, BlendExportRoute route, bool sampled)
    {
        ArgumentNullException.ThrowIfNull(pending);
        var prefix = Prefix(route);
        return sampled
            ? Row(pending, ModelFidelityOutcome.Degraded, PendingWorldReason(prefix), PendingWorldText, null)
            : Row(pending, ModelFidelityOutcome.Converted, UnmeasuredWorldReason(prefix), UnmeasuredWorldText, null);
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

    /// <summary>Keeps the planned identity and replaces its assessment.</summary>
    private static ModelFidelityRow Row(ModelFidelityRow pending, ModelFidelityOutcome outcome, string reason,
        string description, ModelFidelityBounds? bounds)
    {
        return new ModelFidelityRow(pending.Target, pending.FeatureId, outcome, reason, description, bounds);
    }
}
