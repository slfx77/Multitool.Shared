// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Models;

/// <summary>Samples independently timed source clips from one caller-owned presentation clock.</summary>
/// <remarks>
///     This immutable policy creates no timer, source lease, channels or rendering resources. The native
///     player remains responsible for elapsed time, activity, seeking and source generations. Sampling costs O(n)
///     time for n selected clips and O(1) auxiliary space when the caller reuses its private layer buffer.
/// </remarks>
public sealed class SceneAnimationTimeline
{
    /// <summary>Maximum explicitly selected clips; oversized producers are stopped before their next append.</summary>
    public const int MaximumClips = 4096;

    /// <summary>Snapshots distinct original clip selections for one exact immutable document.</summary>
    /// <param name="document">The owned scene data whose original animation indices remain authoritative.</param>
    /// <param name="clips">Explicit intervals in layer evaluation order; empty selects rest geometry.</param>
    /// <param name="cancellationToken">Cancellation checked during bounded enumeration and before publication.</param>
    /// <exception cref="ArgumentNullException">The document, sequence or a descriptor is null.</exception>
    /// <exception cref="ArgumentException">An index is duplicated or absent from the document.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The producer exceeds MaximumClips.</exception>
    /// <exception cref="OperationCanceledException">Construction was canceled.</exception>
    /// <remarks>
    ///     Construction costs O(n) time and space. The caller must retain its existing source lifetime;
    ///     document reference identity does not replace the player's source-generation check.
    /// </remarks>
    public SceneAnimationTimeline(ModelDocument document, IEnumerable<SceneAnimationTimelineClip> clips,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(clips);
        cancellationToken.ThrowIfCancellationRequested();
        var copy = new List<SceneAnimationTimelineClip>();
        var indices = new HashSet<int>();
        foreach (var clip in clips)
        {
            cancellationToken.ThrowIfCancellationRequested();
            ArgumentNullException.ThrowIfNull(clip);
            if (copy.Count == MaximumClips)
            {
                throw new ArgumentOutOfRangeException(nameof(clips), "The animation timeline exceeds its clip limit.");
            }

            if (clip.ClipIndex >= document.Animations.Count || !indices.Add(clip.ClipIndex))
            {
                throw new ArgumentException("Timeline clips require distinct original document animation indices.",
                    nameof(clips));
            }

            copy.Add(clip);
        }

        cancellationToken.ThrowIfCancellationRequested();
        Document = document;
        Clips = Array.AsReadOnly(copy.ToArray());
    }

    /// <summary>Gets the exact immutable source document; a foreign or replaced source must not reuse this policy.</summary>
    public ModelDocument Document { get; }

    /// <summary>Gets the privately snapshotted, ordered clip descriptors.</summary>
    public IReadOnlyList<SceneAnimationTimelineClip> Clips { get; }

    /// <summary>Fills a reusable private layer buffer from one absolute time without advancing a clock.</summary>
    /// <param name="seconds">Finite nonnegative presentation time, before individual clip wrapping or clamping.</param>
    /// <param name="destination">Exactly one slot per selected clip; publish it only after this call succeeds.</param>
    /// <param name="cancellationToken">Cancellation checked between clips and before return.</param>
    /// <exception cref="ArgumentException">The destination length differs from the selection count.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Time is invalid or an unrestricted local time exceeds Float32.</exception>
    /// <exception cref="OperationCanceledException">Sampling was canceled; the private destination may be partly written.</exception>
    /// <remarks>
    ///     Invalid times are rejected before any writes. Reusing a buffer is safe after cancellation;
    ///     the existing pose evaluator still owns transactional publication of positions and normals. Large absolute
    ///     times are permitted when every independently wrapped or clamped local time remains representable.
    /// </remarks>
    public void Sample(double seconds, Span<SceneAnimationLayer> destination,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!double.IsFinite(seconds) || seconds < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(seconds));
        }

        if (destination.Length != Clips.Count)
        {
            throw new ArgumentException("The layer buffer must match the selected clip count.", nameof(destination));
        }

        foreach (var clip in Clips)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (LocalTime(clip, seconds) > float.MaxValue)
            {
                throw new ArgumentOutOfRangeException(nameof(seconds),
                    "An unrestricted clip time exceeds the sampler's range.");
            }
        }

        for (var index = 0; index < Clips.Count; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var clip = Clips[index];
            var local = (float)LocalTime(clip, seconds);
            if (clip.Loop && local >= clip.IntervalEndSeconds!.Value)
            {
                local = MathF.BitDecrement(clip.IntervalEndSeconds.Value);
            }

            destination[index] = new SceneAnimationLayer(clip.ClipIndex, local, clip.Weight);
        }

        cancellationToken.ThrowIfCancellationRequested();
    }

    /// <summary>Resolves one explicit interval using double precision before the sampler's Float32 conversion.</summary>
    /// <param name="clip">An immutable validated descriptor.</param>
    /// <param name="seconds">Finite nonnegative absolute presentation time.</param>
    /// <returns>Independently wrapped, clamped or unrestricted local time without allocating.</returns>
    private static double LocalTime(SceneAnimationTimelineClip clip, double seconds)
    {
        return clip.IntervalEndSeconds is { } end ? clip.Loop ? seconds % end : Math.Min(seconds, end) : seconds;
    }
}
