namespace Slfx77.Multitool.Media.Audio;

/// <summary>One literal RIFF sampler forward loop for exact PCM16 output.</summary>
/// <param name="StartSampleFrame">First frame included in the loop.</param>
/// <param name="EndSampleFrameInclusive">Last frame included in the loop, unlike a half-open decoded range.</param>
/// <param name="PlayCount">Literal repeat count; zero denotes an infinite loop.</param>
/// <remarks>The writer validates bounds against the supplied PCM frames; this value does not expand or play a loop.</remarks>
public readonly record struct Pcm16WaveLoop(uint StartSampleFrame, uint EndSampleFrameInclusive, uint PlayCount);
