// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Media.Audio;

/// <summary>Describes the declared timeline of one structurally admitted Ogg/Vorbis logical stream.</summary>
/// <remarks>Container admission does not establish codec availability, setup-packet validity or decoded fidelity.</remarks>
public sealed class OggVorbisContainerInfo
{
    /// <summary>Retains the identification fields, final positive granule and complete encoded extent.</summary>
    /// <param name="sampleRate">The positive identification-packet sample rate.</param>
    /// <param name="channels">The identification-packet channel count, from one through eight.</param>
    /// <param name="sampleFrames">The final positive granule, without decoding or subtracting codec delay.</param>
    /// <param name="encodedBytes">The complete byte count through EOS and verified EOF, including any supplied prefix.</param>
    internal OggVorbisContainerInfo(int sampleRate, int channels, long sampleFrames, long encodedBytes)
    {
        SampleRate = sampleRate;
        Channels = channels;
        SampleFrames = sampleFrames;
        EncodedBytes = encodedBytes;
    }

    /// <summary>Gets the identification-packet sample rate without resampling.</summary>
    public int SampleRate { get; }

    /// <summary>Gets the identification-packet channel count without inferring speaker labels.</summary>
    public int Channels { get; }

    /// <summary>Gets the final positive granule without claiming decoded sample correspondence.</summary>
    public long SampleFrames { get; }

    /// <summary>Gets the complete encoded byte count, including any already-read prefix.</summary>
    public long EncodedBytes { get; }

    /// <summary>Gets the declared granule duration without interpreting setup packets or codec delay.</summary>
    public double DurationSeconds => SampleFrames / (double)SampleRate;
}
