namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>Derives clip position and continuous presentation time from one timestamp anchor.</summary>
/// <remarks>The caller commits a proposed position only after its complete CPU sample succeeds.
/// Pausing retains that successful position; an unsampled interval never advances it.</remarks>
internal sealed class ScenePlaybackClock
{
    private readonly long _frequency;
    private long _anchorTimestamp;
    private double _anchorPosition;
    private double _anchorPresentationTime;
    private float _duration;
    private bool _loop;

    /// <summary>Retains the actual timestamp frequency used by native frame callbacks.</summary>
    /// <param name="frequency">Positive ticks per second, normally Stopwatch.Frequency.</param>
    /// <exception cref="ArgumentOutOfRangeException">The frequency is not positive.</exception>
    internal ScenePlaybackClock(long frequency)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(frequency);
        _frequency = frequency;
    }

    /// <summary>Gets whether absolute time is advancing.</summary>
    internal bool IsPlaying { get; private set; }
    /// <summary>Gets the last successfully sampled position.</summary>
    internal float Position { get; private set; }
    /// <summary>Gets successful presentation time, retaining elapsed cycles when clip position wraps.</summary>
    internal double PresentationTimeSeconds { get; private set; }
    /// <summary>Gets the explicitly configured interval, or null after an unrestricted paused seek.</summary>
    internal float? IntervalEndSeconds { get; private set; }
    /// <summary>Gets the configured loop policy, or null when no interval is configured.</summary>
    internal bool? Loop => IntervalEndSeconds.HasValue ? _loop : null;

    /// <summary>Sets an already sampled absolute position and stops prior play intent.</summary>
    /// <param name="seconds">Finite nonnegative successful sample time.</param>
    /// <exception cref="ArgumentOutOfRangeException">The position is negative or nonfinite.</exception>
    internal void Seek(float seconds)
    {
        if (!float.IsFinite(seconds) || seconds < 0) throw new ArgumentOutOfRangeException(nameof(seconds));
        Position = seconds;
        PresentationTimeSeconds = seconds;
        IsPlaying = false;
        IntervalEndSeconds = null;
    }

    /// <summary>Starts an explicit playback interval from the last successful sample.</summary>
    /// <param name="duration">Positive finite end time; no duration is inferred from names or channel keys.</param>
    /// <param name="loop">Whether the explicit interval repeats.</param>
    /// <param name="timestamp">Current timestamp in the retained frequency domain.</param>
    /// <exception cref="ArgumentOutOfRangeException">Duration is invalid or the current position exceeds it.</exception>
    /// <remarks>The caller samples zero before restarting a clip already at its end.</remarks>
    internal void Play(float duration, bool loop, long timestamp)
    {
        if (!float.IsFinite(duration) || duration <= 0 || Position >= duration)
            throw new ArgumentOutOfRangeException(nameof(duration));
        _duration = duration;
        IntervalEndSeconds = duration;
        _loop = loop;
        _anchorPosition = Position;
        _anchorPresentationTime = PresentationTimeSeconds;
        _anchorTimestamp = timestamp;
        IsPlaying = true;
    }

    /// <summary>Publishes a successful bounded seek without replaying an endpoint from zero.</summary>
    /// <param name="seconds">Successfully sampled time in the inclusive interval.</param>
    /// <param name="duration">Positive finite explicit interval end.</param>
    /// <param name="loop">Explicit policy for the next advancing frame.</param>
    /// <param name="playing">Prior play intent for this same clip; false for a changed clip.</param>
    /// <param name="timestamp">Actual timestamp after the successful sample.</param>
    /// <exception cref="ArgumentOutOfRangeException">The interval or position is invalid.</exception>
    /// <remarks>An advancing endpoint stays published until the next frame ends or wraps the interval.</remarks>
    internal void SeekPlayback(float seconds, float duration, bool loop, bool playing, long timestamp)
    {
        if (!float.IsFinite(duration) || duration <= 0)
            throw new ArgumentOutOfRangeException(nameof(duration));
        if (!float.IsFinite(seconds) || seconds < 0 || seconds > duration)
            throw new ArgumentOutOfRangeException(nameof(seconds));
        Position = seconds;
        PresentationTimeSeconds = seconds;
        _duration = duration;
        IntervalEndSeconds = duration;
        _loop = loop;
        _anchorPosition = seconds;
        _anchorPresentationTime = seconds;
        _anchorTimestamp = timestamp;
        IsPlaying = playing;
    }

    /// <summary>Calculates a proposed sample from one absolute timestamp, without modifying published time.</summary>
    /// <param name="timestamp">Current frame timestamp, no earlier than the play anchor.</param>
    /// <returns>Clip-local seconds, whether the nonlooping interval ended, and continuous presentation seconds.</returns>
    /// <exception cref="InvalidOperationException">The clock is paused or time precedes the play anchor.</exception>
    internal (float Seconds, bool Ended, double PresentationSeconds) Propose(long timestamp)
    {
        if (!IsPlaying || timestamp < _anchorTimestamp)
            throw new InvalidOperationException("The clip clock requires an advancing timestamp after its play anchor.");
        // Unsigned subtraction retains the exact interval even when signed timestamps straddle zero.
        var ticks = unchecked((ulong)timestamp - (ulong)_anchorTimestamp);
        var elapsed = ticks / (double)_frequency;
        var seconds = _anchorPosition + elapsed;
        if (!_loop && seconds >= _duration)
            return (_duration, true, _anchorPresentationTime + (_duration - _anchorPosition));
        var presentationSeconds = _anchorPresentationTime + elapsed;
        if (_loop) seconds %= _duration;
        // Rounding immediately below a loop boundary may reach the end; keep that frame within the interval.
        var rounded = (float)seconds;
        return (_loop && rounded >= _duration ? MathF.BitDecrement(_duration) : rounded, false, presentationSeconds);
    }

    /// <summary>Publishes the position only after its paired pose and normal sample succeeds.</summary>
    /// <param name="seconds">Finite nonnegative proposed sample time.</param>
    /// <param name="ended">Whether the nonlooping interval ends at this sample.</param>
    /// <param name="presentationSeconds">Finite nonnegative absolute time sampled with the same pose.</param>
    internal void Commit(float seconds, bool ended, double presentationSeconds)
    {
        if (!float.IsFinite(seconds) || seconds < 0) throw new ArgumentOutOfRangeException(nameof(seconds));
        if (!double.IsFinite(presentationSeconds) || presentationSeconds < 0)
            throw new ArgumentOutOfRangeException(nameof(presentationSeconds));
        Position = seconds;
        PresentationTimeSeconds = presentationSeconds;
        if (ended) IsPlaying = false;
    }

    /// <summary>Stops play intent at the last successfully sampled position.</summary>
    internal void Pause() => IsPlaying = false;
}
