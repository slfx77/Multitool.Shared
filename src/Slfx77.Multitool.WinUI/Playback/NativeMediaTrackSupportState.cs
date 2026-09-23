namespace Slfx77.Multitool.WinUI.Playback;

/// <summary>Snapshots one native track's reported decoder status and original opening failure.</summary>
/// <param name="DecoderStatus">The numeric Windows MediaDecoderStatus; unknown future values remain unclassified.</param>
/// <param name="OpenError">An original per-track opening error, or null before any failure.</param>
internal readonly record struct NativeMediaTrackSupportState(int DecoderStatus, Exception? OpenError);
