namespace Slfx77.Multitool.Media.Audio;

/// <summary>Checked finite PCM splicing: a prefix through the first loop, followed by additional exact loop passes.</summary>
/// <remarks>
///     Loop bounds are half-open frame indices. Source offsets are relative to the borrowed payload's
///     incoming position, or the beginning of a supplied span. No sample data is read or allocated by this plan.
/// </remarks>
public sealed class PcmWaveLoopPlan
{
    /// <summary>Validates source ranges and both RIFF length fields before any output or sample-sized allocation.</summary>
    /// <param name="format">Original integer-PCM header fields; frame alignment must be positive.</param>
    /// <param name="dataOffset">Nonnegative payload-relative offset of the source sample data.</param>
    /// <param name="dataLength">Nonnegative source data bytes; a partial trailing frame is never included in a loop.</param>
    /// <param name="loopStartFrame">Inclusive first loop frame, counted from the source data start.</param>
    /// <param name="loopEndFrameExclusive">Exclusive final loop frame, within the complete source frames.</param>
    /// <param name="repeats">Additional passes beyond the first loop already present in the prefix.</param>
    /// <exception cref="ArgumentOutOfRangeException">
    ///     A range is negative, the loop is empty/outside complete source frames, or
    ///     alignment is zero.
    /// </exception>
    /// <exception cref="InvalidDataException">The output cannot fit RIFF's unsigned 32-bit size fields.</exception>
    /// <exception cref="OverflowException">Checked offset or output-size arithmetic exceeds Int64.</exception>
    public PcmWaveLoopPlan(PcmWaveFormat format, long dataOffset, long dataLength,
        long loopStartFrame, long loopEndFrameExclusive, int repeats)
    {
        ArgumentOutOfRangeException.ThrowIfZero(format.BlockAlign, nameof(format));
        ArgumentOutOfRangeException.ThrowIfNegative(dataOffset);
        ArgumentOutOfRangeException.ThrowIfNegative(dataLength);
        ArgumentOutOfRangeException.ThrowIfNegative(loopStartFrame);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(loopEndFrameExclusive, loopStartFrame);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(loopEndFrameExclusive, dataLength / format.BlockAlign);
        ArgumentOutOfRangeException.ThrowIfNegative(repeats);
        _ = checked(dataOffset + dataLength);
        Format = format;
        SourceDataOffset = dataOffset;
        SourceDataLength = dataLength;
        Repeats = repeats;
        LoopStartByteOffset = checked(loopStartFrame * format.BlockAlign);
        LoopEndByteOffset = checked(loopEndFrameExclusive * format.BlockAlign);
        AudioByteLength = checked(LoopEndByteOffset + repeats * (LoopEndByteOffset - LoopStartByteOffset));
        FileByteLength = checked(WaveExporter.PcmHeaderLength + AudioByteLength + (AudioByteLength & 1));
        if (AudioByteLength > uint.MaxValue || FileByteLength - 8 > uint.MaxValue)
        {
            throw new InvalidDataException("The rendered loop exceeds the RIFF unsigned 32-bit chunk size limit.");
        }
    }

    /// <summary>The original integer-PCM format fields, without inferred replacements.</summary>
    public PcmWaveFormat Format { get; }

    /// <summary>The sample-data offset relative to the input's incoming position.</summary>
    public long SourceDataOffset { get; }

    /// <summary>The complete captured source sample extent, including any unused tail.</summary>
    public long SourceDataLength { get; }

    /// <summary>The inclusive loop byte offset relative to the source sample data.</summary>
    public long LoopStartByteOffset { get; }

    /// <summary>The exclusive loop byte end relative to the source sample data.</summary>
    public long LoopEndByteOffset { get; }

    /// <summary>The number of extra loop passes following the prefix.</summary>
    public int Repeats { get; }

    /// <summary>The exact output data-chunk length, without the optional alignment byte.</summary>
    public long AudioByteLength { get; }

    /// <summary>The complete RIFF file length, including its header and optional zero alignment byte.</summary>
    public long FileByteLength { get; }
}
