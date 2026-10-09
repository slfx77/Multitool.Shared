namespace Slfx77.Multitool.Media.Audio;

/// <summary>Retains literal fields and verified bounds of an admitted ordinary RIFF/WAVE container.</summary>
/// <remarks>Container admission does not establish codec availability, PCM packing or decoded sample fidelity.</remarks>
public sealed class WaveContainerInfo
{
    /// <summary>Retains the final format declaration and the first data extent without interpreting its codec.</summary>
    /// <param name="formatTag">The positive source format tag.</param>
    /// <param name="channels">The positive source channel-count field.</param>
    /// <param name="sampleRate">The positive signed source sample-rate field.</param>
    /// <param name="avgBytesPerSecond">The signed source average byte rate, which may be zero or negative.</param>
    /// <param name="blockAlign">The positive source block alignment.</param>
    /// <param name="bitsPerSample">The literal source sample-width field, including zero.</param>
    /// <param name="data">First-data offset relative to the RIFF origin, declared data bytes and actual total bytes.</param>
    internal WaveContainerInfo(ushort formatTag, ushort channels, int sampleRate, int avgBytesPerSecond,
        ushort blockAlign, ushort bitsPerSample, (long Offset, long Length, long Total) data)
    {
        FormatTag = formatTag;
        Channels = channels;
        SampleRate = sampleRate;
        AvgBytesPerSecond = avgBytesPerSecond;
        BlockAlign = blockAlign;
        BitsPerSample = bitsPerSample;
        DataOffset = data.Offset;
        DataLength = data.Length;
        TotalLength = data.Total;
    }

    /// <summary>Gets the literal positive format tag; compressed and extensible tags are not normalized.</summary>
    public ushort FormatTag { get; }

    /// <summary>Gets the declared channel count without inferring channel labels.</summary>
    public ushort Channels { get; }

    /// <summary>Gets the positive signed interpretation of the source sample-rate field.</summary>
    public int SampleRate { get; }

    /// <summary>Gets the original signed average-byte-rate field, including zero or negative values.</summary>
    public int AvgBytesPerSecond { get; }

    /// <summary>Gets the literal positive block alignment without inferring PCM frame packing.</summary>
    public ushort BlockAlign { get; }

    /// <summary>Gets the literal bit-width declaration, including zero for formats that permit it.</summary>
    public ushort BitsPerSample { get; }

    /// <summary>Gets the first sample byte's offset relative to the inspected RIFF header, not the underlying stream.</summary>
    public long DataOffset { get; }

    /// <summary>Gets the complete first-data payload's original declared byte length, excluding padding and suffix.</summary>
    public long DataLength { get; }

    /// <summary>Gets actual bytes from the inspected RIFF header through EOF, including every uninterpreted suffix byte.</summary>
    public long TotalLength { get; }
}
