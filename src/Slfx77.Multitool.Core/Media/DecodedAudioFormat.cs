namespace Slfx77.Multitool.Core.Media;

/// <summary>Describes normalized PCM without inventing unknown channel labels.</summary>
/// <param name="SampleRate">Positive complete sample frames per second.</param>
/// <param name="Channels">Positive number of interleaved samples in each frame.</param>
/// <param name="ChannelLabels">Known channel labels in interleaving order, or null when unknown.</param>
public sealed record DecodedAudioFormat(int SampleRate, int Channels, IReadOnlyList<string>? ChannelLabels = null);
