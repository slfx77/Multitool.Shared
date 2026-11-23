namespace Slfx77.Multitool.WinUI.Playback;

/// <summary>Decides when a decoded bridge may answer a native sample request with end-of-stream.</summary>
/// <remarks>
///     The native pipeline pulls several samples ahead of its presentation clock and ends or loops the
///     presentation as soon as the source reports its end, without presenting the samples it still holds.
///     Measured on 2026-09-22 with a fifteen-frame clip: the last four to six frames were never shown and a loop
///     restarted every 700 to 750 ms of a 1,065 ms clip. Holding the end until the clock has passed the last
///     published sample keeps every frame on screen. The decision is pure so it can be tested without a player.
/// </remarks>
internal static class NativeEndOfStreamGate
{
    /// <summary>Real time allowed beyond the remaining presentation before the end is published regardless.</summary>
    internal static readonly TimeSpan Slack = TimeSpan.FromMilliseconds(250);

    /// <summary>The longest a running clock is ever held, so a clock that never reaches the tail cannot stall the pipeline.</summary>
    internal static readonly TimeSpan MaximumHold = TimeSpan.FromSeconds(5);

    /// <summary>
    ///     The running-clock hold budget for a tail that ends at <paramref name="lastEnd" /> when the clock reads
    ///     <paramref name="clock" />.
    /// </summary>
    /// <param name="lastEnd">The end of the last sample handed to the pipeline, on its timeline.</param>
    /// <param name="clock">The presentation clock at the first observation.</param>
    /// <returns>The remaining presentation plus <see cref="Slack" />, capped at <see cref="MaximumHold" />.</returns>
    internal static TimeSpan HoldBudget(TimeSpan lastEnd, TimeSpan clock)
    {
        var remaining = lastEnd - clock;
        if (remaining < TimeSpan.Zero)
        {
            remaining = TimeSpan.Zero;
        }

        var budget = remaining + Slack;
        return budget > MaximumHold ? MaximumHold : budget;
    }

    /// <summary>Whether the end may be published now.</summary>
    /// <param name="lastEnd">The end of the last published sample, or null when nothing was published on that track.</param>
    /// <param name="clock">The presentation clock, or null when no clock is attached or it could not be read.</param>
    /// <param name="running">Whether the presentation clock is advancing.</param>
    /// <param name="heldWhileRunning">How long the end has been held while the clock was running.</param>
    /// <param name="budget">The hold budget from <see cref="HoldBudget" />.</param>
    /// <returns>True to publish; false to keep the native request deferred.</returns>
    /// <remarks>A paused clock holds without limit: cancellation retires the request on seek, stop and shutdown.</remarks>
    internal static bool MayPublish(TimeSpan? lastEnd, TimeSpan? clock, bool running, TimeSpan heldWhileRunning,
        TimeSpan budget)
    {
        if (lastEnd is not { } end || clock is not { } now)
        {
            return true;
        }

        if (now >= end)
        {
            return true;
        }

        if (!running)
        {
            return false;
        }

        return heldWhileRunning >= budget;
    }
}
