// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.WinUI.Rendering;

/// <summary>A consistent copy of one frame-statistics window, from its start to the moment it was read.</summary>
/// <remarks>
///     A window starts when its statistics are created or reset. Averages leave out frames whose renderer did not
///     report the value and are NaN when no frame in the window has one. Present and fence-wait figures are
///     diagnostics only; frame rate, intervals, stalls and input latency are the measurements.
/// </remarks>
public readonly record struct NativeViewportFrameStatisticsSnapshot
{
    /// <summary>Gets the Stopwatch timestamp at which the window started.</summary>
    public long WindowStartTimestamp { get; init; }

    /// <summary>Gets the Stopwatch timestamp at which the window was read.</summary>
    public long ReadTimestamp { get; init; }

    /// <summary>Gets the time from the window's start to the read, in milliseconds.</summary>
    public double ElapsedMilliseconds { get; init; }

    /// <summary>Gets the presented frames in the window.</summary>
    public long FrameCount { get; init; }

    /// <summary>Gets every frame the statistics recorded since creation, which is the newest frame's index.</summary>
    public long RecordedFrameCount { get; init; }

    /// <summary>Gets the Stopwatch timestamp of the window's newest present, or zero when it has none.</summary>
    public long LastPresentTimestamp { get; init; }

    /// <summary>Gets the presented frames per second over the window's elapsed time, or zero before any time passed.</summary>
    /// <remarks>An idle static scene draws nothing, so compare this only over a span in which frames were requested.</remarks>
    public double AverageFramesPerSecond => ElapsedMilliseconds > 0 ? FrameCount * 1000d / ElapsedMilliseconds : 0;

    /// <summary>Gets the mean frame interval in milliseconds, or NaN without frames.</summary>
    public double AverageIntervalMilliseconds { get; init; }

    /// <summary>Gets the longest frame interval in the window, in milliseconds, or zero without frames.</summary>
    public double LongestIntervalMilliseconds { get; init; }

    /// <summary>Gets the Stopwatch timestamp of the present that ended the longest interval, or zero without frames.</summary>
    public long LongestIntervalPresentTimestamp { get; init; }

    /// <summary>
    ///     Gets the frames whose interval reached <see cref="NativeViewportFrameStatistics.StallMilliseconds" />.
    /// </summary>
    public long StallCount { get; init; }

    /// <summary>Gets the mean frame-callback time in milliseconds.</summary>
    public double AverageCallbackMilliseconds { get; init; }

    /// <summary>Gets the longest frame-callback time in milliseconds, or zero without frames.</summary>
    public double MaximumCallbackMilliseconds { get; init; }

    /// <summary>Gets the mean whole-renderer frame time in milliseconds.</summary>
    public double AverageRenderMilliseconds { get; init; }

    /// <summary>Gets the mean renderer CPU work outside the frame-slot wait and the present call, in milliseconds.</summary>
    public double AverageUpdateAndRecordMilliseconds { get; init; }

    /// <summary>Gets the mean native present call in milliseconds. Diagnostic only.</summary>
    public double AveragePresentMilliseconds { get; init; }

    /// <summary>Gets the mean frame-slot wait in milliseconds. Diagnostic only.</summary>
    public double AverageFenceWaitMilliseconds { get; init; }

    /// <summary>Gets the frames that showed a recorded input and so measured input-to-present latency.</summary>
    public long InputLatencyCount { get; init; }

    /// <summary>Gets the mean input-to-present latency in milliseconds, or NaN without measured input.</summary>
    public double AverageInputLatencyMilliseconds { get; init; }

    /// <summary>Gets the longest input-to-present latency in milliseconds, or NaN without measured input.</summary>
    public double MaximumInputLatencyMilliseconds { get; init; }
}
