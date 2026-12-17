namespace Slfx77.Multitool.WinUI.Playback;

/// <summary>
///     Snapshots one native track's reported decoder status, original opening failure and explicit profile
///     constraint.
/// </summary>
/// <param name="DecoderStatus">The numeric Windows MediaDecoderStatus; unknown future values remain unclassified.</param>
/// <param name="OpenError">An original per-track opening error, or null before any failure.</param>
/// <param name="UnsupportedProfileReason">A separately established Windows profile refusal, or null when none is known.</param>
internal readonly record struct NativeMediaTrackSupportState(
    int DecoderStatus,
    Exception? OpenError,
    string? UnsupportedProfileReason = null);
