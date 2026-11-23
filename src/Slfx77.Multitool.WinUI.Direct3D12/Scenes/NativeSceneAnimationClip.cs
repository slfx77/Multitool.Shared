namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>Maps one original animation index to its caller-supplied, optional playback interval.</summary>
/// <remarks>
///     Names, displayed order and channel key times never determine identity or duration.
///     Null and zero retain valid source metadata but cannot create a ranged playback session.
/// </remarks>
public sealed class NativeSceneAnimationClip
{
    /// <summary>Retains an exact animation index and authored or explicitly chosen interval.</summary>
    /// <param name="clipIndex">Nonnegative original document animation index.</param>
    /// <param name="intervalEndSeconds">Null, zero, or a positive finite interval end.</param>
    /// <exception cref="ArgumentOutOfRangeException">The index or supplied interval is negative, or the interval is nonfinite.</exception>
    public NativeSceneAnimationClip(int clipIndex, float? intervalEndSeconds)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(clipIndex);
        if (intervalEndSeconds is { } seconds && (!float.IsFinite(seconds) || seconds < 0))
        {
            throw new ArgumentOutOfRangeException(nameof(intervalEndSeconds));
        }

        ClipIndex = clipIndex;
        IntervalEndSeconds = intervalEndSeconds;
    }

    /// <summary>Gets the original document animation index, independent of duplicate names.</summary>
    public int ClipIndex { get; }

    /// <summary>Gets the explicit interval end without deriving a duration from keys or names.</summary>
    public float? IntervalEndSeconds { get; }

    /// <summary>Converts a playable interval to the existing transport's bounded time representation.</summary>
    /// <returns>A positive duration with at least one representable TimeSpan tick.</returns>
    /// <exception cref="ArgumentException">The interval is absent, zero, too short, or outside TimeSpan's range.</exception>
    internal TimeSpan GetDuration()
    {
        if (IntervalEndSeconds is not { } seconds || seconds <= 0)
        {
            throw new ArgumentException("A playback session requires an explicit positive interval.");
        }

        // Compare before conversion: the double representation of long.MaxValue rounds upward to 2^63.
        var ticks = Math.Round((double)seconds * TimeSpan.TicksPerSecond, MidpointRounding.ToEven);
        if (!double.IsFinite(ticks) || ticks < 1 || ticks >= 9223372036854775808d)
        {
            throw new ArgumentException("The playback interval must fit at least one TimeSpan tick without overflow.");
        }

        return TimeSpan.FromTicks((long)ticks);
    }

    /// <summary>Maps a clamped transport request back to source Float32 time, retaining the exact endpoint.</summary>
    /// <param name="position">Requested transport time; values outside the interval are clamped.</param>
    /// <param name="duration">The already validated duration of this exact interval.</param>
    /// <returns>Finite source time in the inclusive explicit interval.</returns>
    internal float ToSeconds(TimeSpan position, TimeSpan duration)
    {
        var ticks = Math.Clamp(position.Ticks, 0, duration.Ticks);
        var end = IntervalEndSeconds!.Value;
        return ticks == duration.Ticks ? end : Math.Min((float)(ticks / (double)TimeSpan.TicksPerSecond), end);
    }

    /// <summary>Copies successful Float32 source time into transport ticks without exceeding the explicit endpoint.</summary>
    /// <param name="seconds">Successful source time inside this interval.</param>
    /// <param name="duration">The already validated duration of this exact interval.</param>
    /// <returns>The bounded displayed time; the source endpoint maps to the exact duration ticks.</returns>
    internal TimeSpan ToPosition(float seconds, TimeSpan duration)
    {
        return seconds >= IntervalEndSeconds!.Value
            ? duration
            : TimeSpan.FromTicks((long)Math.Clamp(Math.Round((double)seconds * TimeSpan.TicksPerSecond,
                MidpointRounding.ToEven), 0, duration.Ticks));
    }
}
