// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Admits the exact constant branch of ordinary matrix sampling without inferring a moving-curve policy.</summary>
internal static class ModelGltfSingletonMatrix
{
    /// <summary>Identifies a source whose validated ordinary sampler returns its one matrix before interpolation.</summary>
    /// <param name="track">The original source channel, including its unchanged key time and interpolation.</param>
    /// <returns>Whether the unclocked ordinary singleton shape has a constant output interpretation.</returns>
    internal static bool IsSupported(SceneMatrixTrack track)
    {
        return track.GrannySrt is null &&
               track.Interpolation != SceneMatrixInterpolation.Granny1Srt && track.Clock is null &&
               track.Times.Count == 1 && track.Matrices.Count == 1;
    }

    /// <summary>Validates the actual source and creates exact held matrix keys covering the complete admitted clip window.</summary>
    /// <param name="clip">Original clip; clocked clips retain the existing explicit refusal.</param>
    /// <param name="track">The original singleton channel, never rewritten to its node's different rest matrix.</param>
    /// <param name="token">Cancels validation and window selection.</param>
    /// <returns>One source-bound input for the existing affine factor and destination certificates.</returns>
    /// <exception cref="NotSupportedException">Moving, clocked or typed source behavior requires a separate certificate.</exception>
    internal static ModelGltfAnimatedAffineInput Prepare(SceneAnimation clip, SceneMatrixTrack track,
        CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (!IsSupported(track) || clip.Clock is not null)
        {
            throw new NotSupportedException(
                "Ordinary GLB matrix factoring currently requires an unclocked singleton channel and clip.");
        }

        _ = new SceneMatrixCurve(track, token);
        var duration = (float)ModelGltfGrannySrtInput.Window(clip, token).Seconds;
        return new ModelGltfAnimatedAffineInput(track, duration, token);
    }
}
