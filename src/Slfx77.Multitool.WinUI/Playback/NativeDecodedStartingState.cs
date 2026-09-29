namespace Slfx77.Multitool.WinUI.Playback;

/// <summary>Identifies one native seek and whether every selected track has supplied its target sample or established gap.</summary>
/// <param name="Version">Monotonic source request identity.</param>
/// <param name="RequestedPosition">Native elapsed position requested before decoder alignment.</param>
/// <param name="ActualPosition">Aligned native elapsed position, or null while decoding seeks.</param>
/// <param name="IsReady">
///     Whether every selected track completed a native deferral at or beyond the target, or reached real
///     end of stream.
/// </param>
internal sealed record NativeDecodedStartingState(
    long Version,
    TimeSpan RequestedPosition,
    TimeSpan? ActualPosition,
    bool IsReady);
