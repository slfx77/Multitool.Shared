// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.WinUI.Rendering;
using Xunit;

namespace Slfx77.Multitool.WinUI.Tests;

/// <summary>Pins how the viewport's frame timer turns one render callback into a recorded frame.</summary>
/// <remarks>
///     Statistics run on an injected clock of 1000 ticks per second, so one tick is one millisecond. Near miss: reading
///     the renderer's diagnostics after the frame observers ran would report a later offscreen frame's present time.
/// </remarks>
public sealed class NativeViewportFrameTimerTests
{
    /// <summary>A frame's reasons combine a pending invalidation and the renderer's continuous request.</summary>
    [Fact]
    public void ReasonsCombineInvalidationAndContinuousFrames()
    {
        Assert.Equal(NativeViewportFrameReasons.None, NativeViewportFrameTimer.Reasons(false, false));
        Assert.Equal(NativeViewportFrameReasons.Invalidated, NativeViewportFrameTimer.Reasons(true, false));
        Assert.Equal(NativeViewportFrameReasons.Continuous, NativeViewportFrameTimer.Reasons(false, true));
        Assert.Equal(NativeViewportFrameReasons.Invalidated | NativeViewportFrameReasons.Continuous,
            NativeViewportFrameTimer.Reasons(true, true));
    }

    /// <summary>
    ///     The renderer's diagnostics are captured at the present, before observers run; completion adds the callback
    ///     time and records the frame timed from the loop's request.
    /// </summary>
    [Fact]
    public void PresentedFrameCapturesDiagnosticsAndCompletesIntoTheStatistics()
    {
        var statistics = new NativeViewportFrameStatistics(8, 1000, 1000);
        var timer = new NativeViewportFrameTimer(statistics);
        using var renderer = new DiagnosticRenderer
        {
            LastPresentMilliseconds = 4.5,
            LastFenceWaitMilliseconds = 1.5,
            LastDrawCount = 12
        };

        timer.Request(1000);
        var presented = timer.Presented(3, NativeViewportFrameReasons.Invalidated, 1010, 1025, renderer);
        Assert.Equal(3, presented.Generation);
        Assert.Equal(NativeViewportFrameReasons.Invalidated, presented.Reasons);
        Assert.Equal(1000, presented.RequestTimestamp);
        Assert.Equal(15, presented.RenderMilliseconds);
        Assert.Equal(4.5, presented.PresentMilliseconds);
        Assert.Equal(1.5, presented.FenceWaitMilliseconds);
        Assert.Equal(9, presented.UpdateAndRecordMilliseconds);
        Assert.Equal(12, presented.DrawCount);
        Assert.True(double.IsNaN(presented.CallbackMilliseconds));
        Assert.Equal(0, presented.Index);
        Assert.Equal(0, statistics.Read(1026).FrameCount);

        renderer.LastPresentMilliseconds = 99;
        var recorded = timer.Complete(in presented, 1030);
        Assert.Equal(20, recorded.CallbackMilliseconds);
        Assert.Equal(4.5, recorded.PresentMilliseconds);
        Assert.Equal(1, recorded.Index);
        Assert.Equal(25, recorded.IntervalMilliseconds);
        Assert.Equal(1, statistics.Read(1040).FrameCount);
    }

    /// <summary>One frame consumes the request; the next frame of an unbroken loop is timed present-to-present.</summary>
    [Fact]
    public void ARequestIsConsumedByTheFrameItWoke()
    {
        var timer = new NativeViewportFrameTimer(new NativeViewportFrameStatistics(8, 1000, 1000));
        timer.Request(1000);
        timer.Complete(timer.Presented(1, NativeViewportFrameReasons.Invalidated, 1010, 1020, null), 1021);

        var next = timer.Presented(1, NativeViewportFrameReasons.Continuous, 1030, 1036, null);
        Assert.Equal(0, next.RequestTimestamp);
        Assert.Equal(16, timer.Complete(in next, 1037).IntervalMilliseconds);
    }

    /// <summary>A loop attached again before it presented is timed from the newest attachment, not the first.</summary>
    [Fact]
    public void TheNewestRequestTimesTheFrame()
    {
        var timer = new NativeViewportFrameTimer(new NativeViewportFrameStatistics(8, 1000, 1000));
        timer.Request(1000);
        timer.Request(3000);

        var frame = timer.Complete(timer.Presented(1, NativeViewportFrameReasons.Invalidated, 3005, 3016, null), 3017);
        Assert.Equal(3000, frame.RequestTimestamp);
        Assert.Equal(16, frame.IntervalMilliseconds);
    }

    /// <summary>
    ///     A frame reports the input that waited when it began, even when another input arrives while it renders, as one
    ///     recorded from another thread may; the next frame reports that one. Near miss: pairing at recording time would
    ///     find only the newer input, later than the frame's start, and report no latency for either frame.
    /// </summary>
    [Fact]
    public void AnInputArrivingDuringRenderWaitsForTheNextFrame()
    {
        var statistics = new NativeViewportFrameStatistics(8, 1000, 1000);
        var timer = new NativeViewportFrameTimer(statistics);
        statistics.RecordInput(1005);
        timer.Begin(1010);
        statistics.RecordInput(1012);
        var first = timer.Complete(timer.Presented(1, NativeViewportFrameReasons.Invalidated, 1010, 1026, null), 1027);
        timer.Begin(1030);
        var second = timer.Complete(timer.Presented(1, NativeViewportFrameReasons.Invalidated, 1030, 1046, null), 1047);

        Assert.Equal(1005, first.InputTimestamp);
        Assert.Equal(21, first.InputLatencyMilliseconds);
        Assert.Equal(1012, second.InputTimestamp);
        Assert.Equal(34, second.InputLatencyMilliseconds);
        Assert.Equal(2, statistics.Read(1050).InputLatencyCount);
    }

    /// <summary>
    ///     An input taken by a frame that did not present is reported by the next frame that does, while a newer input
    ///     keeps waiting for the frame after it.
    /// </summary>
    [Fact]
    public void AnInputTakenByAnUnpresentedFrameIsReportedByTheNextPresent()
    {
        var statistics = new NativeViewportFrameStatistics(8, 1000, 1000);
        var timer = new NativeViewportFrameTimer(statistics);
        statistics.RecordInput(1005);
        timer.Begin(1010);
        statistics.RecordInput(1020);
        timer.Begin(1030);
        var shown = timer.Complete(timer.Presented(1, NativeViewportFrameReasons.Invalidated, 1030, 1045, null), 1046);
        timer.Begin(1050);
        var next = timer.Complete(timer.Presented(1, NativeViewportFrameReasons.Invalidated, 1050, 1066, null), 1067);

        Assert.Equal(1005, shown.InputTimestamp);
        Assert.Equal(40, shown.InputLatencyMilliseconds);
        Assert.Equal(1020, next.InputTimestamp);
        Assert.Equal(46, next.InputLatencyMilliseconds);
    }

    /// <summary>A renderer without diagnostics leaves present, fence-wait, work and draw figures unknown.</summary>
    [Fact]
    public void ARendererWithoutDiagnosticsReportsUnknownFigures()
    {
        var timer = new NativeViewportFrameTimer(new NativeViewportFrameStatistics(8, 1000, 1000));
        using var renderer = new PlainRenderer();

        var frame = timer.Presented(1, NativeViewportFrameReasons.Continuous, 1010, 1020, renderer);
        Assert.True(double.IsNaN(frame.PresentMilliseconds));
        Assert.True(double.IsNaN(frame.FenceWaitMilliseconds));
        Assert.True(double.IsNaN(frame.UpdateAndRecordMilliseconds));
        Assert.Equal(-1, frame.DrawCount);
        Assert.Equal(10, frame.RenderMilliseconds);
    }

    /// <summary>A renderer that reports its last frame's present, fence wait and draws, set directly by the test.</summary>
    private sealed class DiagnosticRenderer : INativeViewportRenderer, INativeViewportFrameDiagnostics
    {
        /// <inheritdoc />
        public double LastPresentMilliseconds { get; set; }

        /// <inheritdoc />
        public double LastFenceWaitMilliseconds { get; set; }

        /// <inheritdoc />
        public int LastDrawCount { get; set; }

        /// <inheritdoc />
        public NativeViewportRenderState State => NativeViewportRenderState.Ready;

        /// <inheritdoc />
        public bool RequiresContinuousFrames => false;

        /// <summary>Accepts and discards subscriptions because the fixture never changes state.</summary>
        public event EventHandler? StateChanged
        {
            add { }
            remove { }
        }

        /// <inheritdoc />
        public void Initialize(INativeViewportGraphicsLease graphics)
        {
        }

        /// <inheritdoc />
        public bool Render(INativeViewportSurface surface, in NativeViewportFrame frame)
        {
            return true;
        }

        /// <inheritdoc />
        public void Dispose()
        {
        }
    }

    /// <summary>A renderer that only satisfies the viewport contract; the timer never calls it.</summary>
    private sealed class PlainRenderer : INativeViewportRenderer
    {
        /// <inheritdoc />
        public NativeViewportRenderState State => NativeViewportRenderState.Ready;

        /// <inheritdoc />
        public bool RequiresContinuousFrames => false;

        /// <summary>Accepts and discards subscriptions because the fixture never changes state.</summary>
        public event EventHandler? StateChanged
        {
            add { }
            remove { }
        }

        /// <inheritdoc />
        public void Initialize(INativeViewportGraphicsLease graphics)
        {
        }

        /// <inheritdoc />
        public bool Render(INativeViewportSurface surface, in NativeViewportFrame frame)
        {
            return true;
        }

        /// <inheritdoc />
        public void Dispose()
        {
        }
    }
}
