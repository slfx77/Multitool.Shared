namespace Slfx77.Multitool.Core.Models;

/// <summary>Admits timed layers and rejects mixed matrix/component ownership without decomposing matrices.</summary>
internal static class ScenePoseLayerValidation
{
    /// <summary>Validates each layer and records transform ownership in bounded caller-owned scratch.</summary>
    /// <param name="document">A document whose topology and animation channels already passed scene validation.</param>
    /// <param name="layers">Stable input identities in evaluation order.</param>
    /// <param name="targets">One byte per source node, cleared before use.</param>
    /// <param name="cancellationToken">Cancellation checked during layers and tracks.</param>
    internal static void Validate(SceneDocument document, IReadOnlyList<SceneAnimationLayer> layers,
        Span<byte> targets, CancellationToken cancellationToken)
    {
        targets.Clear();
        for (var index = 0; index < layers.Count; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var layer = layers[index];
            if ((uint)layer.ClipIndex >= (uint)document.Animations.Count)
                throw new ArgumentOutOfRangeException(nameof(layers), $"Layer {index} has an invalid clip index.");
            if (!float.IsFinite(layer.TimeSeconds) || layer.TimeSeconds < 0 ||
                !float.IsFinite(layer.Weight) || layer.Weight < 0)
                throw new ArgumentOutOfRangeException(nameof(layers), $"Layer {index} requires finite nonnegative time and weight.");
            if (layer.Weight == 0) continue;
            var clip = document.Animations[layer.ClipIndex];
            foreach (var track in clip.TransformTracks)
            {
                cancellationToken.ThrowIfCancellationRequested();
                MarkTarget(targets, track.NodeIndex, 1);
            }
            foreach (var track in clip.MatrixTracks)
            {
                cancellationToken.ThrowIfCancellationRequested();
                MarkTarget(targets, track.NodeIndex, 2);
            }
        }
        cancellationToken.ThrowIfCancellationRequested();
    }

    /// <summary>Rejects ambiguous ownership when positive layers drive both matrix and component channels.</summary>
    /// <param name="targets">Working ownership flags for the validated node domain.</param>
    /// <param name="nodeIndex">The exact source node.</param>
    /// <param name="kind">One for component channels or two for a full matrix.</param>
    private static void MarkTarget(Span<byte> targets, int nodeIndex, byte kind)
    {
        targets[nodeIndex] |= kind;
        if (targets[nodeIndex] == 3)
            throw new NotSupportedException($"Animation layers drive both a full matrix and transform components on node {nodeIndex}.");
    }
}
