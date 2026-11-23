// SPDX-License-Identifier: 0BSD

using System.Diagnostics.CodeAnalysis;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Admits independently timed actors only when their complete drawn dependencies remain clip-separable.</summary>
/// <remarks>
///     This check follows successful single-clip preparation; it does not replace its numerical certificates. Every
///     positive layer has unit weight and a bounded subset of its certified output-time window. Within each rendered
///     instance, all sampled ancestors and palette joints must therefore equal one previously certified clip's pose.
///     The same source clip must own that closure in the actual prepared graph, including appended helper channels.
///     Names never establish correspondence. Nothing is sampled, mutated, or published by this additional admission.
/// </remarks>
internal static class ModelGltfTimelineAdmission
{
    private const int NoClip = -1;
    private const int ConflictingClips = -2;
    private const int MaximumVisits = 1_048_576;

    /// <summary>Checks document identity, certified time coverage and matching source/prepared dependency ownership.</summary>
    /// <param name="source">The original immutable document whose complete clips were certified.</param>
    /// <param name="prepared">The actual completed lowering, with original node indices and appended helpers.</param>
    /// <param name="timeline">The exact original-document-bound ordered selection; zero-weight selections remain retained.</param>
    /// <param name="map">The lowering-owned original-to-prepared and final-output clip correspondence.</param>
    /// <param name="token">Cancels bounded channel, hierarchy, palette and instance traversal.</param>
    /// <exception cref="ArgumentException">The timeline belongs to another source document.</exception>
    /// <exception cref="InvalidDataException">A graph, attachment or clip map contradicts the supplied domains.</exception>
    /// <exception cref="NotSupportedException">Time, channel semantics, work or combined dependencies lack this proof.</exception>
    /// <exception cref="OperationCanceledException">Admission is canceled before completion.</exception>
    /// <remarks>
    ///     Call only with the same source, prepared document and map owned by successful ModelGltfLowering. Matching
    ///     counts cannot qualify an unrelated graph. Prepared mesh bindings select the conservatively checked instances;
    ///     mesh indices themselves may be compacted or reflected variants and are never compared across documents.
    ///     Storage is O(nodes + skins); work is bounded independently and uses cached ancestry/palette ownership.
    /// </remarks>
    [SuppressMessage("Sonar", "S1244", Justification =
        "Exactly unit weight selects the evaluator's direct-copy path; a tolerance would admit unqualified blending.")]
    internal static void Validate(ModelDocument source, ModelDocument prepared, SceneAnimationTimeline timeline,
        ModelGltfAnimationMap map, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(prepared);
        ArgumentNullException.ThrowIfNull(timeline);
        ArgumentNullException.ThrowIfNull(map);
        token.ThrowIfCancellationRequested();
        if (!ReferenceEquals(source, timeline.Document))
        {
            throw new ArgumentException("The animation timeline belongs to another source document.", nameof(timeline));
        }

        map.RequireCounts(source.Animations.Count, prepared.Animations.Count);
        if (prepared.Nodes.Count < source.Nodes.Count)
        {
            throw new InvalidDataException("The prepared timeline graph does not retain original node indices.");
        }

        if (timeline.Clips.Count == 0)
        {
            return;
        }

        if (source.Cameras.Count != 0 || prepared.Cameras.Count != 0)
        {
            throw new NotSupportedException(
                "Timeline admission does not yet qualify animated camera dependencies across independent actors.");
        }

        var remaining = MaximumVisits;
        var sourceOwners = NewOwners(source.Nodes.Count);
        var preparedOwners = NewOwners(prepared.Nodes.Count);
        foreach (var selection in timeline.Clips)
        {
            Spend(ref remaining, token);
            if (map.OutputIndex(selection.ClipIndex) is null || map.PreparedIndex(selection.ClipIndex) is not { } index)
            {
                throw new NotSupportedException(
                    "Every timeline selection requires an actual standard output animation; metadata-only or omitted selections cannot be removed.");
            }

            if (selection.Weight > 0 && !selection.Weight.Equals(1f))
            {
                throw new NotSupportedException(
                    "Separable timelines require exactly unit weight for every positive layer.");
            }

            var clip = source.Animations[selection.ClipIndex];
            var window = ModelGltfGrannySrtInput.Window(clip, token);
            if (selection.IntervalEndSeconds is not { } end || !float.IsFinite(end) || end < 0 ||
                !double.IsFinite(window.Seconds) || end > window.Seconds)
            {
                throw new NotSupportedException(
                    "A timeline requires an explicit finite interval contained in the already certified clip window.");
            }

            Channels(source, clip, selection, sourceOwners, true, ref remaining, token);
            Channels(prepared, prepared.Animations[index], selection, preparedOwners, false, ref remaining, token);
        }

        InheritOwners(source, sourceOwners, ref remaining, token);
        InheritOwners(prepared, preparedOwners, ref remaining, token);
        var sourcePalettes = PaletteOwners(source, sourceOwners, ref remaining, token);
        var preparedPalettes = PaletteOwners(prepared, preparedOwners, ref remaining, token);
        for (var node = 0; node < prepared.Nodes.Count; node++)
        {
            Spend(ref remaining, token);
            if (prepared.Nodes[node].MeshIndex is not { } mesh)
            {
                continue;
            }

            if ((uint)mesh >= (uint)prepared.Meshes.Count || node >= source.Nodes.Count ||
                source.Nodes[node].MeshIndex is not { } originalMesh || (uint)originalMesh >= (uint)source.Meshes.Count)
            {
                throw new InvalidDataException("A prepared rendered instance has no original node/mesh attachment.");
            }

            var original = InstanceOwner(source, node, sourceOwners, sourcePalettes);
            var output = InstanceOwner(prepared, node, preparedOwners, preparedPalettes);
            if (original == ConflictingClips || output == ConflictingClips)
            {
                throw new NotSupportedException(
                    "Multiple selected clips drive one rendered instance's transform or skin dependency closure.");
            }

            if (original != output)
            {
                throw new NotSupportedException(
                    "The source and prepared instance dependency closures are driven by different selected clip identities.");
            }
        }

        token.ThrowIfCancellationRequested();
    }

    /// <summary>Allocates one bounded privately owned clip marker per hierarchy node.</summary>
    /// <param name="count">The original or prepared node count.</param>
    /// <returns>Markers initialized to the explicit absence of a selected driver.</returns>
    private static int[] NewOwners(int count)
    {
        if (count > SceneHierarchyArithmeticCertificate.MaximumNodes)
        {
            throw new NotSupportedException(
                "Timeline dependency admission exceeds the existing hierarchy node allowance.");
        }

        var result = new int[count];
        Array.Fill(result, NoClip);
        return result;
    }

    /// <summary>Marks selected pose drivers without inferring execution from names or generated output ordinals.</summary>
    /// <param name="document">The graph containing these exact channel targets.</param>
    /// <param name="clip">The original clip or its mapped prepared counterpart.</param>
    /// <param name="selection">Original clip identity and unchanged layer weight, shared by both graphs.</param>
    /// <param name="owners">Private node markers, before ancestor propagation.</param>
    /// <param name="original">Whether raw Granny 2 matrix sampling is admitted for this graph.</param>
    /// <param name="remaining">The remaining bounded traversal work.</param>
    /// <param name="token">Cancellation per channel.</param>
    private static void Channels(ModelDocument document, SceneAnimation clip, SceneAnimationTimelineClip selection,
        int[] owners,
        bool original, ref int remaining, CancellationToken token)
    {
        if ((original && clip.MorphTracks.Count != 0) || clip.MorphTargetTracks.Count != 0 ||
            clip.PropertyTracks.Count != 0 ||
            clip.EulerRotationTracks.Count != 0 || clip.TransformBases.Count != 0)
        {
            throw new NotSupportedException(
                "Separable timeline admission excludes source morph, property, Euler and basis behavior requiring separate evidence.");
        }

        if (!original && clip.Clock is not null)
        {
            throw new NotSupportedException(
                "A prepared timeline clip must already use the certified output-time domain.");
        }

        foreach (var track in clip.TransformTracks)
        {
            Spend(ref remaining, token);
            RequireNode(track.NodeIndex, owners.Length);
            if (!original && track.Clock is not null)
            {
                throw new NotSupportedException("Prepared timeline component clocks must already be lowered.");
            }

            if (track.State == SceneAnimationChannelState.NotDriven)
            {
                continue;
            }

            if (document.Nodes[track.NodeIndex].LocalTrs is null)
            {
                throw new NotSupportedException(
                    "A timeline component channel requires authored ordinary TRS components.");
            }

            if (selection.Weight > 0)
            {
                Mark(owners, track.NodeIndex, selection.ClipIndex);
            }
        }

        foreach (var track in clip.MatrixTracks)
        {
            Spend(ref remaining, token);
            RequireNode(track.NodeIndex, owners.Length);
            if (!original || track.Granny2Srt is null || track.Interpolation != SceneMatrixInterpolation.Granny2Srt)
            {
                throw new NotSupportedException(
                    "Timeline matrix admission currently requires the native Granny 2 unit-contribution path; other matrix accumulation is not qualified here.");
            }

            if (selection.Weight > 0)
            {
                Mark(owners, track.NodeIndex, selection.ClipIndex);
            }
        }

        // Native normal correction can add full-vector destination morphs. At one unit contribution the layer
        // mixer copies their first sample verbatim and applies no rest blend, just like direct clip playback.
        foreach (var track in clip.MorphTracks)
        {
            Spend(ref remaining, token);
            RequireNode(track.NodeIndex, owners.Length);
            if (track.Clock is not null)
            {
                throw new NotSupportedException("Prepared timeline morph clocks must already be lowered.");
            }

            if (selection.Weight > 0)
            {
                Mark(owners, track.NodeIndex, selection.ClipIndex);
            }
        }
    }

    /// <summary>Rejects overlapping local contributions before ancestor closure can hide their source identities.</summary>
    /// <param name="owners">Private local pose-driver markers.</param>
    /// <param name="node">The validated channel target.</param>
    /// <param name="identity">The contributing original clip index.</param>
    private static void Mark(int[] owners, int node, int identity)
    {
        if (owners[node] != NoClip && owners[node] != identity)
        {
            throw new NotSupportedException("Multiple selected clips contribute to the same node's pose.");
        }

        owners[node] = identity;
    }

    /// <summary>Propagates complete ancestor ownership in one bounded topological pass, validating parent uniqueness.</summary>
    /// <param name="document">The immutable source or actual prepared hierarchy.</param>
    /// <param name="owners">Local driver markers replaced by ancestor-closure markers.</param>
    /// <param name="remaining">The remaining shared traversal allowance.</param>
    /// <param name="token">Cancellation per node and child edge.</param>
    private static void InheritOwners(ModelDocument document, int[] owners, ref int remaining, CancellationToken token)
    {
        var parents = new int[owners.Length];
        Array.Fill(parents, -1);
        for (var node = 0; node < owners.Length; node++)
        {
            Spend(ref remaining, token);
            var value = document.Nodes[node];
            if (value.Presentation is not null || value.Billboard is not null ||
                value.WorldComposition != SceneWorldComposition.Standard)
            {
                throw new NotSupportedException(
                    "Timeline dependency admission excludes camera-dependent and alternate hierarchy composition policies.");
            }

            foreach (var child in value.Children)
            {
                Spend(ref remaining, token);
                RequireNode(child, owners.Length);
                if (parents[child] >= 0)
                {
                    throw new InvalidDataException("A timeline hierarchy node has repeated or multiple parents.");
                }

                parents[child] = node;
            }
        }

        var queue = new Queue<int>();
        for (var node = 0; node < parents.Length; node++)
        {
            Spend(ref remaining, token);
            if (parents[node] < 0)
            {
                queue.Enqueue(node);
            }
        }

        var visited = 0;
        while (queue.TryDequeue(out var node))
        {
            Spend(ref remaining, token);
            visited++;
            foreach (var child in document.Nodes[node].Children)
            {
                Spend(ref remaining, token);
                owners[child] = Merge(owners[child], owners[node]);
                queue.Enqueue(child);
            }
        }

        if (visited != owners.Length)
        {
            throw new InvalidDataException("A timeline hierarchy contains a cycle.");
        }
    }

    /// <summary>Caches the complete joint-ancestor dependency for each skin, including inactive palette lanes.</summary>
    /// <param name="document">The graph whose original or compact skin indices are local to that graph.</param>
    /// <param name="owners">Completed node-and-ancestor markers.</param>
    /// <param name="remaining">The remaining shared traversal allowance.</param>
    /// <param name="token">Cancellation per palette and joint.</param>
    /// <returns>One bounded privately owned marker per palette.</returns>
    private static int[] PaletteOwners(ModelDocument document, int[] owners, ref int remaining, CancellationToken token)
    {
        if (document.Skins.Count > MaximumVisits)
        {
            throw new NotSupportedException("Timeline palettes exceed the bounded dependency allowance.");
        }

        var result = new int[document.Skins.Count];
        Array.Fill(result, NoClip);
        for (var skin = 0; skin < result.Length; skin++)
        {
            Spend(ref remaining, token);
            foreach (var joint in document.Skins[skin].JointNodeIndices)
            {
                Spend(ref remaining, token);
                RequireNode(joint, owners.Length);
                result[skin] = Merge(result[skin], owners[joint]);
            }
        }

        return result;
    }

    /// <summary>Combines a rendered node's ancestry with its actual skin or selected rigid palette joint.</summary>
    /// <param name="document">The graph owning the indexed attachment.</param>
    /// <param name="index">The original instance node index, unchanged in the prepared graph.</param>
    /// <param name="owners">Completed node-and-ancestor markers.</param>
    /// <param name="palettes">Completed joint-ancestor markers for this graph's skins.</param>
    /// <returns>The only selected driving clip, no driver, or a multiple-clip conflict.</returns>
    private static int InstanceOwner(ModelDocument document, int index, int[] owners, int[] palettes)
    {
        var node = document.Nodes[index];
        var result = owners[index];
        if (node.SkinIndex is { } skin)
        {
            if ((uint)skin >= (uint)palettes.Length)
            {
                throw new InvalidDataException("A timeline instance references a missing skin.");
            }

            result = Merge(result, palettes[skin]);
        }

        if (node.RigidSkinBinding is { } rigid)
        {
            if ((uint)rigid.SkinIndex >= (uint)document.Skins.Count ||
                (uint)rigid.JointIndex >= (uint)document.Skins[rigid.SkinIndex].JointNodeIndices.Count)
            {
                throw new InvalidDataException("A timeline rigid binding references a missing palette joint.");
            }

            var joint = document.Skins[rigid.SkinIndex].JointNodeIndices[rigid.JointIndex];
            RequireNode(joint, owners.Length);
            result = Merge(result, owners[joint]);
        }

        return result;
    }

    /// <summary>Unions two dependency identities while retaining conflicts for the eventual rendered instance.</summary>
    /// <param name="left">The first clip or absence/conflict marker.</param>
    /// <param name="right">The second clip or absence/conflict marker.</param>
    /// <returns>A single identity only when every present driver agrees.</returns>
    private static int Merge(int left, int right)
    {
        if (left == NoClip)
        {
            return right;
        }

        return right == NoClip || left == right ? left : ConflictingClips;
    }

    /// <summary>Checks a target before indexing private node storage.</summary>
    /// <param name="node">The declared original or prepared target.</param>
    /// <param name="count">The owning graph's node count.</param>
    private static void RequireNode(int node, int count)
    {
        if ((uint)node >= (uint)count)
        {
            throw new InvalidDataException("A timeline dependency references a missing node.");
        }
    }

    /// <summary>Charges one bounded traversal step before inspecting the next input record.</summary>
    /// <param name="remaining">The remaining per-call work allowance.</param>
    /// <param name="token">Cancellation before the next bounded record.</param>
    private static void Spend(ref int remaining, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (remaining-- <= 0)
        {
            throw new NotSupportedException("Timeline dependency admission exceeds its bounded traversal allowance.");
        }
    }
}
