// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Models;

/// <summary>Identifies animation paths for which a rest-only source scalar cannot establish a sampled source scalar.</summary>
public static class SceneBillboardSourceScaleAnalysis
{
    /// <summary>Propagates scale-driving channels and unproved matrix changes to their descendants without sampling keys.</summary>
    /// <param name="document">The structurally validated immutable scene; source nodes remain unchanged.</param>
    /// <param name="cancellationToken">Cancels channel, matrix-key and descendant traversal.</param>
    /// <returns>True per node whose ancestry requires separated animated source-scale data. This is not a sign proof.</returns>
    /// <exception cref="ArgumentNullException">The document is null.</exception>
    /// <exception cref="OperationCanceledException">Analysis is canceled before a complete result is returned.</exception>
    /// <remarks>
    ///     Ordinary translation and rotation do not drive scale. Any driven scale channel, including a positive
    ///     constant, needs source-scale separation rather than inference from a decomposed matrix. Matrix animation is
    ///     admitted only when its complete supported interpolation preserves the rest basis. Cost is linear in nodes,
    ///     edges, channels and visited matrix keys, with node-bounded auxiliary storage.
    /// </remarks>
    public static bool[] FindAnimatedScalePaths(ModelDocument document, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(document);
        cancellationToken.ThrowIfCancellationRequested();
        var affected = new bool[document.Nodes.Count];
        var pending = new Queue<int>();
        foreach (var clip in document.Animations)
        {
            cancellationToken.ThrowIfCancellationRequested();
            foreach (var track in clip.TransformTracks)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (track.Property == SceneTransformProperty.Scale &&
                    track.State != SceneAnimationChannelState.NotDriven)
                    Mark(track.NodeIndex, affected, pending);
            }

            foreach (var track in clip.MatrixTracks)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (!SceneBillboardAnimationAdmission.PreservesBasis(track,
                        document.Nodes[track.NodeIndex].LocalTransform, cancellationToken))
                    Mark(track.NodeIndex, affected, pending);
            }

            foreach (var basis in clip.TransformBases)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (!SceneBillboardAnimationAdmission.IsTranslation(basis.PostTransform))
                    Mark(basis.NodeIndex, affected, pending);
            }
        }

        while (pending.TryDequeue(out var index))
        {
            cancellationToken.ThrowIfCancellationRequested();
            foreach (var child in document.Nodes[index].Children)
            {
                cancellationToken.ThrowIfCancellationRequested();
                Mark(child, affected, pending);
            }
        }

        return affected;
    }

    /// <summary>Queues an affected node once, bounding work even when several clips drive the same ancestry.</summary>
    /// <param name="index">The structurally validated node index.</param>
    /// <param name="affected">The owned result mask.</param>
    /// <param name="pending">The pending descendant traversal.</param>
    private static void Mark(int index, bool[] affected, Queue<int> pending)
    {
        if (affected[index]) return;
        affected[index] = true;
        pending.Enqueue(index);
    }
}
