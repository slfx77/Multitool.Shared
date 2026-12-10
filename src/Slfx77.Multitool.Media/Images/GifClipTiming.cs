// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Media.Images;

/// <summary>Samples a looping clip and rounds its cumulative frame boundaries to GIF centiseconds.</summary>
public sealed class GifClipTiming
{
    private readonly long _centiseconds;

    /// <summary>Creates a timing plan for one pass through the source clip.</summary>
    /// <param name="duration">Positive clip duration in seconds.</param>
    /// <param name="framesPerSecond">Requested sample rate between 1 and 100.</param>
    public GifClipTiming(double duration, int framesPerSecond)
    {
        if (!double.IsFinite(duration) || duration <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(duration));
        }

        ArgumentOutOfRangeException.ThrowIfLessThan(framesPerSecond, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(framesPerSecond, 100);
        Duration = duration;
        _centiseconds = Math.Max(1L, checked((long)Math.Round(duration * 100, MidpointRounding.AwayFromZero)));
        FrameCount = Math.Max(1, checked((int)Math.Min(_centiseconds,
            Math.Round(duration * framesPerSecond, MidpointRounding.AwayFromZero))));
    }

    /// <summary>Gets the number of frames in the encoded loop.</summary>
    public int FrameCount { get; }

    /// <summary>Gets the original clip duration in seconds.</summary>
    public double Duration { get; }

    /// <summary>Gets a zero-based frame's sample time without duplicating the terminal pose.</summary>
    /// <param name="index">The frame within this plan.</param>
    public double SampleTime(int index)
    {
        ValidateIndex(index);
        return Duration * index / FrameCount;
    }

    /// <summary>Gets a frame's positive display delay, in centiseconds.</summary>
    /// <param name="index">The frame within this plan.</param>
    public int Delay(int index)
    {
        ValidateIndex(index);
        return checked((int)(Boundary(index + 1) - Boundary(index)));
    }

    private long Boundary(int frame) =>
        (long)Math.Round((double)frame * _centiseconds / FrameCount, MidpointRounding.AwayFromZero);

    private void ValidateIndex(int index)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, FrameCount);
    }
}
