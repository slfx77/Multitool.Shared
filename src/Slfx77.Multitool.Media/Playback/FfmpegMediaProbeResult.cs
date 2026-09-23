namespace Slfx77.Multitool.Media.Playback;

/// <summary>Owns an immutable snapshot of detected streams and separately reported container timing.</summary>
public sealed class FfmpegMediaProbeResult
{
    /// <summary>Copies the completed bounded parse so no caller retains mutable parser storage.</summary>
    /// <param name="tracks">Streams in their original probe order.</param>
    /// <param name="startTime">Container start seconds truncated toward zero to ticks, or null when unknown.</param>
    /// <param name="duration">Container duration floored to ticks, or null when unknown.</param>
    internal FfmpegMediaProbeResult(IEnumerable<FfmpegMediaProbeTrack> tracks, TimeSpan? startTime, TimeSpan? duration)
    {
        Tracks = Array.AsReadOnly(tracks.ToArray());
        StartTime = startTime;
        Duration = duration;
    }

    /// <summary>All reported streams, including non-audio/video streams needed to preserve absolute identities.</summary>
    public IReadOnlyList<FfmpegMediaProbeTrack> Tracks { get; }

    /// <summary>Container start seconds truncated toward zero to ticks, or null when unknown.</summary>
    public TimeSpan? StartTime { get; }

    /// <summary>Container duration floored to ticks, or null when unknown; individual tracks retain their own durations.</summary>
    public TimeSpan? Duration { get; }
}
