// SPDX-License-Identifier: 0BSD

using System.Diagnostics.CodeAnalysis;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Retains bounded ordinary channel groups and their actual written keys for one hierarchy proof phase.</summary>
internal sealed class ModelGltfHierarchyTrsClip
{
    private readonly SceneOrdinaryTrsSourceBounds _ordinary;
    private readonly ModelDocument _source;
    private readonly Dictionary<int, SceneTransformTrack[]> _tracks;
    private readonly Dictionary<int, SceneTransformTrack[]> _written;

    /// <summary>Copies only grouping metadata; original immutable channel payloads remain borrowed.</summary>
    private ModelGltfHierarchyTrsClip(ModelDocument source, Dictionary<int, SceneTransformTrack[]> tracks,
        Dictionary<int, SceneTransformTrack[]> written, SceneOrdinaryTrsSourceBounds ordinary)
    {
        _source = source;
        _tracks = tracks;
        _written = written;
        _ordinary = ordinary;
    }

    /// <summary>Actual ordinary key times plus the complete output clip endpoints, without inserted animation keys.</summary>
    internal IReadOnlyList<float> Boundaries => _ordinary.Boundaries;

    /// <summary>Whether the selected phase contains any driven ordinary component channels.</summary>
    internal bool HasTracks => _tracks.Count != 0;

    /// <summary>Reuses complete admitted ordinary sampling for the source-space mixed hierarchy adapter.</summary>
    /// <param name="node">Original node identity with a driven ordinary TRS group.</param>
    /// <param name="first">Inclusive common output-window start.</param>
    /// <param name="last">Inclusive common output-window end.</param>
    /// <param name="token">Cancels original local arithmetic before returning completed ranges.</param>
    /// <returns>Stored original source local matrices, independently of any later written helper topology.</returns>
    /// <exception cref="NotSupportedException">The node has no admitted ordinary group.</exception>
    internal SceneAffineMatrixEnvelope EncloseSourceLocal(int node, float first, float last, CancellationToken token)
    {
        return _ordinary.EncloseLocal(node, first, last, token);
    }

    /// <summary>Admits only source policies whose complete local runtime is certified by this component.</summary>
    [SuppressMessage("Sonar", "S1244", Justification =
        "The playback extent must be exactly representable as Float32; an epsilon would admit an uncovered time interval.")]
    internal static ModelGltfHierarchyTrsClip Prepare(ModelDocument source, SceneAnimation clip,
        HashSet<int> selected, ModelGltfGrannySrtPlan granny, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var ordinary = clip.TransformTracks.Where(track => selected.Contains(track.NodeIndex) &&
                                                           track.State != SceneAnimationChannelState.NotDriven)
            .ToArray();
        var groups = new Dictionary<int, SceneTransformTrack[]>();
        var written = new Dictionary<int, SceneTransformTrack[]>();
        if (ordinary.Length == 0)
        {
            return new ModelGltfHierarchyTrsClip(source, groups, written,
                SceneOrdinaryTrsSourceBounds.Prepare(source, clip, selected, 0, token));
        }

        var extent = ModelGltfGrannySrtInput.Window(clip, token).Seconds;
        if (!double.IsFinite(extent) || extent < 0 || extent > float.MaxValue ||
            !((double)(float)extent).Equals(extent))
        {
            throw new NotSupportedException("Ordinary hierarchy requires a finite exact Float32 output extent.");
        }

        var sourceBounds = SceneOrdinaryTrsSourceBounds.Prepare(source, clip, selected, (float)extent, token);
        foreach (var track in ordinary)
        {
            token.ThrowIfCancellationRequested();
            if (granny.Recipes.ContainsKey(track.NodeIndex))
            {
                throw new NotSupportedException(
                    "A component animation on a factored matrix target needs its separate reset/topology certificate.");
            }
        }

        if (ordinary.Length != 0)
        {
            foreach (var group in ordinary.GroupBy(static track => track.NodeIndex))
            {
                groups.Add(group.Key, group.ToArray());
            }

            // This is the same executable lowering used by the writer. Ordinary keyed payloads are unchanged;
            // constants retain its actual derived normalized quaternion keys rather than assuming raw equality.
            var selectedClip = new SceneAnimation(clip.Name, [], transformTracks: ordinary,
                durationSeconds: clip.DurationSeconds);
            foreach (var group in ModelGltfTransformChannels.Lower(selectedClip, token)
                         .GroupBy(static track => track.NodeIndex))
            {
                written.Add(group.Key, group.ToArray());
            }
        }

        return new ModelGltfHierarchyTrsClip(source, groups, written, sourceBounds);
    }

    /// <summary>Substitutes actual source policies and complete ordinary local bounds after restoring true rest.</summary>
    internal void Apply(SceneHierarchyConversionNode[] nodes, Dictionary<int, int> compact,
        (float First, float Last)? window, CancellationToken token)
    {
        var first = window?.First ?? Boundaries[0];
        var last = window?.Last ?? Boundaries[^1];
        foreach (var pair in _tracks)
        {
            token.ThrowIfCancellationRequested();
            var index = compact[pair.Key];
            nodes[index] = ModelGltfHierarchyTrsLocals.Enclose(_source.Nodes[pair.Key], pair.Value,
                _written[pair.Key], nodes[index].ParentIndex, first, last, token);
        }
    }
}
