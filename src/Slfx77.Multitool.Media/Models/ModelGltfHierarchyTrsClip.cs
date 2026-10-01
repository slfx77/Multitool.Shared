// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Retains bounded ordinary channel groups and their actual written keys for one hierarchy proof phase.</summary>
internal sealed class ModelGltfHierarchyTrsClip
{
    private readonly ModelDocument _source;
    private readonly Dictionary<int, SceneTransformTrack[]> _tracks;
    private readonly Dictionary<int, SceneTransformTrack[]> _written;

    /// <summary>Copies only grouping metadata; original immutable channel payloads remain borrowed.</summary>
    private ModelGltfHierarchyTrsClip(ModelDocument source, Dictionary<int, SceneTransformTrack[]> tracks,
        Dictionary<int, SceneTransformTrack[]> written, float[] boundaries)
    {
        _source = source;
        _tracks = tracks;
        _written = written;
        Boundaries = boundaries;
    }

    /// <summary>Actual ordinary key times plus the complete output clip endpoints, without inserted animation keys.</summary>
    internal IReadOnlyList<float> Boundaries { get; }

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
        token.ThrowIfCancellationRequested();
        if (!_tracks.TryGetValue(node, out var tracks))
            throw new NotSupportedException("The driven ordinary source node has no admitted TRS group.");
        return ModelGltfHierarchyTrsLocals.Enclose(_source.Nodes[node], tracks, _written[node],
            null, first, last, token).SourceLocal;
    }

    /// <summary>Admits only source policies whose complete local runtime is certified by this component.</summary>
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Sonar", "S1244", Justification =
        "The playback extent must be exactly representable as Float32; an epsilon would admit an uncovered time interval.")]
    internal static ModelGltfHierarchyTrsClip Prepare(ModelDocument source, SceneAnimation clip,
        HashSet<int> selected, ModelGltfGrannySrtPlan granny, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var ordinary = clip.TransformTracks.Where(track => selected.Contains(track.NodeIndex) &&
            track.State != SceneAnimationChannelState.NotDriven).ToArray();
        var groups = new Dictionary<int, SceneTransformTrack[]>();
        var written = new Dictionary<int, SceneTransformTrack[]>();
        if (ordinary.Length == 0) return new ModelGltfHierarchyTrsClip(source, groups, written, [0]);
        var boundaries = new SortedSet<float> { 0 };
        var extent = ModelGltfGrannySrtInput.Window(clip, token).Seconds;
        if (!double.IsFinite(extent) || extent < 0 || extent > float.MaxValue || !((double)(float)extent).Equals(extent))
            throw new NotSupportedException("Ordinary hierarchy requires a finite exact Float32 output extent.");
        boundaries.Add((float)extent);
        long keys = 0;
        foreach (var track in ordinary)
        {
            token.ThrowIfCancellationRequested();
            if (clip.Clock is not null || track.Clock is not null ||
                track.State == SceneAnimationChannelState.Keyed &&
                (track.Interpolation is not (SceneInterpolation.Linear or SceneInterpolation.Step) ||
                 track.Spline is not null || track.GrannyCurve is not null))
                throw new NotSupportedException("Ordinary hierarchy currently certifies unclocked LINEAR, STEP and constant TRS only.");
            if (source.Nodes[track.NodeIndex].LocalTrs is null)
                throw new NotSupportedException("Ordinary hierarchy requires an authored TRS rest pose.");
            if (granny.Recipes.ContainsKey(track.NodeIndex))
                throw new NotSupportedException("A component animation on a factored matrix target needs its separate reset/topology certificate.");
            if (clip.MatrixTracks.Any(matrix => matrix.NodeIndex == track.NodeIndex))
                throw new NotSupportedException("Simultaneous component and matrix animation on one node is not certified for GLB hierarchy output.");
            keys += track.Times.Count;
            if (track.Times.Count > 65_536 || keys > ModelGltfHierarchyProof.MaximumNodePhaseVisits)
                throw new NotSupportedException("Ordinary hierarchy channel keys exceed the bounded proof budget.");
            foreach (var time in track.Times)
            {
                token.ThrowIfCancellationRequested();
                if (time < 0 || time > extent)
                    throw new NotSupportedException("An ordinary hierarchy key lies outside the retained output extent.");
                boundaries.Add(time);
            }
        }
        if (ordinary.Length != 0)
        {
            foreach (var group in ordinary.GroupBy(static track => track.NodeIndex)) groups.Add(group.Key, group.ToArray());
            // This is the same executable lowering used by the writer. Ordinary keyed payloads are unchanged;
            // constants retain its actual derived normalized quaternion keys rather than assuming raw equality.
            var selectedClip = new SceneAnimation(clip.Name, [], transformTracks: ordinary,
                durationSeconds: clip.DurationSeconds);
            foreach (var group in ModelGltfTransformChannels.Lower(selectedClip, token)
                         .GroupBy(static track => track.NodeIndex))
                written.Add(group.Key, group.ToArray());
        }
        return new ModelGltfHierarchyTrsClip(source, groups, written, boundaries.ToArray());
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
