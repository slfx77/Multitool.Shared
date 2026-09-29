namespace Slfx77.Multitool.Core.Playback;

/// <summary>Exposes one backend's playback without introducing platform or presentation dependencies.</summary>
/// <remarks>
///     The source owner creates and disposes sessions. Controls only borrow them. Implementations publish immutable
///     snapshots, honor cancellation before changing playback, and report only commands the active source supports.
///     Commands run on the caller's context; native adapters may require their owning dispatcher thread.
/// </remarks>
public interface IPlaybackSession
{
    /// <summary>The latest immutable source observation.</summary>
    PlaybackSnapshot Snapshot { get; }

    /// <summary>Raised after publishing a new snapshot; subscribers must marshal presentation work as necessary.</summary>
    event EventHandler? Changed;

    /// <summary>Starts or resumes this source; cancellation must be checked before changing its state.</summary>
    ValueTask PlayAsync(CancellationToken cancellationToken = default);

    /// <summary>Pauses this source at its current position.</summary>
    ValueTask PauseAsync(CancellationToken cancellationToken = default);

    /// <summary>Stops playback using the backend's documented reset behavior.</summary>
    ValueTask StopAsync(CancellationToken cancellationToken = default);

    /// <summary>Seeks to an absolute source time without changing the play/pause state.</summary>
    ValueTask SeekAsync(TimeSpan position, CancellationToken cancellationToken = default);

    /// <summary>Sets linear volume in the inclusive range zero through one.</summary>
    ValueTask SetVolumeAsync(double volume, CancellationToken cancellationToken = default);
}
