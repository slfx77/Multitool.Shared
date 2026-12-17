// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Presentation;

/// <summary>
///     Conditions one camera's per-frame timestep: the median of the last three raw samples, then a ceiling.
/// </summary>
/// <remarks>
///     <para>
///         A single spiked frame (a collection pause, a compositor stall) would otherwise integrate as a visible camera
///         jump. The median rejects a lone outlier and, unlike an exponential average, adds no steady-state lag: when
///         the three samples agree the output is the current sample. Two consecutive long frames are a genuine
///         slowdown and pass through.
///     </para>
///     <para>
///         The ceiling runs after the median, so a sustained stall still reaches the camera, bounded, instead of being
///         discarded. Because the ceiling is a monotonic clamp the order is immaterial to the output: clamping the raw
///         samples first, as <c>NativeViewportFrame.DeltaSeconds</c> already does, yields exactly the same values.
///         Until three samples exist the missing history repeats the current sample, so the first two frames pass
///         through unchanged instead of being pulled toward an invented zero.
///     </para>
///     <para>
///         This is Bethesda Multitool's World tab filter (<c>FrameDeltaFilter</c> at donor snapshot 521559b8). A
///         class rather than a struct, because a copied struct would silently lose its history; each camera owns one
///         instance and calls <see cref="Reset" /> when its frames stop for a scene load. Not thread-safe: the owning
///         render loop is the only writer.
///     </para>
/// </remarks>
public sealed class FrameDeltaFilter
{
    /// <summary>
    ///     The World tab's ceiling in seconds, equal to <see cref="CameraMotionOptions.MaximumDeltaSeconds" />'s
    ///     default.
    /// </summary>
    public const float DefaultMaximumSeconds = 0.1f;

    private float _previous1;
    private float _previous2;

    /// <summary>Creates a filter with the World tab's 0.1 second ceiling.</summary>
    public FrameDeltaFilter() : this(DefaultMaximumSeconds)
    {
    }

    /// <summary>Creates a filter with an explicit ceiling.</summary>
    /// <param name="maximumSeconds">The largest timestep the filter returns; positive and finite.</param>
    /// <exception cref="ArgumentOutOfRangeException">The ceiling is not positive and finite.</exception>
    public FrameDeltaFilter(float maximumSeconds)
    {
        if (!float.IsFinite(maximumSeconds) || maximumSeconds <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(maximumSeconds));
        }

        MaximumSeconds = maximumSeconds;
    }

    /// <summary>Gets the largest timestep the filter returns.</summary>
    public float MaximumSeconds { get; }

    /// <summary>Gets how many samples of history the next median can use, from zero to two.</summary>
    public int HistoryCount { get; private set; }

    /// <summary>Discards the history, so that the gap of a scene load or a hidden view cannot become motion.</summary>
    public void Reset()
    {
        _previous1 = 0;
        _previous2 = 0;
        HistoryCount = 0;
    }

    /// <summary>Feeds one measured timestep and returns the value the camera integrates.</summary>
    /// <param name="rawSeconds">The measured wall-clock interval of this frame; finite and not negative.</param>
    /// <returns>The median of this sample and the two before it, at most <see cref="MaximumSeconds" />.</returns>
    /// <exception cref="ArgumentOutOfRangeException">
    ///     The sample is negative or not finite; the history is unchanged.
    /// </exception>
    public float Push(float rawSeconds)
    {
        if (!float.IsFinite(rawSeconds) || rawSeconds < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(rawSeconds));
        }

        var previous1 = HistoryCount >= 1 ? _previous1 : rawSeconds;
        var previous2 = HistoryCount >= 2 ? _previous2 : rawSeconds;
        _previous2 = _previous1;
        _previous1 = rawSeconds;
        if (HistoryCount < 2)
        {
            HistoryCount++;
        }

        var median = MathF.Max(MathF.Min(rawSeconds, previous1),
            MathF.Min(MathF.Max(rawSeconds, previous1), previous2));
        return median > MaximumSeconds ? MaximumSeconds : median;
    }
}
