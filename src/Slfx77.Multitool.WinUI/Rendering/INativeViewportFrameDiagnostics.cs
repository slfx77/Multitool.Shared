// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.WinUI.Rendering;

/// <summary>Optional diagnostics of the frame a renderer presented last, read by the viewport right after Render.</summary>
/// <remarks>
///     An <see cref="INativeViewportRenderer" /> implements this when it can report the values; the viewport copies
///     them into <see cref="NativeViewportFrameTiming" /> on its UI thread before any frame observer runs. Present and
///     fence-wait times are diagnostics only: a vsynced loop spends most of every frame waiting in one of them, so
///     neither measures frame rate or input latency. Use the present-to-present interval and input latency instead.
/// </remarks>
public interface INativeViewportFrameDiagnostics
{
    /// <summary>Gets the duration of the last successful native present call, in milliseconds.</summary>
    double LastPresentMilliseconds { get; }

    /// <summary>Gets the last frame's wait for its reused frame slot (the GPU fence), in milliseconds.</summary>
    double LastFenceWaitMilliseconds { get; }

    /// <summary>Gets the draws submitted for the last frame, or -1 when the renderer does not count them.</summary>
    int LastDrawCount { get; }
}
