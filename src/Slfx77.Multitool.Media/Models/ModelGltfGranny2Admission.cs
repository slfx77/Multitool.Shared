// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Refuses raw Granny 2 arithmetic until a separate glTF lowering is implemented.</summary>
internal static class ModelGltfGranny2Admission
{
    /// <summary>The missing conversion shared by GLB planning and direct graph construction.</summary>
    internal const string Limitation =
        "Raw Granny 2 transform or four-weight skin arithmetic has no implemented glTF lowering. The complete output is refused; source skin, rest and animation channels cannot be replaced by generic arithmetic or Granny 1 conversion.";

    /// <summary>Reports original node and clip identities before any legacy transform preparation.</summary>
    /// <param name="source">The complete source document.</param>
    /// <param name="token">Cancels source traversal.</param>
    /// <returns>One explicit unsupported row per typed rest node and affected complete clip.</returns>
    internal static IEnumerable<ModelFidelityRow> Rows(ModelDocument source, CancellationToken token)
    {
        for (var mesh = 0; mesh < source.Meshes.Count; mesh++)
        {
            token.ThrowIfCancellationRequested();
            for (var primitive = 0; primitive < source.Meshes[mesh].Primitives.Count; primitive++)
            {
                token.ThrowIfCancellationRequested();
                if (source.Meshes[mesh].Primitives[primitive].SkinInfluences?.Granny2FourWeightBytes is not null)
                    yield return new ModelFidelityRow(new SceneElementRef(SceneElementKind.Primitive, mesh, primitive),
                        "skin/granny2-source", ModelFidelityOutcome.Degraded, "skin.granny2-unsupported", Limitation);
            }
        }
        for (var index = 0; index < source.Nodes.Count; index++)
        {
            token.ThrowIfCancellationRequested();
            if (source.Nodes[index].Granny2Transform is not null)
                yield return new ModelFidelityRow(new SceneElementRef(SceneElementKind.Node, index),
                    "transform/granny2-source", ModelFidelityOutcome.Degraded, "node.granny2-unsupported", Limitation);
        }
        for (var index = 0; index < source.Animations.Count; index++)
        {
            token.ThrowIfCancellationRequested();
            foreach (var track in source.Animations[index].MatrixTracks)
            {
                token.ThrowIfCancellationRequested();
                if (track.Granny2Srt is null && track.Interpolation != SceneMatrixInterpolation.Granny2Srt) continue;
                yield return new ModelFidelityRow(new SceneElementRef(SceneElementKind.Animation, index),
                    "clip/granny2-source", ModelFidelityOutcome.Degraded, "animation.granny2-unsupported", Limitation);
                break;
            }
        }
    }

    /// <summary>Refuses every direct graph intent before any raw source can be discarded.</summary>
    /// <param name="source">The complete source document.</param>
    /// <param name="token">Cancels source traversal.</param>
    /// <exception cref="NotSupportedException">A typed Granny 2 rest or clip requires a dedicated lowering.</exception>
    internal static void RequireSupported(ModelDocument source, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (Rows(source, token).Any()) throw new NotSupportedException(Limitation);
    }
}
