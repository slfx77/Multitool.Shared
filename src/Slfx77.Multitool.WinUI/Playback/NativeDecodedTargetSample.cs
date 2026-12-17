namespace Slfx77.Multitool.WinUI.Playback;

/// <summary>Retains target timing until the corresponding native sample deferral has completed.</summary>
/// <param name="Video">Whether the sample belongs to the selected video track.</param>
/// <param name="Timestamp">Elapsed sample position, or null for real end of stream.</param>
/// <param name="Duration">The sample's actual duration, or null for real end of stream.</param>
internal readonly record struct NativeDecodedTargetSample(bool Video, TimeSpan? Timestamp, TimeSpan? Duration);
