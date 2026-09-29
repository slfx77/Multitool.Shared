// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Models.Composition;

/// <summary>Rebases one validated animation clip while sharing its immutable key payloads across scene placements.</summary>
internal static class ModelCompositionAnimation
{
    /// <summary>Offsets every exact node target without resampling channels or changing source clip metadata.</summary>
    /// <param name="source">The immutable clip whose channel counts and source domains were admitted by composition.</param>
    /// <param name="nodeOffset">The nonnegative first output index of the appended source node domain.</param>
    /// <param name="materialOffset">The nonnegative first output index of the shared source material domain.</param>
    /// <param name="cancellationToken">Cancels between tracks and before returning the completed clip.</param>
    /// <returns>
    ///     A clip preserving source order, name, duration, clocks, timing provenance, events, extras,
    ///     interpolation, matrix values, source policies and shared key buffers, with resolved accumulation roots rebased.
    /// </returns>
    /// <exception cref="ArgumentNullException">The source clip is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The node offset or a resulting node index is negative.</exception>
    /// <exception cref="OverflowException">A rebased node index cannot be represented by an Int32.</exception>
    /// <exception cref="OperationCanceledException">Cancellation is requested; no partial clip is returned.</exception>
    internal static SceneAnimation Create(SceneAnimation source, int nodeOffset, int materialOffset,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentOutOfRangeException.ThrowIfNegative(nodeOffset);
        ArgumentOutOfRangeException.ThrowIfNegative(materialOffset);
        cancellationToken.ThrowIfCancellationRequested();
        var morphs = new SceneMorphTrack[source.MorphTracks.Count];
        for (var index = 0; index < morphs.Length; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var track = source.MorphTracks[index];
            morphs[index] = track.WithNodeIndex(checked(track.NodeIndex + nodeOffset));
        }

        var transforms = new SceneTransformTrack[source.TransformTracks.Count];
        for (var index = 0; index < transforms.Length; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var track = source.TransformTracks[index];
            transforms[index] = track.WithNodeIndex(checked(track.NodeIndex + nodeOffset));
        }

        var matrices = new SceneMatrixTrack[source.MatrixTracks.Count];
        for (var index = 0; index < matrices.Length; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var track = source.MatrixTracks[index];
            matrices[index] = track.WithNodeIndex(checked(track.NodeIndex + nodeOffset));
        }

        var bases = new SceneTransformBasis[source.TransformBases.Count];
        for (var index = 0; index < bases.Length; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var basis = source.TransformBases[index];
            var nodeIndex = checked(basis.NodeIndex + nodeOffset);
            ArgumentOutOfRangeException.ThrowIfNegative(nodeIndex);
            bases[index] = new SceneTransformBasis(nodeIndex, basis.PostTransform);
        }

        var eulers = new SceneEulerRotationTrack[source.EulerRotationTracks.Count];
        for (var index = 0; index < eulers.Length; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var track = source.EulerRotationTracks[index];
            eulers[index] = track.WithNodeIndex(checked(track.NodeIndex + nodeOffset));
        }

        var properties = new ScenePropertyTrack[source.PropertyTracks.Count];
        for (var index = 0; index < properties.Length; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var track = source.PropertyTracks[index];
            var target = track.Target;
            var offset = target.Kind == ScenePropertyKind.NodeVisibility ? nodeOffset : materialOffset;
            properties[index] = track.WithTarget(new ScenePropertyTarget(target.Kind,
                checked(target.Index + offset), target.LayerIndex));
        }

        var morphTargets = new SceneMorphTargetTrack[source.MorphTargetTracks.Count];
        for (var index = 0; index < morphTargets.Length; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var track = source.MorphTargetTracks[index];
            morphTargets[index] = track.WithNodeIndex(checked(track.NodeIndex + nodeOffset));
        }

        cancellationToken.ThrowIfCancellationRequested();
        var result = new SceneAnimation(source.Name, morphs, source.ExtrasJson, transforms, matrices,
            source.DurationSeconds, bases, source.Clock, source.Timing, source.Events,
            source.SourcePolicy?.WithNodeOffset(nodeOffset), eulers, properties, morphTargets);
        cancellationToken.ThrowIfCancellationRequested();
        return result;
    }
}
