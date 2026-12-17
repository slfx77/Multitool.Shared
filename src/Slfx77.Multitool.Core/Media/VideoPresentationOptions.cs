namespace Slfx77.Multitool.Core.Media;

/// <summary>Host preferences for presenting one decoded video session natively.</summary>
/// <param name="MaximumBufferedSamples">
///     Positive number of decoded video samples the native bridge may hold ahead of the
///     clock.
/// </param>
/// <param name="MaximumScaledFrameBytes">
///     Positive ceiling on one enlarged frame; the whole scale is lowered until the
///     frame fits.
/// </param>
/// <param name="Loop">Whether the player restarts the movie when it ends.</param>
public sealed record VideoPresentationOptions(
    int MaximumBufferedSamples = 2,
    long MaximumScaledFrameBytes = VideoPresentationOptions.DefaultMaximumScaledFrameBytes,
    bool Loop = false)
{
    /// <summary>The default ceiling on one enlarged frame: 16 MiB, at which a 640x480 canvas fits at 3x but not at 4x.</summary>
    public const long DefaultMaximumScaledFrameBytes = 16L * 1024 * 1024;

    /// <summary>Rejects options that could never admit a sample or never fit a frame.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The sample count or the frame ceiling is not positive.</exception>
    public void Validate()
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(MaximumBufferedSamples);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(MaximumScaledFrameBytes);
    }
}
