using System.Buffers.Binary;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>
///     Builds independent ASF fixtures and reuses the existing sparse cursor's read, geometry and ownership
///     observations.
/// </summary>
internal sealed class AsfAudioContainerTestStream : Stream
{
    private static readonly byte[] HeaderGuid =
        [0x30, 0x26, 0xB2, 0x75, 0x8E, 0x66, 0xCF, 0x11, 0xA6, 0xD9, 0x00, 0xAA, 0x00, 0x62, 0xCE, 0x6C];

    private static readonly byte[] DataGuid =
        [0x36, 0x26, 0xB2, 0x75, 0x8E, 0x66, 0xCF, 0x11, 0xA6, 0xD9, 0x00, 0xAA, 0x00, 0x62, 0xCE, 0x6C];

    private static readonly byte[] FileGuid =
        [0xA1, 0xDC, 0xAB, 0x8C, 0x47, 0xA9, 0xCF, 0x11, 0x8E, 0xE4, 0x00, 0xC0, 0x0C, 0x20, 0x53, 0x65];

    private static readonly byte[] StreamGuid =
        [0x91, 0x07, 0xDC, 0xB7, 0xB7, 0xA9, 0xCF, 0x11, 0x8E, 0xE6, 0x00, 0xC0, 0x0C, 0x20, 0x53, 0x65];

    private static readonly byte[] AudioGuid =
        [0x40, 0x9E, 0x69, 0xF8, 0x4D, 0x5B, 0xCF, 0x11, 0xA8, 0xFD, 0x00, 0x80, 0x5F, 0x5C, 0x44, 0x2B];

    private static readonly byte[] VideoGuid =
        [0xC0, 0xEF, 0x19, 0xBC, 0x4D, 0x5B, 0xCF, 0x11, 0xA8, 0xFD, 0x00, 0x80, 0x5F, 0x5C, 0x44, 0x2B];

    /// <summary>Wraps small original fixture bytes without copying them.</summary>
    /// <param name="bytes">The caller-owned independent fixture.</param>
    /// <param name="seekable">Whether the cursor exposes seekable geometry.</param>
    /// <param name="fragment">The maximum successful read size.</param>
    /// <param name="actualEof">Optional true EOF preceding the reported length.</param>
    /// <param name="supportsLength">Whether Length is supported when seeking is available.</param>
    internal AsfAudioContainerTestStream(byte[] bytes, bool seekable = true, int fragment = int.MaxValue,
        long? actualEof = null, bool supportsLength = true)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(fragment);
        Observations = new WaveContainerReaderTestStream(bytes)
        {
            SupportsSeek = seekable, MaximumReadBytes = fragment, ActualEof = actualEof, SupportsLength = supportsLength
        };
    }

    /// <summary>Wraps only known sparse metadata and endpoint segments of a large logical source.</summary>
    /// <param name="length">The original reported complete length.</param>
    /// <param name="segments">Readable borrowed segments; unprovided sample and suffix reads fail.</param>
    internal AsfAudioContainerTestStream(long length, params (long Offset, byte[] Bytes)[] segments)
    {
        Observations = new WaveContainerReaderTestStream(length, segments);
    }

    /// <summary>Gets the existing generic observations and deliberately mutable fixture geometry.</summary>
    internal WaveContainerReaderTestStream Observations { get; }

    /// <summary>Gets whether input reading remains available.</summary>
    public override bool CanRead => Observations.CanRead;

    /// <summary>Gets the underlying fixture's seekable capability.</summary>
    public override bool CanSeek => Observations.CanSeek;

    /// <summary>Gets false because fixture bytes cannot be overwritten.</summary>
    public override bool CanWrite => false;

    /// <summary>Gets the observed reported input length.</summary>
    public override long Length => Observations.Length;

    /// <summary>Gets or sets the same observed fixture cursor.</summary>
    public override long Position
    {
        get => Observations.Position;
        set => Observations.Position = value;
    }

    /// <summary>Delegates bounded asynchronous reads and original cancellation to the existing test cursor.</summary>
    /// <param name="buffer">The caller's working slice.</param>
    /// <param name="cancellationToken">The original operation token.</param>
    /// <returns>The exact observed fragment or EOF result.</returns>
    public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
    {
        return Observations.ReadAsync(buffer, cancellationToken);
    }

    /// <summary>Retains the existing fixture's rejection of accidental synchronous reads.</summary>
    /// <param name="buffer">The unsupported destination.</param>
    /// <param name="offset">The unsupported destination origin.</param>
    /// <param name="count">The unsupported byte count.</param>
    /// <returns>Never returns a successful read.</returns>
    public override int Read(byte[] buffer, int offset, int count)
    {
        return Observations.Read(buffer, offset, count);
    }

    /// <summary>Delegates explicit positioning to the same observed source cursor.</summary>
    /// <param name="offset">The requested displacement.</param>
    /// <param name="origin">The requested origin.</param>
    /// <returns>The resulting observed cursor.</returns>
    public override long Seek(long offset, SeekOrigin origin)
    {
        return Observations.Seek(offset, origin);
    }

    /// <summary>Rejects flushing through the existing input-only cursor.</summary>
    public override void Flush()
    {
        Observations.Flush();
    }

    /// <summary>Rejects mutation of the borrowed fixture length.</summary>
    /// <param name="value">The unsupported size.</param>
    public override void SetLength(long value)
    {
        Observations.SetLength(value);
    }

    /// <summary>Rejects writes through the existing input-only cursor.</summary>
    /// <param name="buffer">The unsupported bytes.</param>
    /// <param name="offset">The unsupported source start.</param>
    /// <param name="count">The unsupported count.</param>
    public override void Write(byte[] buffer, int offset, int count)
    {
        Observations.Write(buffer, offset, count);
    }

    /// <summary>Releases this fixture-owned cursor without modifying its borrowed original bytes.</summary>
    /// <param name="disposing">Whether managed disposal is requested.</param>
    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            Observations.Dispose();
        }

        base.Dispose(disposing);
    }

    /// <summary>Builds an original header graph and a data object matching its last file identity and packet count.</summary>
    /// <param name="objects">Independent complete header subobjects, or the default file/audio declarations.</param>
    /// <param name="payloadBytes">Number of bounded opaque data-payload bytes.</param>
    /// <param name="suffix">Uninterpreted original bytes outside the data object.</param>
    /// <returns>A complete independently authored ASF byte sequence.</returns>
    internal static byte[] Build(byte[][]? objects = null, int payloadBytes = 4, byte[]? suffix = null)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(payloadBytes);
        var parts = objects ?? [FileProperties(), StreamProperties()];
        var headerSize = 30 + parts.Sum(static part => part.Length);
        var tail = suffix ?? [];
        var result = new byte[checked(headerSize + 50 + payloadBytes + tail.Length)];
        HeaderGuid.CopyTo(result, 0);
        BinaryPrimitives.WriteUInt64LittleEndian(result.AsSpan(16), (ulong)headerSize);
        BinaryPrimitives.WriteUInt32LittleEndian(result.AsSpan(24), (uint)parts.Length);
        result[28] = 1;
        result[29] = 2;
        var offset = 30;
        var fileId = new byte[16];
        ulong packets = 1;
        foreach (var part in parts)
        {
            part.CopyTo(result, offset);
            if (part.Length >= 104 && part.AsSpan(0, 16).SequenceEqual(FileGuid))
            {
                part.AsSpan(24, 16).CopyTo(fileId);
                packets = BinaryPrimitives.ReadUInt64LittleEndian(part.AsSpan(56));
            }

            offset += part.Length;
        }

        DataGuid.CopyTo(result, headerSize);
        BinaryPrimitives.WriteUInt64LittleEndian(result.AsSpan(headerSize + 16), (ulong)(50 + payloadBytes));
        fileId.CopyTo(result, headerSize + 24);
        BinaryPrimitives.WriteUInt64LittleEndian(result.AsSpan(headerSize + 40), packets);
        result[headerSize + 48] = 1;
        result[headerSize + 49] = 1;
        for (var index = 0; index < payloadBytes; index++)
        {
            result[headerSize + 50 + index] = unchecked((byte)(index * 7 + 130));
        }

        tail.CopyTo(result, headerSize + 50 + payloadBytes);
        return result;
    }

    /// <summary>Builds one original file-properties declaration with explicit packet count, timing and identity.</summary>
    /// <param name="packets">The literal packet-count declaration.</param>
    /// <param name="playTicks">Play duration in 100-nanosecond units.</param>
    /// <param name="prerollMilliseconds">The literal preroll.</param>
    /// <param name="identitySeed">The starting byte of the independently authored sixteen-byte identity.</param>
    /// <returns>The complete 104-byte file-properties object.</returns>
    internal static byte[] FileProperties(ulong packets = 1, ulong playTicks = 30_000_000,
        ulong prerollMilliseconds = 1_000, byte identitySeed = 1)
    {
        var result = new byte[104];
        FileGuid.CopyTo(result, 0);
        BinaryPrimitives.WriteUInt64LittleEndian(result.AsSpan(16), 104);
        for (var index = 0; index < 16; index++)
        {
            result[24 + index] = unchecked((byte)(identitySeed + index));
        }

        BinaryPrimitives.WriteUInt64LittleEndian(result.AsSpan(56), packets);
        BinaryPrimitives.WriteUInt64LittleEndian(result.AsSpan(64), playTicks);
        BinaryPrimitives.WriteUInt64LittleEndian(result.AsSpan(80), prerollMilliseconds);
        return result;
    }

    /// <summary>Builds an audio or video stream-properties object with the original permissive WAVEFORMATEX fields.</summary>
    /// <param name="audio">Whether the media-type GUID declares audio.</param>
    /// <param name="sampleRate">The literal unsigned sample-rate declaration.</param>
    /// <returns>The complete 96-byte stream-properties object.</returns>
    internal static byte[] StreamProperties(bool audio = true, uint sampleRate = 44_100)
    {
        var result = new byte[96];
        StreamGuid.CopyTo(result, 0);
        BinaryPrimitives.WriteUInt64LittleEndian(result.AsSpan(16), 96);
        (audio ? AudioGuid : VideoGuid).CopyTo(result, 24);
        BinaryPrimitives.WriteUInt32LittleEndian(result.AsSpan(64), 18);
        BinaryPrimitives.WriteUInt16LittleEndian(result.AsSpan(72), 1);
        BinaryPrimitives.WriteUInt16LittleEndian(result.AsSpan(78), 0x0161);
        BinaryPrimitives.WriteUInt16LittleEndian(result.AsSpan(80), 1);
        BinaryPrimitives.WriteUInt32LittleEndian(result.AsSpan(82), sampleRate);
        BinaryPrimitives.WriteUInt32LittleEndian(result.AsSpan(86), 8_000);
        BinaryPrimitives.WriteUInt16LittleEndian(result.AsSpan(90), 1);
        BinaryPrimitives.WriteUInt16LittleEndian(result.AsSpan(92), 16);
        return result;
    }

    /// <summary>Builds an unknown complete subobject with opaque bytes so graph traversal must respect its exact size.</summary>
    /// <param name="payloadBytes">The bounded opaque body size.</param>
    /// <returns>An independently authored unknown object.</returns>
    internal static byte[] UnknownObject(int payloadBytes)
    {
        var result = new byte[checked(24 + payloadBytes)];
        BinaryPrimitives.WriteUInt64LittleEndian(result.AsSpan(16), (ulong)result.Length);
        for (var index = 24; index < result.Length; index++)
        {
            result[index] = unchecked((byte)(index * 11 + 3));
        }

        return result;
    }

    /// <summary>Constructs named invalid ASF declarations by changing independent literal fixture fields.</summary>
    /// <param name="kind">The specific admission rule being violated.</param>
    /// <returns>The exact malformed or non-audio byte sequence.</returns>
    internal static byte[] Malformed(string kind)
    {
        var result = Build();
        const int stream = 134;
        const int data = 230;
        switch (kind)
        {
            case "header-guid": result[0] ^= 1; break;
            case "header-reserved": result[28] = 0; break;
            case "header-small": BinaryPrimitives.WriteUInt64LittleEndian(result.AsSpan(16), 29); break;
            case "header-large":
                BinaryPrimitives.WriteUInt64LittleEndian(result.AsSpan(16), (ulong)int.MaxValue + 1); break;
            case "count-zero": BinaryPrimitives.WriteUInt32LittleEndian(result.AsSpan(24), 0); break;
            case "count-underfill": BinaryPrimitives.WriteUInt32LittleEndian(result.AsSpan(24), 1); break;
            case "count-excess": BinaryPrimitives.WriteUInt32LittleEndian(result.AsSpan(24), uint.MaxValue); break;
            case "object-small": BinaryPrimitives.WriteUInt64LittleEndian(result.AsSpan(46), 23); break;
            case "object-large":
                BinaryPrimitives.WriteUInt64LittleEndian(result.AsSpan(46), (ulong)int.MaxValue + 1); break;
            case "object-overrun": BinaryPrimitives.WriteUInt64LittleEndian(result.AsSpan(46), 231); break;
            case "file-small": BinaryPrimitives.WriteUInt64LittleEndian(result.AsSpan(46), 103); break;
            case "missing-file": result[30] ^= 1; break;
            case "stream-small": BinaryPrimitives.WriteUInt64LittleEndian(result.AsSpan(stream + 16), 77); break;
            case "type-overrun": BinaryPrimitives.WriteUInt32LittleEndian(result.AsSpan(stream + 64), 100); break;
            case "error-overrun": BinaryPrimitives.WriteUInt32LittleEndian(result.AsSpan(stream + 68), 1); break;
            case "audio-type-small": BinaryPrimitives.WriteUInt32LittleEndian(result.AsSpan(stream + 64), 15); break;
            case "zero-tag": BinaryPrimitives.WriteUInt16LittleEndian(result.AsSpan(stream + 78), 0); break;
            case "zero-channels": BinaryPrimitives.WriteUInt16LittleEndian(result.AsSpan(stream + 80), 0); break;
            case "zero-rate": BinaryPrimitives.WriteUInt32LittleEndian(result.AsSpan(stream + 82), 0); break;
            case "zero-align": BinaryPrimitives.WriteUInt16LittleEndian(result.AsSpan(stream + 90), 0); break;
            case "zero-stream": BinaryPrimitives.WriteUInt16LittleEndian(result.AsSpan(stream + 72), 128); break;
            case "video-only": return Build([FileProperties(), StreamProperties(false)]);
            case "data-guid": result[data] ^= 1; break;
            case "data-small": BinaryPrimitives.WriteUInt64LittleEndian(result.AsSpan(data + 16), 49); break;
            case "data-truncated": BinaryPrimitives.WriteUInt64LittleEndian(result.AsSpan(data + 16), 55); break;
            case "data-impossible-extent":
                BinaryPrimitives.WriteUInt64LittleEndian(result.AsSpan(data + 16), long.MaxValue); break;
            case "declared-count-zero": BinaryPrimitives.WriteUInt64LittleEndian(result.AsSpan(86), 0); break;
            case "data-count": BinaryPrimitives.WriteUInt64LittleEndian(result.AsSpan(data + 40), 2); break;
            case "data-id": result[data + 24] ^= 1; break;
            case "data-reserved": result[data + 49] = 0; break;
            default: throw new ArgumentException("Unknown malformed ASF fixture.", nameof(kind));
        }

        return result;
    }
}
