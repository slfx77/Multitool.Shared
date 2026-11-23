namespace Slfx77.Multitool.Core.Media;

/// <summary>Immutable browse metadata obtained by inspecting an admitted media file.</summary>
/// <remarks>
///     Track counts describe the inspected file, not support for arbitrary files with the same extension.
///     Unknown duration and dimensions remain null. This value owns no decoder, source or playback session.
/// </remarks>
public sealed record MediaFileMetadata
{
    /// <summary>Records duration, track counts and optional video dimensions without retaining native resources.</summary>
    /// <param name="duration">Nonnegative presentation duration, or null when unknown.</param>
    /// <param name="audioTrackCount">Number of discovered audio tracks, including zero for silent video.</param>
    /// <param name="videoTrackCount">Number of discovered video tracks.</param>
    /// <param name="videoWidth">
    ///     Positive native natural width or decoded canvas width in pixels, paired with height, or null
    ///     when unknown.
    /// </param>
    /// <param name="videoHeight">
    ///     Positive native natural height or decoded canvas height in pixels, paired with width, or null
    ///     when unknown.
    /// </param>
    /// <exception cref="ArgumentException">Counts, duration or the paired video dimensions are invalid.</exception>
    public MediaFileMetadata(TimeSpan? duration, int audioTrackCount, int videoTrackCount,
        int? videoWidth = null, int? videoHeight = null)
    {
        if (duration < TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(duration));
        }

        ArgumentOutOfRangeException.ThrowIfNegative(audioTrackCount);
        ArgumentOutOfRangeException.ThrowIfNegative(videoTrackCount);
        if (videoWidth.HasValue != videoHeight.HasValue || videoWidth <= 0 || videoHeight <= 0 ||
            (videoTrackCount == 0 && videoWidth.HasValue))
        {
            throw new ArgumentException("Video dimensions must be positive, paired, and belong to a video track.",
                nameof(videoWidth));
        }

        Duration = duration;
        AudioTrackCount = audioTrackCount;
        VideoTrackCount = videoTrackCount;
        VideoWidth = videoWidth;
        VideoHeight = videoHeight;
    }

    /// <summary>Gets the presentation duration, or null when unknown.</summary>
    public TimeSpan? Duration { get; }

    /// <summary>Gets the discovered audio track count.</summary>
    public int AudioTrackCount { get; }

    /// <summary>Gets the discovered video track count.</summary>
    public int VideoTrackCount { get; }

    /// <summary>Gets the video width in pixels, not an aspect-ratio numerator, or null when unknown.</summary>
    public int? VideoWidth { get; }

    /// <summary>Gets the video height in pixels, not an aspect-ratio denominator, or null when unknown.</summary>
    public int? VideoHeight { get; }
}
