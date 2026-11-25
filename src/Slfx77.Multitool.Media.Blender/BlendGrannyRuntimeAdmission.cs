// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>Rejects metadata below the declared minimum Blender before staging a native or typed Granny SRT export.</summary>
/// <remarks>
///     Any Blender at or above <see cref="BlenderToolDescriptor.MinimumVersion" /> is a candidate: no build is pinned,
///     because the saved file's clips are measured by dense sampling in whatever Blender wrote it. The metadata-only
///     probe is not runtime verification. The importer checks bpy.app.version against the same minimum and refuses a
///     Blender that lacks an API the export uses, by name, before creating scene data; the report states the version
///     and build that wrote the file. Package-only inspection remains available.
/// </remarks>
internal static class BlendGrannyRuntimeAdmission
{
    /// <summary>Admits any candidate at or above 5.0 for native layouts, raw source geometry or typed Granny SRT curves.</summary>
    /// <param name="document">The complete unchanged source document.</param>
    /// <param name="metadataVersion">The existing locator's version observation; this is not runtime verification.</param>
    /// <param name="token">Cancels the bounded source-channel traversal.</param>
    /// <exception cref="NotSupportedException">A typed SRT source names a candidate below 5.0 or of unknown version.</exception>
    internal static void RequireCandidate(ModelDocument document, Version? metadataVersion, CancellationToken token)
    {
        RequireCandidate(document, metadataVersion, null, token);
    }

    /// <summary>Includes an explicit rest-only native layout in the existing metadata candidate guard.</summary>
    /// <param name="document">The complete unchanged source document.</param>
    /// <param name="metadataVersion">The locator's metadata-only version observation.</param>
    /// <param name="nativeLayout">Optional exact-source native layout, including a rest-only matrix execution.</param>
    /// <param name="token">Cancels the bounded source traversal.</param>
    /// <exception cref="NotSupportedException">Native execution names a candidate below 5.0 or of unknown version.</exception>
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

    /// <summary>Recognizes source arithmetic that uses the native importer routes even without executable clips.</summary>
    /// <param name="document">The complete original source.</param>
    /// <param name="token">Cancels each bounded source visit.</param>
    /// <returns>Whether native source declarations have their candidate checked against the minimum before staging.</returns>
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

    /// <summary>Accepts metadata at or above the declared minimum; the importer checks the running version and API.</summary>
    /// <param name="metadataVersion">The existing metadata-only locator observation.</param>
    private static void RequireVersion(Version? metadataVersion)
    {
        if (metadataVersion is not null && metadataVersion >= BlenderToolDescriptor.MinimumVersion)
        {
            return;
        }

        throw new NotSupportedException(
            $"Native Blender export requires Blender {BlenderToolDescriptor.MinimumVersion.ToString(2)} or newer; candidate metadata is {metadataVersion?.ToString() ?? "unknown"}. The importer checks the running version and the Blender API this export uses before creating scene data.");
    }
}
