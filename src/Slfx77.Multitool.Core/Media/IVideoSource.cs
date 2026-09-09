namespace Slfx77.Multitool.Core.Media;

/// <summary>Provides bounded-memory video decoding with explicit seeking capabilities.</summary>
public interface IVideoSource : IAsyncDisposable
{
    /// <summary>Whether this decoder supports seeking.</summary>
    bool CanSeek { get; }

    /// <summary>The known duration, or null when it is unavailable.</summary>
    TimeSpan? Duration { get; }

    /// <summary>Reads the next presentation frame.</summary>
    /// <param name="cancellationToken">Cancels decoding.</param>
    /// <returns>The frame, or null at end of stream.</returns>
    ValueTask<VideoFrame?> ReadAsync(CancellationToken cancellationToken = default);

    /// <summary>Seeks to the requested presentation time when supported.</summary>
    /// <param name="position">The nonnegative requested time.</param>
    /// <param name="cancellationToken">Cancels seeking.</param>
    /// <returns>Completion of the seek.</returns>
    ValueTask SeekAsync(TimeSpan position, CancellationToken cancellationToken = default);
}
