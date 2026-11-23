// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Owns bounded ordinary source-local evidence for selected original nodes of one exact source clip.</summary>
/// <remarks>
///     Only unclocked LINEAR, STEP and constant TRS channels are admitted. Original immutable payloads are
///     borrowed without rewriting keys, normalization policy or interpolation. The caller selects the playback extent;
///     no exporter duration policy, destination channel lowering or destination sanitation is executed. Preparation
///     retains at most 1,048,576 channel/key entries, with at most 65,536 keys per channel. Local queries split only at
///     original keys and use the shared finite .NET 10 arithmetic profile, including its four-ulp MathF.Sin premise.
/// </remarks>
public sealed class SceneOrdinaryTrsSourceBounds
{
    private const int MaximumEntries = 1_048_576;
    private readonly Dictionary<int, SceneTransformTrack[]> _tracks;

    /// <summary>Publishes only completely admitted grouping metadata and owned immutable boundary storage.</summary>
    private SceneOrdinaryTrsSourceBounds(ModelDocument source, SceneAnimation animation,
        Dictionary<int, SceneTransformTrack[]> tracks, float duration, float[] boundaries)
    {
        Source = source;
        Animation = animation;
        _tracks = tracks;
        PlaybackDurationSeconds = duration;
        Boundaries = Array.AsReadOnly(boundaries);
    }

    /// <summary>The exact immutable source document retaining the original nodes and animation.</summary>
    public ModelDocument Source { get; }

    /// <summary>The exact original clip instance; labels never establish ownership.</summary>
    public SceneAnimation Animation { get; }

    /// <summary>The caller's finite nonnegative stored playback extent.</summary>
    public float PlaybackDurationSeconds { get; }

    /// <summary>Selected original key seconds and playback endpoints in immutable increasing order.</summary>
    public IReadOnlyList<float> Boundaries { get; }

    /// <summary>Whether any selected original node has an admitted driven ordinary channel.</summary>
    public bool HasTracks => _tracks.Count != 0;

    /// <summary>Admits source channel policies and retains their original node identities without preparing destination data.</summary>
    /// <param name="source">The original immutable source document.</param>
    /// <param name="clip">An exact animation instance retained by that document.</param>
    /// <param name="selectedNodes">Original node indices whose driven ordinary channels require enclosure.</param>
    /// <param name="playbackDurationSeconds">The caller-selected finite nonnegative Float32 playback extent.</param>
    /// <param name="token">Cancels admission and boundary collection before publication.</param>
    /// <returns>A completely admitted immutable source owner, including an empty owner when no selected channel drives.</returns>
    /// <exception cref="ArgumentNullException">A required owner or selection is null.</exception>
    /// <exception cref="ArgumentException">The clip is foreign or a selected source channel is malformed.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The extent or an original selected node index is invalid.</exception>
    /// <exception cref="NotSupportedException">Source policy, original key domain or bounded work/storage is unsupported.</exception>
    /// <exception cref="OperationCanceledException">Cancellation is requested before completion.</exception>
    public static SceneOrdinaryTrsSourceBounds Prepare(ModelDocument source, SceneAnimation clip,
        IReadOnlySet<int> selectedNodes, float playbackDurationSeconds, CancellationToken token = default)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(clip);
        ArgumentNullException.ThrowIfNull(selectedNodes);
        token.ThrowIfCancellationRequested();
        if (!float.IsFinite(playbackDurationSeconds) || playbackDurationSeconds < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(playbackDurationSeconds));
        }

        var entries = (long)clip.TransformTracks.Count + clip.MatrixTracks.Count +
                      clip.EulerRotationTracks.Count + clip.TransformBases.Count;
        if (source.Animations.Count > MaximumEntries || selectedNodes.Count > MaximumEntries ||
            entries > MaximumEntries)
        {
            throw new NotSupportedException("Ordinary source channel traversal exceeds the bounded proof budget.");
        }

        var owned = false;
        foreach (var animation in source.Animations)
        {
            token.ThrowIfCancellationRequested();
            if (ReferenceEquals(animation, clip))
            {
                owned = true;
                break;
            }
        }

        if (!owned)
        {
            throw new ArgumentException("The ordinary source clip must be the exact retained document animation.",
                nameof(clip));
        }

        foreach (var node in selectedNodes)
        {
            token.ThrowIfCancellationRequested();
            if (node < 0 || node >= source.Nodes.Count)
            {
                throw new ArgumentOutOfRangeException(nameof(selectedNodes));
            }
        }

        var matrixNodes = new HashSet<int>();
        foreach (var node in clip.MatrixTracks.Select(static track => track.NodeIndex))
        {
            token.ThrowIfCancellationRequested();
            if (selectedNodes.Contains(node))
            {
                matrixNodes.Add(node);
            }
        }

        var otherLocals = new HashSet<int>();
        foreach (var track in clip.EulerRotationTracks)
        {
            token.ThrowIfCancellationRequested();
            if (selectedNodes.Contains(track.NodeIndex) &&
                (track.X.State != SceneAnimationChannelState.NotDriven ||
                 track.Y.State != SceneAnimationChannelState.NotDriven ||
                 track.Z.State != SceneAnimationChannelState.NotDriven))
            {
                otherLocals.Add(track.NodeIndex);
            }
        }

        foreach (var node in clip.TransformBases.Select(static basis => basis.NodeIndex))
        {
            token.ThrowIfCancellationRequested();
            if (selectedNodes.Contains(node))
            {
                otherLocals.Add(node);
            }
        }

        var groups = new Dictionary<int, List<SceneTransformTrack>>();
        var boundaries = new SortedSet<float> { 0, playbackDurationSeconds };
        foreach (var track in clip.TransformTracks)
        {
            token.ThrowIfCancellationRequested();
            if (!selectedNodes.Contains(track.NodeIndex) ||
                track.State == SceneAnimationChannelState.NotDriven)
            {
                continue;
            }

            if (clip.Clock is not null || track.Clock is not null ||
                (track.State == SceneAnimationChannelState.Keyed &&
                 (track.Interpolation is not (SceneInterpolation.Linear or SceneInterpolation.Step) ||
                  track.Spline is not null || track.GrannyCurve is not null)))
            {
                throw new NotSupportedException(
                    "Ordinary source bounds certify unclocked LINEAR, STEP and constant TRS only.");
            }

            if (source.Nodes[track.NodeIndex].LocalTrs is null)
            {
                throw new NotSupportedException("Ordinary source bounds require an authored TRS rest pose.");
            }

            if (matrixNodes.Contains(track.NodeIndex))
            {
                throw new NotSupportedException(
                    "Simultaneous component and matrix animation on one node needs a separate source policy.");
            }

            if (otherLocals.Contains(track.NodeIndex))
            {
                throw new NotSupportedException(
                    "An ordinary source group with Euler rotation or an authored animation basis needs a separate local policy.");
            }

            entries += track.Times.Count;
            if (track.Times.Count > 65_536 || entries > MaximumEntries)
            {
                throw new NotSupportedException("Ordinary hierarchy channel keys exceed the bounded proof budget.");
            }

            ValidateTrack(track, playbackDurationSeconds, token);
            if (!groups.TryGetValue(track.NodeIndex, out var group))
            {
                group = [];
                groups.Add(track.NodeIndex, group);
            }

            if (group.Any(prior => prior.Property == track.Property))
            {
                throw new ArgumentException("An ordinary node component has more than one driven channel.",
                    nameof(clip));
            }

            group.Add(track);
            foreach (var time in track.Times)
            {
                token.ThrowIfCancellationRequested();
                boundaries.Add(time);
            }
        }

        var retained = new Dictionary<int, SceneTransformTrack[]>(groups.Count);
        foreach (var pair in groups)
        {
            token.ThrowIfCancellationRequested();
            retained.Add(pair.Key, pair.Value.ToArray());
        }

        token.ThrowIfCancellationRequested();
        return new SceneOrdinaryTrsSourceBounds(source, clip, retained, playbackDurationSeconds, boundaries.ToArray());
    }

    /// <summary>Encloses complete stored source locals over an inclusive Float32 playback interval.</summary>
    /// <param name="node">An original node index with an admitted ordinary channel group.</param>
    /// <param name="first">Inclusive finite playback start within the retained extent.</param>
    /// <param name="last">Inclusive finite playback end, no earlier than the start.</param>
    /// <param name="token">Cancels branch traversal and bounded quaternion tuple refinement before publication.</param>
    /// <returns>Owned immutable row-major source-local matrix ranges for every included stored playback time.</returns>
    /// <exception cref="ArgumentOutOfRangeException">A node or playback endpoint is invalid.</exception>
    /// <exception cref="NotSupportedException">No ordinary group exists or finite source arithmetic cannot be established.</exception>
    /// <exception cref="OperationCanceledException">Cancellation is requested before completion.</exception>
    public SceneAffineMatrixEnvelope EncloseLocal(int node, float first, float last, CancellationToken token = default)
    {
        token.ThrowIfCancellationRequested();
        if (node < 0 || node >= Source.Nodes.Count)
        {
            throw new ArgumentOutOfRangeException(nameof(node));
        }

        if (!float.IsFinite(first) || first < 0 || first > PlaybackDurationSeconds)
        {
            throw new ArgumentOutOfRangeException(nameof(first));
        }

        if (!float.IsFinite(last) || last < first || last > PlaybackDurationSeconds)
        {
            throw new ArgumentOutOfRangeException(nameof(last));
        }

        if (!_tracks.TryGetValue(node, out var tracks))
        {
            throw new NotSupportedException("The driven ordinary source node has no admitted TRS group.");
        }

        return SceneOrdinaryTrsLocalBounds.Enclose(Source.Nodes[node].LocalTrs!.Value, tracks, first, last, token);
    }

    /// <summary>Validates only the selected original channel shape and domain required by the source calculation.</summary>
    private static void ValidateTrack(SceneTransformTrack track, float extent, CancellationToken token)
    {
        if (track.Property is not (SceneTransformProperty.Translation or SceneTransformProperty.Rotation
            or SceneTransformProperty.Scale))
        {
            throw new ArgumentException("An ordinary source channel has an unknown component.", nameof(track));
        }

        var components = track.Property == SceneTransformProperty.Rotation ? 4 : 3;
        IReadOnlyList<float> values;
        if (track.State == SceneAnimationChannelState.Constant)
        {
            if (track.StaticValue is not { } held || held.Count != components)
            {
                throw new ArgumentException("A constant ordinary source channel has malformed components.",
                    nameof(track));
            }

            values = held;
        }
        else
        {
            if (track.State != SceneAnimationChannelState.Keyed || track.Times.Count == 0 ||
                track.Values.Count != components * track.Times.Count)
            {
                throw new ArgumentException("An ordinary keyed source channel has malformed component storage.",
                    nameof(track));
            }

            values = track.Values;
        }

        float? previous = null;
        foreach (var time in track.Times)
        {
            token.ThrowIfCancellationRequested();
            if (!float.IsFinite(time) || time < 0 || time > extent)
            {
                throw new NotSupportedException("An ordinary hierarchy key lies outside the retained output extent.");
            }

            if (previous is { } prior && time <= prior)
            {
                throw new ArgumentException("Ordinary source keys must be strictly increasing.", nameof(track));
            }

            previous = time;
        }

        foreach (var value in values)
        {
            token.ThrowIfCancellationRequested();
            if (!float.IsFinite(value))
            {
                throw new ArgumentException("An ordinary source component is nonfinite.", nameof(track));
            }
        }
    }
}
