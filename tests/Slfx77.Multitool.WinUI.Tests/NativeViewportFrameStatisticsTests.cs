// SPDX-License-Identifier: 0BSD

using System.Runtime.CompilerServices;
using Slfx77.Multitool.WinUI.Rendering;
using Xunit;

namespace Slfx77.Multitool.WinUI.Tests;

/// <summary>Pins the frame statistics on an injected clock of 1000 ticks per second, so one tick is one millisecond.</summary>
/// <remarks>
///     Every expected value is worked by hand from the timestamps in the test. The first window starts at tick 1000.
///     Near misses: an idle gap measured present-to-present would read as a 4-second stall, and a 399 ms frame is not a
///     stall while a 400 ms frame is.
/// </remarks>
public sealed class NativeViewportFrameStatisticsTests
{
    private const long Start = 1000;

    /// <summary>The object size, in bytes, from which the runtime allocates on the large object heap.</summary>
    private const int LargeObjectBytes = 85_000;

    /// <summary>A woken loop's first frame is timed from its request, and later frames from the previous present.</summary>
    [Fact]
    public void IntervalsRunFromTheRequestAndThenFromPresentToPresent()
    {
        var statistics = Create(8);
        var first = statistics.Record(Frame(1010, 1020, 1000));
        var second = statistics.Record(Frame(1025, 1036));
        var third = statistics.Record(Frame(1040, 1053));

        Assert.Equal(1, first.Index);
        Assert.Equal(2, second.Index);
        Assert.Equal(3, third.Index);
        Assert.Equal(20, first.IntervalMilliseconds);
        Assert.Equal(16, second.IntervalMilliseconds);
        Assert.Equal(17, third.IntervalMilliseconds);

        var snapshot = statistics.Read(1060);
        Assert.Equal(Start, snapshot.WindowStartTimestamp);
        Assert.Equal(3, snapshot.FrameCount);
        Assert.Equal(3, snapshot.RecordedFrameCount);
        Assert.Equal(60, snapshot.ElapsedMilliseconds);
        Assert.Equal(50, snapshot.AverageFramesPerSecond);
        Assert.Equal(53d / 3, snapshot.AverageIntervalMilliseconds);
        Assert.Equal(20, snapshot.LongestIntervalMilliseconds);
        Assert.Equal(1020, snapshot.LongestIntervalPresentTimestamp);
        Assert.Equal(1053, snapshot.LastPresentTimestamp);
        Assert.Equal(0, snapshot.StallCount);
    }

    /// <summary>The very first frame without a request or an earlier present is timed from its own callback start.</summary>
    [Fact]
    public void AFirstFrameWithoutARequestIsTimedFromItsStart()
    {
        var frame = Create(8).Record(Frame(1010, 1030));
        Assert.Equal(20, frame.IntervalMilliseconds);
    }

    /// <summary>
    ///     An idle static scene is not a stall, a requested frame that is 400 ms or more late is, and the longest
    ///     interval names the present that ended it.
    /// </summary>
    [Fact]
    public void IdleIsNotAStallButALateRequestedFrameIs()
    {
        var statistics = Create(8);
        statistics.Record(Frame(1010, 1016, 1000));
        var woken = statistics.Record(Frame(5010, 5016, 5000));
        var late = statistics.Record(Frame(5400, 5500));
        var edge = statistics.Record(Frame(5890, 5900));
        statistics.Record(Frame(5905, 5916));
        var nearMiss = statistics.Record(Frame(6300, 6315));

        Assert.Equal(16, woken.IntervalMilliseconds);
        Assert.Equal(484, late.IntervalMilliseconds);
        Assert.Equal(400, edge.IntervalMilliseconds);
        Assert.Equal(399, nearMiss.IntervalMilliseconds);

        var snapshot = statistics.Read(7000);
        Assert.Equal(6, snapshot.FrameCount);
        Assert.Equal(2, snapshot.StallCount);
        Assert.Equal(484, snapshot.LongestIntervalMilliseconds);
        Assert.Equal(5500, snapshot.LongestIntervalPresentTimestamp);
    }

    /// <summary>
    ///     ReadAndReset returns the ended window whole; the next read covers only later frames, so its longest interval
    ///     and stall count are those since the last read.
    /// </summary>
    [Fact]
    public void ReadAndResetStartsANewWindowWithoutLosingOrRepeatingFrames()
    {
        var statistics = Create(8);
        statistics.Record(Frame(1010, 1016, 1000));
        statistics.Record(Frame(1400, 1500));
        statistics.Record(Frame(1505, 1516));

        var ended = statistics.ReadAndReset(2000);
        Assert.Equal(3, ended.FrameCount);
        Assert.Equal(1, ended.StallCount);
        Assert.Equal(484, ended.LongestIntervalMilliseconds);
        Assert.Equal(1000, ended.ElapsedMilliseconds);

        var empty = statistics.Read(2010);
        Assert.Equal(2000, empty.WindowStartTimestamp);
        Assert.Equal(10, empty.ElapsedMilliseconds);
        Assert.Equal(0, empty.FrameCount);
        Assert.Equal(3, empty.RecordedFrameCount);
        Assert.Equal(0, empty.StallCount);
        Assert.Equal(0, empty.LongestIntervalMilliseconds);
        Assert.Equal(0, empty.AverageFramesPerSecond);
        Assert.True(double.IsNaN(empty.AverageIntervalMilliseconds));

        statistics.Record(Frame(2020, 2030, 2015));
        statistics.Record(Frame(2035, 2046));
        var next = statistics.ReadAndReset(2100);
        Assert.Equal(2, next.FrameCount);
        Assert.Equal(5, next.RecordedFrameCount);
        Assert.Equal(0, next.StallCount);
        Assert.Equal(16, next.LongestIntervalMilliseconds);
        Assert.Equal(2046, next.LongestIntervalPresentTimestamp);
        Assert.Equal(0, statistics.Read(2200).FrameCount);
    }

    /// <summary>Reset drops the current window unread; the newest of two resets before a frame sets the window start.</summary>
    [Fact]
    public void ResetDropsTheWindowAndTheNewestResetWins()
    {
        var statistics = Create(8);
        statistics.Record(Frame(1010, 1016, 1000));
        statistics.Record(Frame(1400, 1500));
        statistics.Reset(1600);
        statistics.Reset(1650);
        statistics.Record(Frame(1700, 1716, 1690));

        var snapshot = statistics.Read(1750);
        Assert.Equal(1650, snapshot.WindowStartTimestamp);
        Assert.Equal(1, snapshot.FrameCount);
        Assert.Equal(3, snapshot.RecordedFrameCount);
        Assert.Equal(0, snapshot.StallCount);
        Assert.Equal(26, snapshot.LongestIntervalMilliseconds);
    }

    /// <summary>
    ///     The first waiting input is taken once, by the first frame that starts after it, and later inputs wait with it,
    ///     so the frame reports the input that waited longest; an input that arrives after a frame started waits for the
    ///     next frame. Near miss: keeping the newest input would report 22 ms for the first frame.
    /// </summary>
    [Fact]
    public void InputLatencyReportsTheFirstWaitingInputOnceAtTheFrameThatTookIt()
    {
        var statistics = Create(8);
        statistics.RecordInput(1005);
        statistics.RecordInput(1008);
        statistics.RecordInput(1003);
        var shown = Shown(statistics, 1010, 1030, 1000);
        var later = Shown(statistics, 1040, 1050);
        statistics.RecordInput(1062);
        var early = Shown(statistics, 1060, 1070);
        var next = Shown(statistics, 1075, 1090);

        Assert.Equal(1005, shown.InputTimestamp);
        Assert.Equal(25, shown.InputLatencyMilliseconds);
        Assert.Equal(0, later.InputTimestamp);
        Assert.True(double.IsNaN(later.InputLatencyMilliseconds));
        Assert.Equal(0, early.InputTimestamp);
        Assert.True(double.IsNaN(early.InputLatencyMilliseconds));
        Assert.Equal(1062, next.InputTimestamp);
        Assert.Equal(28, next.InputLatencyMilliseconds);

        var snapshot = statistics.Read(1100);
        Assert.Equal(2, snapshot.InputLatencyCount);
        Assert.Equal(26.5, snapshot.AverageInputLatencyMilliseconds);
        Assert.Equal(28, snapshot.MaximumInputLatencyMilliseconds);
    }

    /// <summary>Without recorded input the latency figures are unknown, and a non-positive timestamp is refused.</summary>
    [Fact]
    public void NoInputMeansNoLatency()
    {
        var statistics = Create(8);
        statistics.Record(Frame(1010, 1020, 1000));

        var snapshot = statistics.Read(1100);
        Assert.Equal(0, snapshot.InputLatencyCount);
        Assert.True(double.IsNaN(snapshot.AverageInputLatencyMilliseconds));
        Assert.True(double.IsNaN(snapshot.MaximumInputLatencyMilliseconds));
        Assert.Throws<ArgumentOutOfRangeException>(() => statistics.RecordInput(0));
    }

    /// <summary>
    ///     The ring keeps the newest frames oldest first after it wraps, limited by the destination and the current
    ///     window, while the window's sums still cover every frame.
    /// </summary>
    [Fact]
    public void CopyFramesKeepsTheNewestFramesOldestFirstAfterTheRingWraps()
    {
        var statistics = Create(4);
        for (var frame = 0; frame < 6; frame++)
        {
            statistics.Record(Frame(1000 + frame * 20, 1010 + frame * 20));
        }

        var frames = new NativeViewportFrameTiming[8];
        Assert.Equal(4, statistics.CopyFrames(frames));
        for (var offset = 0; offset < 4; offset++)
        {
            Assert.Equal(3 + offset, frames[offset].Index);
            Assert.Equal(1050 + offset * 20, frames[offset].PresentTimestamp);
        }

        var newest = new NativeViewportFrameTiming[2];
        Assert.Equal(2, statistics.CopyFrames(newest));
        Assert.Equal(5, newest[0].Index);
        Assert.Equal(6, newest[1].Index);
        Assert.Equal(0, statistics.CopyFrames(Span<NativeViewportFrameTiming>.Empty));
        Assert.Equal(6, statistics.Read(1200).FrameCount);

        statistics.Reset(1200);
        Assert.Equal(0, statistics.CopyFrames(frames));
        statistics.Record(Frame(1210, 1220, 1205));
        Assert.Equal(1, statistics.CopyFrames(frames));
        Assert.Equal(7, frames[0].Index);
    }

    /// <summary>
    ///     Averages leave out frames whose renderer did not report a value, update-and-record work is clamped at zero,
    ///     and a window without reports averages to NaN.
    /// </summary>
    [Fact]
    public void UnreportedDiagnosticsAreLeftOutOfTheAverages()
    {
        var statistics = Create(8);
        var reported = statistics.Record(Frame(1000, 1010, 995, 2, 3));
        statistics.Record(Frame(1012, 1020));
        var clamped = statistics.Record(Frame(1030, 1036, 0, 4, 3));

        Assert.Equal(5, reported.UpdateAndRecordMilliseconds);
        Assert.Equal(0, clamped.UpdateAndRecordMilliseconds);
        Assert.True(double.IsNaN(Frame(1000, 1010, 0, 2).UpdateAndRecordMilliseconds));

        var snapshot = statistics.Read(1100);
        Assert.Equal(8, snapshot.AverageRenderMilliseconds);
        Assert.Equal(3, snapshot.AveragePresentMilliseconds);
        Assert.Equal(3, snapshot.AverageFenceWaitMilliseconds);
        Assert.Equal(2.5, snapshot.AverageUpdateAndRecordMilliseconds);
        Assert.Equal(9, snapshot.AverageCallbackMilliseconds);
        Assert.Equal(11, snapshot.MaximumCallbackMilliseconds);

        var silent = Create(8);
        silent.Record(Frame(1000, 1010));
        var unknown = silent.Read(1100);
        Assert.True(double.IsNaN(unknown.AveragePresentMilliseconds));
        Assert.True(double.IsNaN(unknown.AverageFenceWaitMilliseconds));
        Assert.True(double.IsNaN(unknown.AverageUpdateAndRecordMilliseconds));
        Assert.Equal(10, unknown.AverageRenderMilliseconds);
    }

    /// <summary>A capacity below one frame is refused.</summary>
    [Fact]
    public void CapacityMustBePositive()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new NativeViewportFrameStatistics(0));
        Assert.Equal(NativeViewportFrameStatistics.DefaultCapacity, new NativeViewportFrameStatistics().Capacity);
    }

    /// <summary>
    ///     The default ring, with its array header, stays below the large-object threshold, so every viewport's
    ///     statistics are collected with the young generations. Near miss: 1024 frames of 112 bytes need 114,712 bytes.
    /// </summary>
    [Fact]
    public void TheDefaultRingStaysOffTheLargeObjectHeap()
    {
        long frameBytes = Unsafe.SizeOf<NativeViewportFrameTiming>();
        var arrayBytes = frameBytes * NativeViewportFrameStatistics.DefaultCapacity + 3 * IntPtr.Size;
        Assert.True(arrayBytes < LargeObjectBytes, $"The default ring takes {arrayBytes} bytes.");
    }

    /// <summary>Creates statistics on the millisecond test clock whose first window starts at <see cref="Start" />.</summary>
    /// <param name="capacity">The ring capacity.</param>
    /// <returns>Empty statistics.</returns>
    private static NativeViewportFrameStatistics Create(int capacity)
    {
        return new NativeViewportFrameStatistics(capacity, 1000, Start);
    }

    /// <summary>Builds an unrecorded frame whose render time is its start-to-present span and whose callback adds 1 ms.</summary>
    /// <param name="start">The callback start tick.</param>
    /// <param name="present">The present tick.</param>
    /// <param name="request">The waking request tick, or zero while frames were requested without a break.</param>
    /// <param name="presentMilliseconds">The reported present call, or NaN.</param>
    /// <param name="fenceMilliseconds">The reported frame-slot wait, or NaN.</param>
    /// <returns>The frame as the viewport hands it to the statistics.</returns>
    private static NativeViewportFrameTiming Frame(long start, long present, long request = 0,
        double presentMilliseconds = double.NaN, double fenceMilliseconds = double.NaN)
    {
        return new NativeViewportFrameTiming(1, NativeViewportFrameReasons.Invalidated, request, 0, start, present,
            present - start + 1, present - start, presentMilliseconds, fenceMilliseconds, -1);
    }

    /// <summary>Begins and records a frame as the viewport does, taking the waiting input at the frame's start.</summary>
    /// <param name="statistics">The statistics that keep the waiting input and record the frame.</param>
    /// <param name="start">The callback start tick.</param>
    /// <param name="present">The present tick.</param>
    /// <param name="request">The waking request tick, or zero while frames were requested without a break.</param>
    /// <returns>The recorded frame.</returns>
    private static NativeViewportFrameTiming Shown(NativeViewportFrameStatistics statistics, long start, long present,
        long request = 0)
    {
        return statistics.Record(Frame(start, present, request) with { InputTimestamp = statistics.TakeInput(start) });
    }
}
