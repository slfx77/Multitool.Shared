// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Identifies native Granny 2 sources and prevents uncertified direct graph conversion.</summary>
internal static class ModelGltfGranny2Admission
{
    /// <summary>The guard retained by direct graph construction and unsupported source plans.</summary>
    internal const string Limitation =
        "Raw Granny 2 transform or four-weight skin arithmetic, or an exact rigid palette world, requires certified model-writer lowering. Direct graph conversion and unimplemented clip conversion are refused; source skin, rest and animation channels cannot be replaced by generic arithmetic or Granny 1 conversion.";

    /// <summary>Reports original node and clip identities before any legacy transform preparation.</summary>
    /// <param name="source">The complete source document.</param>
    /// <param name="token">Cancels source traversal.</param>
    /// <returns>Explicit unsupported rows for raw skin, typed rest, rigid bindings and affected complete clips.</returns>
    internal static IEnumerable<ModelFidelityRow> Rows(ModelDocument source, CancellationToken token)
    {
        for (var mesh = 0; mesh < source.Meshes.Count; mesh++)
        {
            token.ThrowIfCancellationRequested();
            for (var primitive = 0; primitive < source.Meshes[mesh].Primitives.Count; primitive++)
            {
                token.ThrowIfCancellationRequested();
                if (source.Meshes[mesh].Primitives[primitive].SkinInfluences?.Granny2FourWeightBytes is not null)
                {
                    yield return new ModelFidelityRow(new SceneElementRef(SceneElementKind.Primitive, mesh, primitive),
                        "skin/granny2-source", ModelFidelityOutcome.Degraded, "skin.granny2-unsupported", Limitation);
                }
            }
        }

        for (var index = 0; index < source.Nodes.Count; index++)
        {
            token.ThrowIfCancellationRequested();
            if (source.Nodes[index].RigidSkinBinding is not null)
            {
                yield return new ModelFidelityRow(new SceneElementRef(SceneElementKind.Node, index),
                    "transform/rigid-skin-binding", ModelFidelityOutcome.Degraded, "node.rigid-skin-unsupported",
                    "An exact rigid palette world requires certified static lowering; direct graph conversion and animated conversion are refused.");
            }

            if (source.Nodes[index].Granny2Transform is not null)
            {
                yield return new ModelFidelityRow(new SceneElementRef(SceneElementKind.Node, index),
                    "transform/granny2-source", ModelFidelityOutcome.Degraded, "node.granny2-unsupported", Limitation);
            }
        }

        for (var index = 0; index < source.Animations.Count; index++)
        {
            token.ThrowIfCancellationRequested();
            foreach (var track in source.Animations[index].MatrixTracks)
            {
                token.ThrowIfCancellationRequested();
                if (track.Granny2Srt is null && track.Interpolation != SceneMatrixInterpolation.Granny2Srt)
                {
                    continue;
                }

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
        if (Rows(source, token).Any())
        {
            throw new NotSupportedException(Limitation);
        }
    }
}
