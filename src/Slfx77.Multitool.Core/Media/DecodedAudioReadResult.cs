namespace Slfx77.Multitool.Core.Media;

/// <summary>Identifies complete PCM frames written into the caller's buffer.</summary>
/// <param name="StartFrame">Nonnegative integer frame position within the selected audio track.</param>
/// <param name="FrameCount">Complete interleaved frames written; zero denotes end of stream.</param>
/// <param name="Timestamp">First frame's timestamp on the common media timeline.</param>
public readonly record struct DecodedAudioReadResult(long StartFrame, int FrameCount, TimeSpan Timestamp);
