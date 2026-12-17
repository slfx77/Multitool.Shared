// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>Selects a bounded native construction for pending planning without granting execution admission.</summary>
internal static class BlendNativeAdmission
{
    /// <summary>Recognizes raw native inputs and validates the one layout that complete write-time preparation will use.</summary>
    /// <param name="document">The structurally validated original source.</param>
    /// <param name="token">Cancels bounded source scans before any selected layout is published.</param>
    /// <returns>Null for the historical path, otherwise an exact-source layout requiring measured geometry evidence.</returns>
    /// <exception cref="NotSupportedException">The source requires an unsupported native geometry or hierarchy profile.</exception>
    /// <remarks>
    ///     A Granny 1 skinned document enters this branch only when the direct route can write it
    ///     (<see cref="BlendDirectRigGranny1Source" />), so its plan is on the direct route; its skin keeps ordinary
    ///     float weights, which the geometry profile then admits. Every other Granny 1 document stays ordinary.
    /// </remarks>
    internal static BlendNativeHierarchyLayout? TryCreateLayout(ModelDocument document, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(document);
        token.ThrowIfCancellationRequested();
        if (!HasRawSource(document, token, out var granny1))
        {
            return null;
        }

        if (document.Nodes.Count is 0 or > SceneHierarchyArithmeticCertificate.MaximumNodes)
        {
            throw SceneBoundResourceFailure.Create("Native Blender planning requires 1 through 65,536 original nodes.");
        }

        var direct = new bool[document.Nodes.Count];
        var components = new bool[document.Nodes.Count];
        var remaining = SceneSourcePoseBounds.MaximumWorkItems;
        for (var node = 0; node < document.Nodes.Count; node++)
        {
            Spend(ref remaining, 1, token);
            var source = document.Nodes[node];
            if (source.Presentation is not null)
            {
                throw new NotSupportedException("Complete native geometry does not yet include presentation helpers.");
            }

            direct[node] = source.LocalTrs is null || source.Granny2Transform is not null ||
                           source.WorldComposition != SceneWorldComposition.Standard;
        }

        foreach (var clip in document.Animations)
        {
            Spend(ref remaining, 1L + clip.MatrixTracks.Count + clip.TransformTracks.Count +
                                 clip.EulerRotationTracks.Count + clip.TransformBases.Count, token);
            if (clip.MorphTracks.Count != 0 || clip.MorphTargetTracks.Count != 0)
            {
                throw new NotSupportedException("Complete native geometry does not yet include morph animation.");
            }

            foreach (var track in clip.MatrixTracks)
            {
                direct[track.NodeIndex] = true;
            }

            foreach (var track in clip.TransformTracks)
            {
                components[track.NodeIndex] = true;
            }

            foreach (var track in clip.EulerRotationTracks)
            {
                components[track.NodeIndex] = true;
            }

            foreach (var basis in clip.TransformBases)
            {
                components[basis.NodeIndex] = true;
            }
        }

        RequireGeometry(document, ref remaining, granny1, token);
        if (!direct.Contains(true))
        {
            var anchor = Array.IndexOf(components, false);
            if (anchor < 0)
            {
                throw new NotSupportedException(
                    "The native hierarchy requires a direct matrix anchor without component animation.");
            }

            direct[anchor] = true;
        }

        var selected = new List<int>();
        for (var node = 0; node < direct.Length; node++)
        {
            token.ThrowIfCancellationRequested();
            if (direct[node])
            {
                selected.Add(node);
            }
        }

        return BlendNativeHierarchyLayout.Create(document, selected, token);
    }

    /// <summary>Recognizes original policies without evaluating or replacing their stored source data.</summary>
    /// <param name="document">The structurally validated original source.</param>
    /// <param name="token">Cancels the scans.</param>
    /// <param name="granny1">Whether the document entered as a direct-route Granny 1 candidate.</param>
    private static bool HasRawSource(ModelDocument document, CancellationToken token, out bool granny1)
    {
        granny1 = false;
        foreach (var node in document.Nodes)
        {
            token.ThrowIfCancellationRequested();
            if (node.Granny2Transform is not null || node.RigidSkinBinding is not null)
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
                if (track.Granny2Srt is not null || track.Interpolation == SceneMatrixInterpolation.Granny2Srt)
                {
                    return true;
                }
            }
        }

        foreach (var primitives in document.Meshes.Select(static mesh => mesh.Primitives))
        {
            foreach (var primitive in primitives)
            {
                token.ThrowIfCancellationRequested();
                if (primitive.SkinInfluences?.Granny2FourWeightBytes is not null)
                {
                    return true;
                }
            }
        }

        // A Granny 1 skin the direct route can write takes the same native planning branch; any other Granny 1
        // document keeps the ordinary route.
        granny1 = BlendDirectRigGranny1Source.IsCandidate(document, token);
        return granny1;
    }

    /// <summary>Refuses unsupported geometry before native processes, phase preparation or provisional reporting.</summary>
    /// <param name="document">The structurally validated original source.</param>
    /// <param name="remaining">The remaining traversal allowance.</param>
    /// <param name="ordinaryWeights">
    ///     Whether skins keep ordinary float weights, as a direct-route Granny 1 candidate's do; otherwise every skin
    ///     needs the original four-byte inputs.
    /// </param>
    /// <param name="token">Cancels the scan.</param>
    private static void RequireGeometry(ModelDocument document, ref int remaining, bool ordinaryWeights,
        CancellationToken token)
    {
        Spend(ref remaining, document.Meshes.Count, token);
        foreach (var primitives in document.Meshes.Select(static mesh => mesh.Primitives))
        {
            Spend(ref remaining, primitives.Count, token);
            foreach (var primitive in primitives)
            {
                token.ThrowIfCancellationRequested();
                if (primitive.NormalMode != SceneNormalMode.Vertex || primitive.MorphTargets.Count != 0 ||
                    primitive.PointIndices is not null)
                {
                    throw new NotSupportedException(
                        "Complete native geometry requires original Vertex normals without morphs or point remapping.");
                }

                if (!ordinaryWeights && primitive.SkinInfluences is { } influences &&
                    (influences.InfluencesPerVertex != 4 || influences.Granny2FourWeightBytes is null))
                {
                    throw new NotSupportedException(
                        "Complete native geometry requires original four-byte skin inputs; ordinary skins remain unsupported.");
                }
            }
        }
    }

    /// <summary>Validates the unchanged geometry domain for a pending native animation preparation request.</summary>
    /// <param name="document">The structurally validated original source.</param>
    /// <param name="ordinaryWeights">Whether the document is a direct-route Granny 1 candidate with float weights.</param>
    /// <param name="token">Cancels the scan.</param>
    internal static void RequireGeometryProfile(ModelDocument document, bool ordinaryWeights, CancellationToken token)
    {
        var remaining = SceneSourcePoseBounds.MaximumWorkItems;
        RequireGeometry(document, ref remaining, ordinaryWeights, token);
    }

    /// <summary>Admits a complete declaration block before traversing its original identities.</summary>
    private static void Spend(ref int remaining, long count, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (count > remaining)
        {
            throw SceneBoundResourceFailure.Create(
                "Native Blender planning exceeds its complete source traversal allowance.");
        }

        remaining -= (int)count;
    }
}
