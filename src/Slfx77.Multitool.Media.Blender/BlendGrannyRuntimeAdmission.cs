// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>Rejects known incompatible metadata before staging a qualified Granny SRT export.</summary>
/// <remarks>
/// The existing metadata-only probe can report only 5.1 (Windows PE reports 5.1.0.0), not the runtime patch.
/// A candidate here is not verified: the existing importer checks bpy.app.version and build_hash inside the
/// already bounded export process before creating scene data. Package-only inspection remains available.
/// </remarks>
internal static class BlendGrannyRuntimeAdmission
{
    /// <summary>Admits only a possible 5.1.1 runtime when typed Granny SRT curves require the qualified scalar evaluator.</summary>
    /// <param name="document">The complete unchanged source document.</param>
    /// <param name="metadataVersion">The existing locator's version observation; this is not runtime verification.</param>
    /// <param name="token">Cancels the bounded source-channel traversal.</param>
    /// <exception cref="NotSupportedException">A typed SRT source names a known incompatible or unidentified candidate.</exception>
    internal static void RequireCandidate(ModelDocument document, Version? metadataVersion, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        foreach (var clip in document.Animations)
        {
            token.ThrowIfCancellationRequested();
            foreach (var track in clip.MatrixTracks)
            {
                token.ThrowIfCancellationRequested();
                if (track.GrannySrt is null) continue;
                if (metadataVersion is { Major: 5, Minor: 1, Build: >= -1 and <= 1, Revision: <= 0 }) return;
                throw new NotSupportedException(
                    $"Qualified Granny SRT export requires Blender 5.1.1 (build b70da489d7f4); candidate metadata is {metadataVersion?.ToString() ?? "unknown"}. The importer verifies the exact runtime before creating scene data.");
            }
        }
    }
}
