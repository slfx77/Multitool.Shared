// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.WinUI.Rendering;

/// <summary>The timing of one presented native viewport frame, measured on the viewport's UI thread.</summary>
/// <param name="Generation">The viewport session generation the frame presented.</param>
/// <param name="Reasons">Why the frame ran.</param>
/// <param name="RequestTimestamp">
///     Stopwatch timestamp of the request that woke an idle render loop for this frame, or of the last composition
///     tick while the viewport was hidden; zero when frames were requested without a break since the previous
///     presented frame.
/// </param>
/// <param name="InputTimestamp">
///     Stopwatch timestamp of the recorded input this frame took when it began: the first one recorded after an
///     earlier frame took its input; zero when no input waited for it.
/// </param>
/// <param name="FrameStartTimestamp">
///     Stopwatch timestamp at which the frame callback began, before the renderer sampled camera and animation.
/// </param>
/// <param name="PresentTimestamp">Stopwatch timestamp at which the renderer returned from its successful present.</param>
/// <param name="CallbackMilliseconds">
///     The frame callback from its start through the viewport's frame and state notifications, excluding
///     frame-timing observers; NaN until the viewport completes the frame.
/// </param>
/// <param name="RenderMilliseconds">
///     The renderer's whole frame: update, record, submission, frame-slot wait and the present call.
/// </param>
/// <param name="PresentMilliseconds">
///     The native present call alone, or NaN when the renderer does not report it. Diagnostic only.
/// </param>
/// <param name="FenceWaitMilliseconds">
///     The renderer's wait for a free frame slot, or NaN when the renderer does not report it. Diagnostic only.
/// </param>
/// <param name="DrawCount">The draws the renderer submitted, or -1 when it does not count them.</param>
public readonly record struct NativeViewportFrameTiming(
    long Generation,
    NativeViewportFrameReasons Reasons,
    long RequestTimestamp,
    long InputTimestamp,
    long FrameStartTimestamp,
    long PresentTimestamp,
    double CallbackMilliseconds,
    double RenderMilliseconds,
    double PresentMilliseconds,
    double FenceWaitMilliseconds,
    int DrawCount)
{
    /// <summary>Gets the frame's 1-based position among every frame its statistics recorded, or zero before recording.</summary>
    public long Index { get; init; }

    /// <summary>Gets how long this frame was waited for, in milliseconds, or NaN before recording.</summary>
    /// <remarks>
    ///     Measured from the previous presented frame while frames were requested without a break (the
    ///     present-to-present interval), otherwise from <see cref="RequestTimestamp" />, so an idle static scene that
    ///     draws nothing is not a stall.
    /// </remarks>
    public double IntervalMilliseconds { get; init; } = double.NaN;

    /// <summary>
    ///     Gets the time from <see cref="InputTimestamp" /> to this frame's present, in milliseconds, or NaN when no
    ///     input was waiting for it.
    /// </summary>
    public double InputLatencyMilliseconds { get; init; } = double.NaN;

    /// <summary>
    ///     Gets the renderer's CPU work outside the frame-slot wait and the present call, in milliseconds, or NaN unless
    ///     the renderer reports both of them.
    /// </summary>
    public double UpdateAndRecordMilliseconds => double.IsNaN(PresentMilliseconds) || double.IsNaN(FenceWaitMilliseconds)
        ? double.NaN
        : Math.Max(0, RenderMilliseconds - PresentMilliseconds - FenceWaitMilliseconds);
}
