// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Removes redundant clock proof boundaries without changing admitted affine mappings.</summary>
internal static class SceneClockPieceCoalescer
{
    /// <summary>Combines exact affine continuations in place before their source keys are emitted.</summary>
    /// <param name="pieces">Owned, ordered, already certified clock pieces; no certificate is recalculated.</param>
    /// <param name="token">Cancels traversal before unpublished output is returned.</param>
    /// <remarks>
    ///     Traversal takes linear time and constant auxiliary space. Source jumps, different slopes and
    ///     differing held source values remain separate. The caller retains every original piece's error evidence;
    ///     subsequent emission still inserts all authored source knots. Cancellation may leave this private list
    ///     partially compacted, so it must not be published or reused after cancellation.
    /// </remarks>
    /// <exception cref="OperationCanceledException">The caller canceled the unpublished conversion.</exception>
    internal static void Coalesce(List<SceneClockPiece> pieces, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (pieces.Count < 2)
        {
            return;
        }

        var retained = pieces[0];
        var write = 0;
        for (var read = 1; read < pieces.Count; read++)
        {
            token.ThrowIfCancellationRequested();
            var next = pieces[read];
            if (IsContinuation(retained, next))
            {
                retained = retained with { OutputStop = next.OutputStop, SourceStop = next.SourceStop };
            }
            else
            {
                pieces[write++] = retained;
                retained = next;
            }
        }

        token.ThrowIfCancellationRequested();
        pieces[write++] = retained;
        pieces.RemoveRange(write, pieces.Count - write);
    }

    /// <summary>Requires touching endpoints and the same affine equation, without tolerance-based merging.</summary>
    /// <param name="left">The retained piece whose start and slope remain unchanged.</param>
    /// <param name="right">The next certified piece.</param>
    /// <returns>True only when both right endpoints lie exactly on the retained line and their declared slopes agree.</returns>
    private static bool IsContinuation(SceneClockPiece left, SceneClockPiece right)
    {
        return left.OutputStop.Equals(right.OutputStart) && left.SourceStop.Equals(right.SourceStart) &&
               left.Slope.Equals(right.Slope) &&
               (left.SourceStart + left.Slope * (right.OutputStart - left.OutputStart)).Equals(right.SourceStart) &&
               (left.SourceStart + left.Slope * (right.OutputStop - left.OutputStart)).Equals(right.SourceStop) &&
               (right.SourceStart + right.Slope * (right.OutputStop - right.OutputStart)).Equals(right.SourceStop);
    }
}
