using Slfx77.Multitool.Core.Media;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>Exposes decoder calls and caller-owned pixel reuse without opening media or native resources.</summary>
internal sealed class VideoPosterTestSource : IVideoSource
{
    private readonly Func<CancellationToken, VideoFrame?> _read;
    private readonly Action? _release;

    /// <summary>Creates a source whose reads and caller-controlled release can change its borrowed pixels.</summary>
    /// <param name="read">Returns one synthetic frame or end of stream.</param>
    /// <param name="release">Optionally invalidates borrowed storage when the caller disposes the source.</param>
    public VideoPosterTestSource(Func<CancellationToken, VideoFrame?> read, Action? release = null)
    {
        _read = read;
        _release = release;
    }

    /// <summary>Gets the number of decoder reads.</summary>
    public int ReadCount { get; private set; }

    /// <summary>Gets the number of requested seeks.</summary>
    public int SeekCount { get; private set; }

    /// <summary>Gets the number of source disposal calls.</summary>
    public int DisposeCount { get; private set; }

    /// <summary>Gets the exact cancellation token passed to the most recent read.</summary>
    public CancellationToken LastReadToken { get; private set; }

    /// <summary>Allows seeking so a zero seek count proves that the poster helper leaves positioning to its caller.</summary>
    public bool CanSeek => true;

    /// <summary>Provides a known duration without requiring the helper to consult it.</summary>
    public TimeSpan? Duration => TimeSpan.FromMinutes(1);

    /// <summary>Records one read and returns the callback's borrowed frame without adding cancellation behavior.</summary>
    /// <param name="cancellationToken">The token forwarded by the poster helper.</param>
    /// <returns>The callback's frame or end of stream.</returns>
    public ValueTask<VideoFrame?> ReadAsync(CancellationToken cancellationToken = default)
    {
        ReadCount++;
        LastReadToken = cancellationToken;
        return ValueTask.FromResult(_read(cancellationToken));
    }

    /// <summary>Records unexpected positioning requests without changing the supplied frame.</summary>
    /// <param name="position">The requested presentation position.</param>
    /// <param name="cancellationToken">The token supplied by the caller.</param>
    /// <returns>A completed seek operation.</returns>
    public ValueTask SeekAsync(TimeSpan position, CancellationToken cancellationToken = default)
    {
        SeekCount++;
        return ValueTask.CompletedTask;
    }

    /// <summary>Records source retirement and invokes the caller's optional borrowed-memory invalidation.</summary>
    /// <returns>A completed release operation.</returns>
    public ValueTask DisposeAsync()
    {
        DisposeCount++;
        _release?.Invoke();
        return ValueTask.CompletedTask;
    }

    /// <summary>Places an image at a nonzero presentation time so tests do not rely on timestamp zero.</summary>
    /// <param name="image">The synthetic borrowed image.</param>
    /// <returns>A frame whose pixels belong to the test decoder.</returns>
    public static VideoFrame Frame(DecodedImage image)
    {
        return new VideoFrame(image, TimeSpan.FromSeconds(17), TimeSpan.FromMilliseconds(40));
    }
}
