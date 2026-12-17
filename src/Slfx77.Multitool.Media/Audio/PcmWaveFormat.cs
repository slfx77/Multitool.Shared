namespace Slfx77.Multitool.Media.Audio;

/// <summary>Literal fields of an integer-PCM WAVE format, preserved without sample conversion or inferred packing.</summary>
/// <param name="Channels">The source's unsigned channel-count field.</param>
/// <param name="SampleRate">The source's unsigned sample-rate field.</param>
/// <param name="ByteRate">The original byte-rate field, retained independently of frame alignment.</param>
/// <param name="BlockAlign">Bytes in one complete source frame, including any declared padding.</param>
/// <param name="BitsPerSample">The original sample-width field.</param>
/// <remarks>
///     Source adapters establish codec support. This value preserves header fields; it does not decode
///     samples, infer channel layout, or silently rewrite inconsistent source metadata.
/// </remarks>
public readonly record struct PcmWaveFormat(
    ushort Channels,
    uint SampleRate,
    uint ByteRate,
    ushort BlockAlign,
    ushort BitsPerSample);
