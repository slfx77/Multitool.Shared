// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Models;

/// <summary>One source clip's explicit sampling interval and weight on a shared presentation timeline.</summary>
/// <remarks>This descriptor selects an existing clip; it neither copies channels nor infers timing from their keys.</remarks>
public sealed class SceneAnimationTimelineClip
{
    /// <summary>Retains an adapter-selected interval without changing the source clip or other clips' loop periods.</summary>
    /// <param name="clipIndex">Nonnegative original document animation index.</param>
    /// <param name="intervalEndSeconds">Finite nonnegative interval end, or null for unrestricted absolute sampling.</param>
    /// <param name="loop">Whether local time wraps independently at a strictly positive interval end.</param>
    /// <param name="weight">Finite nonnegative normal animation weight, interpreted by the existing layer evaluator.</param>
    /// <exception cref="ArgumentOutOfRangeException">An index, interval or weight is invalid.</exception>
    /// <exception cref="ArgumentException">Looping has no positive interval.</exception>
    public SceneAnimationTimelineClip(int clipIndex, float? intervalEndSeconds, bool loop = false, float weight = 1)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(clipIndex);
        if (intervalEndSeconds is { } end && (!float.IsFinite(end) || end < 0))
        {
            throw new ArgumentOutOfRangeException(nameof(intervalEndSeconds));
        }

        if (loop && intervalEndSeconds is not > 0)
        {
            throw new ArgumentException("A looping clip requires a positive interval end.", nameof(intervalEndSeconds));
        }

        if (!float.IsFinite(weight) || weight < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(weight));
        }

        ClipIndex = clipIndex;
        IntervalEndSeconds = intervalEndSeconds;
        Loop = loop;
        Weight = weight;
    }

    /// <summary>Gets the original clip index in the timeline's exact document.</summary>
    public int ClipIndex { get; }

    /// <summary>Gets the explicit interval end; null samples absolute time and zero holds the start sample.</summary>
    public float? IntervalEndSeconds { get; }

    /// <summary>Gets whether this clip independently repeats its interval.</summary>
    public bool Loop { get; }

    /// <summary>Gets the nonadditive weight passed unchanged to the shared pose evaluator.</summary>
    public float Weight { get; }
}
