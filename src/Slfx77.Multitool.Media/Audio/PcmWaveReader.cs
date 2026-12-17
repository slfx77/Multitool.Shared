using System.Buffers.Binary;
using Slfx77.Multitool.Core.Media;

namespace Slfx77.Multitool.Media.Audio;

/// <summary>Inspects standard RIFF/WAVE metadata without reading sample bodies or allocating by source length.</summary>
/// <remarks>
///     Supports PCM tag 1 with 8, 16, 24 or 32 bits and IEEE-float tag 3 with 32 or 64 bits, in one to 32 channels.
///     The fmt chunk is 16 bytes, or 18 bytes with zero extension size. A fact chunk is optional, must contain
///     at least its four-byte frame count and must agree with data. Extra fact bytes and unknown chunks are skipped.
///     Extensible, compressed, RF64 and big-endian containers require separate adapters. RIFF padding is required
///     inside the declared extent; bytes following that extent belong to the caller. Use exclusive stream access
///     during inspection. Header validity and duration do not establish that sample contents decode successfully.
///     Container framing follows
///     <see href="https://learn.microsoft.com/en-us/windows/win32/xaudio2/resource-interchange-file-format--riff-">
///         Microsoft's
///         RIFF documentation
///     </see>
///     .
/// </remarks>
public static class PcmWaveReader
{
    /// <summary>The maximum number of chunks inspected, bounding work on streams with many empty chunks.</summary>
    public const int MaximumChunks = 65_536;

    /// <summary>Inspects the RIFF/WAVE container at the current position and restores that position on completion.</summary>
    /// <param name="stream">A borrowed readable, seekable stream; this method never disposes it.</param>
    /// <param name="cancellationToken">Cancels metadata reads and between bounded chunk inspections.</param>
    /// <returns>Validated sample metadata with an absolute data offset.</returns>
    /// <exception cref="ArgumentException">The stream cannot read or seek.</exception>
    /// <exception cref="InvalidDataException">
    ///     Container bounds, required chunks, frame metadata or the chunk limit are
    ///     invalid.
    /// </exception>
    /// <exception cref="NotSupportedException">The container or sample representation is outside the documented subset.</exception>
    /// <exception cref="OperationCanceledException">Inspection was canceled.</exception>
    /// <remarks>Uses one 18-byte buffer. External seek, length, read and cursor-restoration failures propagate.</remarks>
    public static async ValueTask<PcmWaveInfo> ReadAsync(Stream stream, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(stream);
        if (!stream.CanRead || !stream.CanSeek)
        {
            throw new ArgumentException("WAVE inspection requires a readable, seekable stream.", nameof(stream));
        }

        cancellationToken.ThrowIfCancellationRequested();
        var start = stream.Position;
        try
        {
            return await ReadContainerAsync(stream, start, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            stream.Position = start;
        }
    }

    /// <summary>Inspects a container and opens its data through the existing bounded PCM sample decoder.</summary>
    /// <param name="stream">The readable, seekable stream positioned at its RIFF header.</param>
    /// <param name="leaveOpen">Whether the caller retains disposal ownership after successful opening.</param>
    /// <param name="cancellationToken">Cancels inspection and the final ownership-transfer boundary.</param>
    /// <returns>A sequential decoder positioned at the first sample, limited to the declared data range.</returns>
    /// <exception cref="ArgumentException">The stream cannot read or seek.</exception>
    /// <exception cref="InvalidDataException">The RIFF/WAVE metadata is malformed or exceeds the inspection limit.</exception>
    /// <exception cref="NotSupportedException">The container or encoding is outside the supported subset.</exception>
    /// <exception cref="OperationCanceledException">Opening was canceled before ownership transfer.</exception>
    /// <remarks>
    ///     The caller owns the stream until this method succeeds. On failure its position is restored;
    ///     it is never disposed here. After success the decoder owns it unless leaveOpen is true.
    /// </remarks>
    public static async ValueTask<IAudioSource> OpenAsync(Stream stream, bool leaveOpen = false,
        CancellationToken cancellationToken = default)
    {
        var info = await ReadAsync(stream, cancellationToken).ConfigureAwait(false);
        var start = stream.Position;
        try
        {
            stream.Position = info.DataOffset;
            cancellationToken.ThrowIfCancellationRequested();
            return new PcmStreamAudioSource(stream, info.SampleRate, info.Channels,
                info.Encoding, info.DataLength, leaveOpen);
        }
        catch
        {
            stream.Position = start;
            throw;
        }
    }

    /// <summary>Scans bounded chunk headers, retaining only the metadata needed by the existing PCM decoder.</summary>
    /// <param name="stream">The exclusively borrowed readable and seekable input.</param>
    /// <param name="start">The absolute RIFF header offset.</param>
    /// <param name="token">Cancels reads and each chunk boundary.</param>
    /// <returns>The validated data range and frame-derived duration.</returns>
    /// <exception cref="InvalidDataException">A required header, extent, frame count or rate is inconsistent.</exception>
    /// <exception cref="NotSupportedException">A recognized container or encoding requires another adapter.</exception>
    private static async ValueTask<PcmWaveInfo> ReadContainerAsync(Stream stream, long start, CancellationToken token)
    {
        var length = stream.Length;
        if (start < 0 || start > length || length - start < 12)
        {
            throw new InvalidDataException("The WAVE container header is truncated.");
        }

        var header = new byte[18];
        await ReadHeaderAsync(stream, header.AsMemory(0, 12), token).ConfigureAwait(false);
        var container = BinaryPrimitives.ReadUInt32LittleEndian(header);
        if (container is 0x34364652 or 0x34365742 or 0x58464952) // RF64, BW64, RIFX
        {
            throw new NotSupportedException("Extended-size and big-endian WAVE containers are not supported.");
        }

        if (container != 0x46464952 || BinaryPrimitives.ReadUInt32LittleEndian(header.AsSpan(8)) != 0x45564157)
        {
            throw new InvalidDataException("The stream does not contain a RIFF/WAVE header at its current position.");
        }

        var riffBytes = BinaryPrimitives.ReadUInt32LittleEndian(header.AsSpan(4));
        if (riffBytes < 4 || riffBytes > length - start - 8)
        {
            throw new InvalidDataException("The declared RIFF extent exceeds the available container.");
        }

        var end = start + 8 + riffBytes;
        var hasFormat = false;
        var hasData = false;
        uint? factFrames = null;
        var sampleRate = 0;
        var channels = 0;
        var frameBytes = 0;
        var encoding = PcmSampleEncoding.Unsigned8;
        long dataOffset = 0;
        long dataLength = 0;
        var chunks = 0;
        while (stream.Position < end)
        {
            token.ThrowIfCancellationRequested();
            if (++chunks > MaximumChunks)
            {
                throw new InvalidDataException("The WAVE container exceeds the metadata chunk limit.");
            }

            if (end - stream.Position < 8)
            {
                throw new InvalidDataException("The RIFF extent ends inside a chunk header.");
            }

            await ReadHeaderAsync(stream, header.AsMemory(0, 8), token).ConfigureAwait(false);
            var kind = BinaryPrimitives.ReadUInt32LittleEndian(header);
            var count = BinaryPrimitives.ReadUInt32LittleEndian(header.AsSpan(4));
            var body = stream.Position;
            var paddedCount = (long)count + (count & 1);
            if (paddedCount > end - body)
            {
                throw new InvalidDataException("A WAVE chunk or its padding exceeds the RIFF extent.");
            }

            var next = body + paddedCount;
            switch (kind)
            {
                case 0x20746D66: // fmt
                    if (hasFormat)
                    {
                        throw new InvalidDataException("The WAVE container repeats its fmt chunk.");
                    }

                    if (count < 16 || count == 17)
                    {
                        throw new InvalidDataException("The WAVE fmt chunk is truncated.");
                    }

                    await ReadHeaderAsync(stream, header.AsMemory(0, 16), token).ConfigureAwait(false);
                    encoding = ReadEncoding(BinaryPrimitives.ReadUInt16LittleEndian(header),
                        BinaryPrimitives.ReadUInt16LittleEndian(header.AsSpan(14)));
                    if (count > 18)
                    {
                        throw new NotSupportedException("Extended PCM format chunks require a separate WAVE adapter.");
                    }

                    if (count == 18)
                    {
                        await ReadHeaderAsync(stream, header.AsMemory(16, 2), token).ConfigureAwait(false);
                        if (BinaryPrimitives.ReadUInt16LittleEndian(header.AsSpan(16)) != 0)
                        {
                            throw new InvalidDataException("The WAVE fmt extension length exceeds its chunk.");
                        }
                    }

                    channels = BinaryPrimitives.ReadUInt16LittleEndian(header.AsSpan(2));
                    var rate = BinaryPrimitives.ReadUInt32LittleEndian(header.AsSpan(4));
                    if (channels is < 1 or > 32 || rate is 0 or > int.MaxValue)
                    {
                        throw new InvalidDataException(
                            "The WAVE sample rate or channel count is outside the supported range.");
                    }

                    sampleRate = (int)rate;
                    frameBytes = channels * (BinaryPrimitives.ReadUInt16LittleEndian(header.AsSpan(14)) / 8);
                    if (BinaryPrimitives.ReadUInt16LittleEndian(header.AsSpan(12)) != frameBytes ||
                        BinaryPrimitives.ReadUInt32LittleEndian(header.AsSpan(8)) != (long)sampleRate * frameBytes)
                    {
                        throw new InvalidDataException(
                            "The WAVE block alignment or byte rate disagrees with its sample format.");
                    }

                    hasFormat = true;
                    break;
                case 0x61746164: // data
                    if (hasData)
                    {
                        throw new InvalidDataException("The WAVE container repeats its data chunk.");
                    }

                    dataOffset = body;
                    dataLength = count;
                    hasData = true;
                    break;
                case 0x74636166: // fact
                    if (factFrames.HasValue)
                    {
                        throw new InvalidDataException("The WAVE container repeats its fact chunk.");
                    }

                    if (count < 4)
                    {
                        throw new InvalidDataException("The WAVE fact frame count is truncated.");
                    }

                    await ReadHeaderAsync(stream, header.AsMemory(0, 4), token).ConfigureAwait(false);
                    factFrames = BinaryPrimitives.ReadUInt32LittleEndian(header);
                    break;
            }

            token.ThrowIfCancellationRequested();
            stream.Position = next;
        }

        token.ThrowIfCancellationRequested();
        if (stream.Length < end)
        {
            throw new InvalidDataException("The WAVE stream shrank during metadata inspection.");
        }

        if (!hasFormat || !hasData)
        {
            throw new InvalidDataException("The WAVE container requires one fmt and one data chunk.");
        }

        if (dataLength % frameBytes != 0)
        {
            throw new InvalidDataException("The WAVE data ends inside an interleaved frame.");
        }

        var frames = dataLength / frameBytes;
        if (factFrames is { } declaredFrames && declaredFrames != frames)
        {
            throw new InvalidDataException("The WAVE fact frame count disagrees with its PCM data.");
        }

        return new PcmWaveInfo(sampleRate, channels, encoding, dataOffset, dataLength, frames);
    }

    /// <summary>Maps only complete standard PCM and IEEE-float sample containers to the existing decoder.</summary>
    /// <param name="tag">The WAVE format tag.</param>
    /// <param name="bits">The declared bits in one sample container.</param>
    /// <returns>The exact supported interleaved sample encoding.</returns>
    /// <exception cref="NotSupportedException">The format or sample width requires another decoder or interpretation.</exception>
    private static PcmSampleEncoding ReadEncoding(ushort tag, ushort bits)
    {
        return (tag, bits) switch
        {
            (1, 8) => PcmSampleEncoding.Unsigned8,
            (1, 16) => PcmSampleEncoding.Signed16LittleEndian,
            (1, 24) => PcmSampleEncoding.Signed24LittleEndian,
            (1, 32) => PcmSampleEncoding.Signed32LittleEndian,
            (3, 32) => PcmSampleEncoding.Float32LittleEndian,
            (3, 64) => PcmSampleEncoding.Float64LittleEndian,
            _ => throw new NotSupportedException(
                "The WAVE sample encoding is not standard supported PCM or IEEE float.")
        };
    }

    /// <summary>Reads one fixed-size metadata header and classifies premature EOF as malformed container data.</summary>
    /// <param name="stream">The borrowed input positioned at a bounded metadata region.</param>
    /// <param name="header">At most 16 bytes from the retained 18-byte buffer.</param>
    /// <param name="token">Cancels the underlying asynchronous read.</param>
    /// <returns>Completion after every header byte is available.</returns>
    /// <exception cref="InvalidDataException">The stream ends before the declared metadata bytes.</exception>
    private static async ValueTask ReadHeaderAsync(Stream stream, Memory<byte> header, CancellationToken token)
    {
        try
        {
            await stream.ReadExactlyAsync(header, token).ConfigureAwait(false);
        }
        catch (EndOfStreamException error)
        {
            throw new InvalidDataException("The WAVE metadata is truncated.", error);
        }
    }
}
