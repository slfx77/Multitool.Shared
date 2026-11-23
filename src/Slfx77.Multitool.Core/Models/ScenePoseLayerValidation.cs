namespace Slfx77.Multitool.Core.Models;

/// <summary>Admits timed layers and rejects mixed matrix/component ownership without decomposing matrices.</summary>
internal static class ScenePoseLayerValidation
{
    /// <summary>Marks nodes requiring complete affine sampling across all contributing transform layers.</summary>
    internal const byte TransformBasis = 4;

    /// <summary>Marks native Granny 2 nodes whose single full-weight contribution must not enter generic blending.</summary>
    private const byte Granny2Contribution = 16;

    /// <summary>Validates each layer and records transform ownership in bounded caller-owned scratch.</summary>
    /// <param name="document">A document whose topology and animation channels already passed scene validation.</param>
    /// <param name="layers">Stable input identities in evaluation order.</param>
    /// <param name="targets">One byte per source node, cleared before use.</param>
    /// <param name="cancellationToken">Cancellation checked during layers and tracks.</param>
    internal static void Validate(ModelDocument document, IReadOnlyList<SceneAnimationLayer> layers,
        Span<byte> targets, CancellationToken cancellationToken)
    {
        targets.Clear();
        for (var index = 0; index < layers.Count; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var layer = layers[index];
            if ((uint)layer.ClipIndex >= (uint)document.Animations.Count)
            {
                throw new ArgumentOutOfRangeException(nameof(layers), $"Layer {index} has an invalid clip index.");
            }

            if (!float.IsFinite(layer.TimeSeconds) || layer.TimeSeconds < 0 ||
                !float.IsFinite(layer.Weight) || layer.Weight < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(layers),
                    $"Layer {index} requires finite nonnegative time and weight.");
            }

            if (layer.Weight == 0)
            {
                continue;
            }

            var clip = document.Animations[layer.ClipIndex];
            foreach (var track in clip.TransformTracks)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (track.State == SceneAnimationChannelState.NotDriven)
                {
                    continue;
                }

                MarkTarget(targets, track.NodeIndex, 1);
            }

            foreach (var track in clip.EulerRotationTracks)
            {
                cancellationToken.ThrowIfCancellationRequested();
                MarkTarget(targets, track.NodeIndex, 1);
            }

            foreach (var track in clip.MatrixTracks)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (track.Granny2Srt is not null)
                {
                    if (!layer.Weight.Equals(1f) || targets[track.NodeIndex] != 0)
                    {
                        throw new NotSupportedException(
                            "Granny 2 channels require exactly one full-weight contribution per node; native partial or multiple-control blending is not implemented.");
                    }

                    MarkTarget(targets, track.NodeIndex, 2 | Granny2Contribution);
                    continue;
                }

                MarkTarget(targets, track.NodeIndex, 2);
            }

            foreach (var basis in clip.TransformBases)
            {
                cancellationToken.ThrowIfCancellationRequested();
                MarkTarget(targets, basis.NodeIndex, 1 | TransformBasis);
            }
        }

        cancellationToken.ThrowIfCancellationRequested();
    }

    /// <summary>Rejects ambiguous ownership when positive layers drive both matrix and component channels.</summary>
    /// <param name="targets">Working ownership flags for the validated node domain.</param>
    /// <param name="nodeIndex">The exact source node.</param>
    /// <param name="kind">Component or full-matrix ownership, optionally including the transform-basis flag.</param>
    private static void MarkTarget(Span<byte> targets, int nodeIndex, byte kind)
    {
        if ((targets[nodeIndex] & Granny2Contribution) != 0)
        {
            throw new NotSupportedException($"A second animation contribution targets Granny 2 node {nodeIndex}.");
        }

        targets[nodeIndex] |= kind;
        if ((targets[nodeIndex] & 3) == 3)
        {
            throw new NotSupportedException(
                $"Animation layers drive both a full matrix and transform components on node {nodeIndex}.");
        }
    }
}
