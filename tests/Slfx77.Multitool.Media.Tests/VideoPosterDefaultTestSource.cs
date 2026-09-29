using Slfx77.Multitool.Core.Media;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>
///     Records default-poster positioning and reads while exposing borrowed pixels and controllable asynchronous
///     seeks.
/// </summary>
internal sealed class VideoPosterDefaultTestSource : IVideoSource
{
    /// <summary>Gets an optional seek implementation that can wait, fail or cancel deterministically.</summary>
    public Func<TimeSpan, CancellationToken, ValueTask>? OnSeek { get; init; }

    /// <summary>Gets the mutable storage borrowed by every returned frame.</summary>
    public byte[] Pixels { get; } = [1, 2, 3, 4, 5, 6, 7, 8];

    /// <summary>Gets the ordered decoder operations, including caller disposal.</summary>
    public List<string> Calls { get; } = [];

    /// <summary>Gets the number of read operations.</summary>
    public int ReadCount { get; private set; }

    /// <summary>Gets the number of seek operations.</summary>
    public int SeekCount { get; private set; }

    /// <summary>Gets the number of disposal operations.</summary>
    public int DisposeCount { get; private set; }

    /// <summary>Gets the last requested seek position.</summary>
    public TimeSpan LastSeekPosition { get; private set; }

    /// <summary>Gets the exact token supplied to the last seek.</summary>
    public CancellationToken LastSeekToken { get; private set; }

    /// <summary>Gets the exact token supplied to the last read.</summary>
    public CancellationToken LastReadToken { get; private set; }

    /// <summary>Gets the configured seeking capability.</summary>
    public bool CanSeek { get; init; } = true;

    /// <summary>Gets the configured duration, including unknown or invalid values for policy tests.</summary>
    public TimeSpan? Duration { get; init; } = TimeSpan.FromSeconds(20);

    /// <summary>Records one read and supplies a borrowed frame without independently observing cancellation.</summary>
    /// <param name="cancellationToken">The token forwarded by the poster operation.</param>
    /// <returns>A completed read containing the shared mutable pixel storage.</returns>
    public ValueTask<VideoFrame?> ReadAsync(CancellationToken cancellationToken = default)
    {
        Calls.Add("read");
        ReadCount++;
        LastReadToken = cancellationToken;
        return ValueTask.FromResult<VideoFrame?>(new VideoFrame(new DecodedImage(2, 1, Pixels),
            LastSeekPosition, TimeSpan.FromMilliseconds(40)));
    }

    /// <summary>Records positioning before invoking the optional controlled seek operation.</summary>
    /// <param name="position">The exact policy-selected timestamp.</param>
    /// <param name="cancellationToken">The token forwarded by the poster operation.</param>
    /// <returns>The controlled seek or synchronous completion.</returns>
    public ValueTask SeekAsync(TimeSpan position, CancellationToken cancellationToken = default)
    {
        Calls.Add("seek");
        SeekCount++;
        LastSeekPosition = position;
        LastSeekToken = cancellationToken;
        return OnSeek?.Invoke(position, cancellationToken) ?? ValueTask.CompletedTask;
    }

    /// <summary>Records caller-owned retirement and invalidates the decoder's borrowed pixels.</summary>
    /// <returns>Synchronous disposal completion.</returns>
    public ValueTask DisposeAsync()
    {
        Calls.Add("dispose");
        DisposeCount++;
        Array.Clear(Pixels);
        return ValueTask.CompletedTask;
    }
}
