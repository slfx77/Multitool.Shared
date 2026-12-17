namespace Slfx77.Multitool.Core.Models;

/// <summary>One exact member of an authored flipbook group, retaining its original double-precision period.</summary>
/// <remarks>
///     Group identity is ordinal and is never trimmed or inferred from a display name. Native
///     sampling uses the period rounded once to the Float32 clip-clock convention, with an independent
///     double-precision presentation time; metadata is unchanged.
///     Group consistency, completeness and clock representability are checked by ScenePresentationWorkspace.
/// </remarks>
public sealed class SceneFlipbookFrame
{
    /// <summary>Retains a frame's source identity and timing without acquiring a separate playback clock.</summary>
    /// <param name="groupIdentity">The exact nonblank group identity, shared only by members of this sequence.</param>
    /// <param name="frameIndex">Zero-based frame index less than the frame count.</param>
    /// <param name="frameCount">Positive number of unique frames required in the selected scene.</param>
    /// <param name="periodSeconds">Finite positive time for one complete cycle, retained without rounding.</param>
    /// <exception cref="ArgumentException">The group identity is null, empty or whitespace.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Frame indices, count or period are invalid.</exception>
    public SceneFlipbookFrame(string groupIdentity, int frameIndex, int frameCount, double periodSeconds)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(groupIdentity);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(frameCount);
        if ((uint)frameIndex >= (uint)frameCount)
        {
            throw new ArgumentOutOfRangeException(nameof(frameIndex));
        }

        if (!double.IsFinite(periodSeconds) || periodSeconds <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(periodSeconds));
        }

        GroupIdentity = groupIdentity;
        FrameIndex = frameIndex;
        FrameCount = frameCount;
        PeriodSeconds = periodSeconds;
    }

    /// <summary>The exact ordinal source group identity.</summary>
    public string GroupIdentity { get; }

    /// <summary>The original zero-based frame ordinal.</summary>
    public int FrameIndex { get; }

    /// <summary>The required complete number of frames in this group.</summary>
    public int FrameCount { get; }

    /// <summary>The unchanged authored period, independent of Float32 playback sampling.</summary>
    public double PeriodSeconds { get; }

    /// <summary>Selects one frame from an absolute time using the admitted Float32 native-clock period.</summary>
    /// <param name="absoluteSeconds">The nonnegative finite absolute presentation time; rest is zero.</param>
    /// <returns>The frame for the half-open cycle; an exact representable period endpoint wraps to zero.</returns>
    /// <remarks>
    ///     The workspace has already checked the period's positive finite Float32 representation.
    ///     No epsilon shifts boundaries. A sample below a frame boundary remains in the preceding frame.
    /// </remarks>
    internal int Sample(double absoluteSeconds)
    {
        var period = (double)(float)PeriodSeconds;
        var remainder = absoluteSeconds % period;
        return (int)Math.Min(FrameCount - 1d, Math.Floor(remainder / (period / FrameCount)));
    }
}
