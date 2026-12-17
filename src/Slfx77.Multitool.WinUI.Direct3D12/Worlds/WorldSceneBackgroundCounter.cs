// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Presentation;

namespace Slfx77.Multitool.WinUI.Direct3D12.Worlds;

/// <summary>The world presenter's screen background frame counter: when it starts, when it runs and what it counts.</summary>
/// <remarks>
///     <para>
///         The counter starts at the first shown source's <see cref="IScreenBackgroundSource.FirstFrame" /> and is never
///         reset while its presenter lives: not by a new presentation, a display recomposition or another source of the
///         same pane, as a game that never resets its frame counter keeps counting across worlds (RG.EXE's sky_frame).
///         It runs, one frame a tick at the shown source's <see cref="IScreenBackgroundSource.FramesPerSecond" />, only
///         while a source is shown, its scene has presented and the pane is active; a source at zero frames a second
///         never runs. A busy UI thread coalesces ticks, as a game that drops frames advances its counter less.
///     </para>
///     <para>Portable and timer-free: the presenter owns the timer and asks this counter whether it should run.</para>
/// </remarks>
internal sealed class WorldSceneBackgroundCounter
{
    private bool _active = true;
    private bool _ready;

    /// <summary>Gets the counter, or null before any source was shown.</summary>
    internal long? Frame { get; private set; }

    /// <summary>Gets the shown or presenting source, or null.</summary>
    internal IScreenBackgroundSource? Source { get; private set; }

    /// <summary>Gets the counter the shown scene draws at, or null without a source.</summary>
    internal long? ShownFrame => Source is null ? null : Frame;

    /// <summary>Gets whether the counter advances: a source that advances with time, a presented scene, an active pane.</summary>
    internal bool IsRunning => Source is { FramesPerSecond: > 0 } && _ready && _active;

    /// <summary>Gets the time between two ticks of the running counter.</summary>
    /// <exception cref="InvalidOperationException">The shown source does not advance with time, or none is shown.</exception>
    internal TimeSpan Interval => Source is { FramesPerSecond: > 0 } source
        ? ScreenBackgroundClock.Interval(source)
        : throw new InvalidOperationException("No shown screen background advances with time.");

    /// <summary>Adopts the source of a scene about to be shown; the counter keeps running from where it was.</summary>
    /// <param name="source">The scene document's source, or null for none.</param>
    /// <returns>The frame the scene opens at, or null without a source.</returns>
    /// <exception cref="ArgumentException">The source declares an invalid clock; nothing changes.</exception>
    internal long? Present(IScreenBackgroundSource? source)
    {
        if (source is not null)
        {
            ScreenBackgroundClock.Validate(source);
        }

        _ready = false;
        Source = source;
        if (source is null)
        {
            return null;
        }

        Frame ??= source.FirstFrame;
        return Frame;
    }

    /// <summary>Marks the shown scene presented; the counter may run from now on.</summary>
    internal void MarkReady()
    {
        _ready = Source is not null;
    }

    /// <summary>Forgets the shown source when its scene is cleared, replaced or failed; the count itself is kept.</summary>
    internal void Clear()
    {
        Source = null;
        _ready = false;
    }

    /// <summary>Publishes whether the presenter's pane is active.</summary>
    /// <param name="active">Whether the pane is shown.</param>
    internal void SetActive(bool active)
    {
        _active = active;
    }

    /// <summary>Advances the running counter by one frame.</summary>
    /// <returns>The new counter, or null when the counter is not running or has reached its largest value.</returns>
    internal long? Advance()
    {
        if (!IsRunning || Frame is not { } frame || frame == long.MaxValue)
        {
            return null;
        }

        Frame = frame + 1;
        return Frame;
    }
}
