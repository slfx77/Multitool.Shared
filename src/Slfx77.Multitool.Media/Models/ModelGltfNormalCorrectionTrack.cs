// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Retains one immutable generated normal channel after validating its complete domain exactly once.</summary>
/// <remarks>
///     Ownership adds no copied key/value buffers. Queries use the standalone enclosure kernel and perform
///     binary search plus crossed-segment work, without rescanning unrelated keys. This owner does not establish source
///     fidelity, emitted-document correspondence or playback definedness beyond the generated channel's declared policy.
/// </remarks>
internal sealed class ModelGltfNormalCorrectionTrack
{
    /// <summary>Validates every immutable key and weight, including values outside any eventual query window.</summary>
    /// <param name="track">The exact ordinary nine-lane generated channel to retain.</param>
    /// <param name="token">Cancels initial validation and publication.</param>
    /// <exception cref="ArgumentNullException">The track is null.</exception>
    /// <exception cref="InvalidDataException">A node, target, key or weight domain is malformed.</exception>
    /// <exception cref="NotSupportedException">The channel has unsupported interpolation, clocks or source policy.</exception>
    /// <exception cref="OperationCanceledException">Cancellation is requested before ownership is established.</exception>
    internal ModelGltfNormalCorrectionTrack(SceneMorphTrack track, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(track);
        token.ThrowIfCancellationRequested();
        ModelGltfNormalCorrectionBasis.ValidateTrack(track, token);
        token.ThrowIfCancellationRequested();
        Track = track;
    }

    /// <summary>The exact immutable emitted channel, retained for source/destination ownership checks.</summary>
    internal SceneMorphTrack Track { get; }

    /// <summary>Encloses one complete output window using already validated channel data and unchanged stored arithmetic.</summary>
    /// <param name="first">Inclusive finite output-time start.</param>
    /// <param name="last">Inclusive finite output-time end.</param>
    /// <param name="token">Cancels this query even when the channel or window was used previously.</param>
    /// <returns>Nine complete stored-weight component images.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The window is nonfinite or reversed.</exception>
    /// <exception cref="NotSupportedException">Required interpolation arithmetic cannot be qualified.</exception>
    /// <exception cref="OperationCanceledException">Cancellation is requested before publication.</exception>
    internal IReadOnlyList<SceneClockInterval> Enclose(float first, float last, CancellationToken token)
    {
        return ModelGltfNormalCorrectionBasis.EncloseOwnedWeights(this, first, last, token);
    }
}
