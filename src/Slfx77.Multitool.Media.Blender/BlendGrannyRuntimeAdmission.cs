// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>Rejects known incompatible metadata before staging a qualified Granny SRT export.</summary>
/// <remarks>
///     The existing metadata-only probe can report only 5.1 (Windows PE reports 5.1.0.0), not the runtime patch.
///     A candidate here is not verified: the existing importer checks bpy.app.version and build_hash inside the
///     already bounded export process before creating scene data. Package-only inspection remains available.
/// </remarks>
internal static class BlendGrannyRuntimeAdmission
{
    /// <summary>Admits only a possible 5.1.1 runtime for native layouts, raw source geometry or typed Granny SRT curves.</summary>
    /// <param name="document">The complete unchanged source document.</param>
    /// <param name="metadataVersion">The existing locator's version observation; this is not runtime verification.</param>
    /// <param name="token">Cancels the bounded source-channel traversal.</param>
    /// <exception cref="NotSupportedException">A typed SRT source names a known incompatible or unidentified candidate.</exception>
    internal static void RequireCandidate(ModelDocument document, Version? metadataVersion, CancellationToken token)
    {
        RequireCandidate(document, metadataVersion, null, token);
    }

    /// <summary>Includes an explicit rest-only native layout in the existing metadata candidate guard.</summary>
    /// <param name="document">The complete unchanged source document.</param>
    /// <param name="metadataVersion">The locator's metadata-only version observation.</param>
    /// <param name="nativeLayout">Optional exact-source native layout, including a rest-only matrix execution.</param>
    /// <param name="token">Cancels the bounded source traversal.</param>
    /// <exception cref="NotSupportedException">Native execution names a known incompatible or unidentified candidate.</exception>
    internal static void RequireCandidate(ModelDocument document, Version? metadataVersion,
        BlendNativeHierarchyLayout? nativeLayout, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        nativeLayout?.RequireSource(document);
        if (nativeLayout is not null || RequiresQualifiedRuntime(document, token))
        {
            RequireVersion(metadataVersion);
        }
    }

    /// <summary>Recognizes source arithmetic that uses the exact qualified importer even without executable clips.</summary>
    /// <param name="document">The complete original source.</param>
    /// <param name="token">Cancels each bounded source visit.</param>
    /// <returns>Whether native source declarations require the exact runtime.</returns>
    private static bool RequiresQualifiedRuntime(ModelDocument document, CancellationToken token)
    {
        foreach (var node in document.Nodes)
        {
            token.ThrowIfCancellationRequested();
            if (node.Granny2Transform is not null || node.WorldComposition != SceneWorldComposition.Standard)
            {
                return true;
            }
        }

        foreach (var clip in document.Animations)
        {
            token.ThrowIfCancellationRequested();
            foreach (var track in clip.MatrixTracks)
            {
                token.ThrowIfCancellationRequested();
                if (track.GrannySrt is not null || track.Granny2Srt is not null ||
                    track.Interpolation is SceneMatrixInterpolation.Granny1Srt or SceneMatrixInterpolation.Granny2Srt)
                {
                    return true;
                }
            }
        }

        foreach (var primitives in document.Meshes.Select(static mesh => mesh.Primitives))
        {
            token.ThrowIfCancellationRequested();
            foreach (var primitive in primitives)
            {
                token.ThrowIfCancellationRequested();
                if (primitive.SkinInfluences?.Granny2FourWeightBytes is not null)
                {
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>Defers exact patch/hash verification to the existing importer while rejecting known incompatible metadata.</summary>
    /// <param name="metadataVersion">The existing metadata-only locator observation.</param>
    private static void RequireVersion(Version? metadataVersion)
    {
        if (metadataVersion is { Major: 5, Minor: 1, Build: >= -1 and <= 1, Revision: <= 0 })
        {
            return;
        }

        throw new NotSupportedException(
            $"Qualified Granny SRT export requires Blender 5.1.1 (build b70da489d7f4); candidate metadata is {metadataVersion?.ToString() ?? "unknown"}. The importer verifies the exact runtime before creating scene data.");
    }
}
