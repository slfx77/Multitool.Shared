namespace Slfx77.Multitool.Core.Playback;

/// <summary>The observable state of one playback source, independent of its native backend.</summary>
public enum PlaybackState
{
    /// <summary>No playback source is attached.</summary>
    Empty,

    /// <summary>The source is stopped at its backend-defined reset position.</summary>
    Stopped,

    /// <summary>The source clock is advancing.</summary>
    Playing,

    /// <summary>The source retains its position while paused.</summary>
    Paused,

    /// <summary>The source is opening or waiting for media data.</summary>
    Buffering,

    /// <summary>The source reached its end.</summary>
    Ended,

    /// <summary>The source reported an unrecoverable playback failure.</summary>
    Failed
}
