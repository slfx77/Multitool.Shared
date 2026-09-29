namespace Slfx77.Multitool.Core.Playback;

/// <summary>Commands implemented by the current source and backend; unavailable commands stay hidden.</summary>
[Flags]
public enum PlaybackCapabilities
{
    /// <summary>No commands are implemented for the current state.</summary>
    None = 0,

    /// <summary>The source supports starting or resuming playback.</summary>
    Play = 1,

    /// <summary>The source supports pausing without resetting its position.</summary>
    Pause = 2,

    /// <summary>The source supports its documented stop and reset behavior.</summary>
    Stop = 4,

    /// <summary>The source supports an absolute seek on its known timeline.</summary>
    Seek = 8,

    /// <summary>The backend supports per-player linear volume.</summary>
    Volume = 16
}
