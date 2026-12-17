// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.WinUI.Rendering;

/// <summary>Running sums over the recorded frames of one statistics window, copied whole by readers.</summary>
/// <remarks>Only the recording thread adds frames; a reader copies the value under the owner's sequence counter.</remarks>
internal struct NativeViewportFrameWindow
{
    private long _callbackCount;
    private double _callbackMaximum;
    private double _callbackSum;
    private long _fenceCount;
    private double _fenceSum;
    private long _frames;
    private double _intervalSum;
    private long _lastPresent;
    private long _latencyCount;
    private double _latencyMaximum;
    private double _latencySum;
    private double _longest;
    private long _longestPresent;
    private long _presentCount;
    private double _presentSum;
    private double _renderSum;
    private long _stalls;
    private long _workCount;
    private double _workSum;

    /// <summary>Starts an empty window.</summary>
    /// <param name="startTimestamp">Stopwatch timestamp at which the window starts.</param>
    /// <param name="firstFrame">The 1-based index of the first frame the window may contain.</param>
    internal NativeViewportFrameWindow(long startTimestamp, long firstFrame)
    {
        StartTimestamp = startTimestamp;
        FirstFrame = firstFrame;
    }

    /// <summary>Gets the Stopwatch timestamp at which the window starts.</summary>
    internal long StartTimestamp { get; }

    /// <summary>Gets the 1-based index of the first frame the window may contain.</summary>
    internal long FirstFrame { get; }

    /// <summary>Adds one recorded frame whose interval and input latency are already resolved.</summary>
    /// <param name="frame">The recorded frame.</param>
    internal void Add(in NativeViewportFrameTiming frame)
    {
        _frames++;
        _lastPresent = frame.PresentTimestamp;
        var interval = frame.IntervalMilliseconds;
        _intervalSum += interval;
        if (_frames == 1 || interval > _longest)
        {
            _longest = interval;
            _longestPresent = frame.PresentTimestamp;
        }

        if (interval >= NativeViewportFrameStatistics.StallMilliseconds)
        {
            _stalls++;
        }

        if (AddKnown(frame.CallbackMilliseconds, ref _callbackSum, ref _callbackCount))
        {
            _callbackMaximum = Math.Max(_callbackMaximum, frame.CallbackMilliseconds);
        }

        _renderSum += frame.RenderMilliseconds;
        AddKnown(frame.PresentMilliseconds, ref _presentSum, ref _presentCount);
        AddKnown(frame.FenceWaitMilliseconds, ref _fenceSum, ref _fenceCount);
        AddKnown(frame.UpdateAndRecordMilliseconds, ref _workSum, ref _workCount);
        if (AddKnown(frame.InputLatencyMilliseconds, ref _latencySum, ref _latencyCount))
        {
            _latencyMaximum = _latencyCount == 1
                ? frame.InputLatencyMilliseconds
                : Math.Max(_latencyMaximum, frame.InputLatencyMilliseconds);
        }
    }

    /// <summary>Copies the window into its public form.</summary>
    /// <param name="readTimestamp">Stopwatch timestamp of the read.</param>
    /// <param name="recordedFrames">Every frame recorded since the statistics were created.</param>
    /// <param name="millisecondsPerTick">Stopwatch tick length in milliseconds.</param>
    /// <returns>The window's counts, averages and extremes.</returns>
    internal readonly NativeViewportFrameStatisticsSnapshot ToSnapshot(long readTimestamp, long recordedFrames,
        double millisecondsPerTick)
    {
        return new NativeViewportFrameStatisticsSnapshot
        {
            WindowStartTimestamp = StartTimestamp,
            ReadTimestamp = readTimestamp,
            ElapsedMilliseconds = Math.Max(0, readTimestamp - StartTimestamp) * millisecondsPerTick,
            FrameCount = _frames,
            RecordedFrameCount = recordedFrames,
            LastPresentTimestamp = _lastPresent,
            AverageIntervalMilliseconds = Average(_intervalSum, _frames),
            LongestIntervalMilliseconds = _longest,
            LongestIntervalPresentTimestamp = _longestPresent,
            StallCount = _stalls,
            AverageCallbackMilliseconds = Average(_callbackSum, _callbackCount),
            MaximumCallbackMilliseconds = _callbackMaximum,
            AverageRenderMilliseconds = Average(_renderSum, _frames),
            AverageUpdateAndRecordMilliseconds = Average(_workSum, _workCount),
            AveragePresentMilliseconds = Average(_presentSum, _presentCount),
            AverageFenceWaitMilliseconds = Average(_fenceSum, _fenceCount),
            InputLatencyCount = _latencyCount,
            AverageInputLatencyMilliseconds = Average(_latencySum, _latencyCount),
            MaximumInputLatencyMilliseconds = _latencyCount == 0 ? double.NaN : _latencyMaximum
        };
    }

    /// <summary>Adds a reported value; NaN marks a value the renderer did not report.</summary>
    /// <param name="value">The frame's value, or NaN.</param>
    /// <param name="sum">The running sum.</param>
    /// <param name="count">The number of reported values.</param>
    /// <returns>Whether the value was reported and added.</returns>
    private static bool AddKnown(double value, ref double sum, ref long count)
    {
        if (double.IsNaN(value))
        {
            return false;
        }

        sum += value;
        count++;
        return true;
    }

    /// <summary>Divides a sum by its count.</summary>
    /// <param name="sum">The running sum.</param>
    /// <param name="count">The number of values.</param>
    /// <returns>The mean, or NaN without values.</returns>
    private static double Average(double sum, long count)
    {
        return count == 0 ? double.NaN : sum / count;
    }
}
