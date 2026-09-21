namespace Slfx77.Multitool.WinUI.Playback;

/// <summary>Identifies one native seek and whether its aligned primary track has supplied its target sample.</summary>
/// <param name="Version">Monotonic source request identity.</param>
/// <param name="RequestedPosition">Native elapsed position requested before decoder alignment.</param>
/// <param name="ActualPosition">Aligned native elapsed position, or null while decoding seeks.</param>
/// <param name="IsReady">Whether the video track, or audio for audio-only input, completed the native deferral for its target sample or real end of stream.</param>
internal sealed record NativeDecodedStartingState(long Version, TimeSpan RequestedPosition,
    TimeSpan? ActualPosition, bool IsReady);
