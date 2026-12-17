// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.WinUI.Rendering;

/// <summary>Turns one viewport's render callbacks into recorded frame timings without allocating.</summary>
/// <param name="statistics">The statistics the viewport records into, possibly shared with its successors.</param>
/// <remarks>All members run on the viewport's UI thread, inside or around its composition callback.</remarks>
internal sealed class NativeViewportFrameTimer(NativeViewportFrameStatistics statistics)
{
    private long _input;
    private long _request;

    /// <summary>Gets the statistics this viewport records into.</summary>
    internal NativeViewportFrameStatistics Statistics => statistics;

    /// <summary>Classifies why a frame callback renders.</summary>
    /// <param name="invalidated">Whether an explicit invalidation is pending.</param>
    /// <param name="continuous">Whether the renderer asks for continuous frames.</param>
    /// <returns>The frame's reasons.</returns>
    internal static NativeViewportFrameReasons Reasons(bool invalidated, bool continuous)
    {
        var reasons = NativeViewportFrameReasons.None;
        if (invalidated)
        {
            reasons |= NativeViewportFrameReasons.Invalidated;
        }

        if (continuous)
        {
            reasons |= NativeViewportFrameReasons.Continuous;
        }

        return reasons;
    }

    /// <summary>Reports one recorded frame to each observer; a timing observer cannot fail the frame or its peers.</summary>
    /// <param name="sender">The viewport that presented the frame.</param>
    /// <param name="handlers">The viewport's frame-timing observers, or null without any.</param>
    /// <param name="timing">The frame as the statistics recorded it.</param>
    /// <remarks>Enumerates the invocation list without allocating.</remarks>
    internal static void Raise(object sender, EventHandler<NativeViewportFrameTiming>? handlers,
        NativeViewportFrameTiming timing)
    {
        foreach (var handler in Delegate.EnumerateInvocationList(handlers))
        {
            try
            {
                handler(sender, timing);
            }
            catch (Exception)
            {
                /* Timing observers do not own native rendering. */
            }
        }
    }

    /// <summary>Marks the moment from which the next frame is waited for: an idle loop's attachment or a hidden tick.</summary>
    /// <param name="timestamp">Stopwatch timestamp of the attachment or of the composition tick that drew nothing.</param>
    /// <remarks>A request replaces an earlier one that never presented: an inactive viewport demands no frame.</remarks>
    internal void Request(long timestamp)
    {
        _request = timestamp;
    }

    /// <summary>Takes the waiting input as a frame begins, before the renderer samples camera and animation.</summary>
    /// <param name="frameStart">Stopwatch timestamp at which the callback began, the frame's start.</param>
    /// <remarks>
    ///     An input taken by a frame that did not present stays here for the next frame that does, and a newer input
    ///     keeps waiting in the statistics meanwhile, so the input that waited longest is the one reported.
    /// </remarks>
    internal void Begin(long frameStart)
    {
        if (_input == 0)
        {
            _input = statistics.TakeInput(frameStart);
        }
    }

    /// <summary>Captures a presented frame and the renderer's diagnostics before any observer can draw again.</summary>
    /// <param name="generation">The session generation that presented.</param>
    /// <param name="reasons">Why the frame ran.</param>
    /// <param name="frameStart">Stopwatch timestamp at which the callback began.</param>
    /// <param name="presented">Stopwatch timestamp at which the renderer returned from its present.</param>
    /// <param name="renderer">The viewport's renderer, which may report present, fence and draw figures.</param>
    /// <returns>The frame awaiting its callback time, carrying the input taken by <see cref="Begin" />.</returns>
    internal NativeViewportFrameTiming Presented(long generation, NativeViewportFrameReasons reasons, long frameStart,
        long presented, INativeViewportRenderer? renderer)
    {
        var diagnostics = renderer as INativeViewportFrameDiagnostics;
        var frame = new NativeViewportFrameTiming(generation, reasons, _request, _input, frameStart, presented,
            double.NaN, statistics.ToMilliseconds(presented - frameStart),
            diagnostics?.LastPresentMilliseconds ?? double.NaN,
            diagnostics?.LastFenceWaitMilliseconds ?? double.NaN,
            diagnostics?.LastDrawCount ?? -1);
        _request = 0;
        _input = 0;
        return frame;
    }

    /// <summary>Completes a presented frame after the callback's notifications ran, and records it.</summary>
    /// <param name="frame">The frame returned by <see cref="Presented" />.</param>
    /// <param name="completed">Stopwatch timestamp after the frame and state notifications.</param>
    /// <returns>The recorded frame with its interval and input latency.</returns>
    internal NativeViewportFrameTiming Complete(in NativeViewportFrameTiming frame, long completed)
    {
        return statistics.Record(frame with
        {
            CallbackMilliseconds = statistics.ToMilliseconds(completed - frame.FrameStartTimestamp)
        });
    }
}
