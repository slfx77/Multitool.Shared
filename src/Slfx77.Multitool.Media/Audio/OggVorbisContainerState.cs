// SPDX-License-Identifier: 0BSD

using System.Buffers.Binary;

namespace Slfx77.Multitool.Media.Audio;

/// <summary>Shares exact page, packet-prefix and timeline admission between borrowed-span and forward readers.</summary>
internal ref struct OggVorbisContainerState
{
    private readonly Span<byte> _packetPrefix;
    private uint _serial;
    private uint _sequence;
    private long _packetCount;
    private long _packetLength;
    private int _sampleRate;
    private int _channels;
    private long _granule;
    private bool _hasPage;
    private bool _continued;

    /// <summary>Begins one logical stream with caller-owned thirty-byte packet-prefix scratch.</summary>
    /// <param name="packetPrefix">Scratch retained only for this synchronous inspection.</param>
    internal OggVorbisContainerState(Span<byte> packetPrefix)
    {
        _packetPrefix = packetPrefix;
        _granule = -1;
    }

    /// <summary>Gets whether the last admitted page declared the end of the logical stream.</summary>
    internal bool Ended { get; private set; }

    /// <summary>Checks fixed page fields before a transport reads the lacing table or page body.</summary>
    /// <param name="header">At least the complete twenty-seven-byte fixed header.</param>
    /// <returns>Whether capture, version, flags, serial and sequence match this logical stream.</returns>
    internal readonly bool HasSupportedHeader(scoped ReadOnlySpan<byte> header)
    {
        if (Ended || header.Length < 27 || !header.StartsWith("OggS"u8) || header[4] != 0 ||
            (header[5] & 0xf8) != 0)
        {
            return false;
        }

        var flags = header[5];
        if ((flags & 1) != 0 != _continued || (flags & 2) != 0 != !_hasPage)
        {
            return false;
        }

        return (!_hasPage || BinaryPrimitives.ReadUInt32LittleEndian(header[14..]) == _serial) &&
               BinaryPrimitives.ReadUInt32LittleEndian(header[18..]) == _sequence;
    }

    /// <summary>Calculates the complete bounded page extent after its lacing table is available.</summary>
    /// <param name="headerAndLacing">The complete fixed header and its declared lacing bytes.</param>
    /// <returns>The exact page size, or zero when the header or lacing table is incomplete.</returns>
    internal static int PageSize(scoped ReadOnlySpan<byte> headerAndLacing)
    {
        if (headerAndLacing.Length < 27 || headerAndLacing.Length < 27 + headerAndLacing[26])
        {
            return 0;
        }

        var size = 27 + headerAndLacing[26];
        for (var index = 27; index < 27 + headerAndLacing[26]; index++)
        {
            size += headerAndLacing[index];
        }

        return size;
    }

    /// <summary>Admits one complete page through the common checksum, packet and granule state machine.</summary>
    /// <param name="page">Exactly one page, including every payload byte used by its checksum.</param>
    /// <param name="cancellationToken">Cancels before and after checksum work and between lacing entries.</param>
    /// <returns>False for unsupported framing, packet identity, timeline or incomplete page data.</returns>
    internal bool TryReadPage(scoped ReadOnlySpan<byte> page, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!HasSupportedHeader(page) || PageSize(page) != page.Length ||
            OggVorbisContainerReader.ComputePageChecksum(page) != BinaryPrimitives.ReadUInt32LittleEndian(page[22..]))
        {
            return false;
        }

        cancellationToken.ThrowIfCancellationRequested();
        _serial = BinaryPrimitives.ReadUInt32LittleEndian(page[14..]);
        _sequence = unchecked(_sequence + 1);
        _hasPage = true;
        return ReadPackets(page, cancellationToken) && ReadGranule(page);
    }

    /// <summary>Tracks packet boundaries while retaining only each packet's first thirty bytes.</summary>
    /// <param name="page">The complete checksum-validated page.</param>
    /// <param name="cancellationToken">Cancels each lacing-table entry.</param>
    /// <returns>Whether the first three completed packets retain their required identity fields.</returns>
    private bool ReadPackets(scoped ReadOnlySpan<byte> page, CancellationToken cancellationToken)
    {
        var payloadOffset = 27 + page[26];
        for (var index = 0; index < page[26]; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var length = page[27 + index];
            if (_packetLength < _packetPrefix.Length)
            {
                var copied = Math.Min(length, _packetPrefix.Length - (int)_packetLength);
                page.Slice(payloadOffset, copied).CopyTo(_packetPrefix[(int)_packetLength..]);
            }

            _packetLength += length;
            payloadOffset += length;
            _continued = length == 255;
            if (_continued)
            {
                continue;
            }

            if (_packetCount < 3 && !ReadHeaderPacket())
            {
                return false;
            }

            _packetCount++;
            _packetLength = 0;
        }

        return true;
    }

    /// <summary>Checks legacy Vorbis packet identity without decoding comments, setup or audio packets.</summary>
    /// <returns>Whether the completed header packet satisfies the original structural admission.</returns>
    private bool ReadHeaderPacket()
    {
        if (_packetLength < 7 || _packetPrefix[0] != _packetCount * 2 + 1 ||
            !_packetPrefix.Slice(1, 6).SequenceEqual("vorbis"u8))
        {
            return false;
        }

        if (_packetCount != 0)
        {
            return true;
        }

        if (_packetLength != 30 || BinaryPrimitives.ReadUInt32LittleEndian(_packetPrefix[7..]) != 0 ||
            _packetPrefix[29] != 1)
        {
            return false;
        }

        _channels = _packetPrefix[11];
        _sampleRate = BinaryPrimitives.ReadInt32LittleEndian(_packetPrefix[12..]);
        var small = _packetPrefix[28] & 15;
        var large = _packetPrefix[28] >> 4;
        return _channels is >= 1 and <= 8 && _sampleRate is >= 1 and <= 384000 &&
               small >= 6 && large >= small && large <= 13;
    }

    /// <summary>Retains nondecreasing nonnegative granules and the exact original EOS conditions.</summary>
    /// <param name="page">The complete page whose packet boundaries have been admitted.</param>
    /// <returns>Whether its granule and end flag remain supported.</returns>
    private bool ReadGranule(scoped ReadOnlySpan<byte> page)
    {
        var granule = BinaryPrimitives.ReadInt64LittleEndian(page[6..]);
        if (granule < -1 || (granule >= 0 && granule < _granule))
        {
            return false;
        }

        if (granule >= 0)
        {
            _granule = granule;
        }

        Ended = (page[5] & 4) != 0;
        return !Ended || (!_continued && granule >= 0);
    }

    /// <summary>Returns metadata only after the transport has independently established exact EOF.</summary>
    /// <param name="encodedBytes">The complete consumed carrier extent, including any replayed prefix.</param>
    /// <returns>The declared final positive timeline with at least four complete packets, or null.</returns>
    internal readonly OggVorbisContainerInfo? Complete(long encodedBytes)
    {
        return Ended && _packetCount > 3 && _granule > 0
            ? new OggVorbisContainerInfo(_sampleRate, _channels, _granule, encodedBytes)
            : null;
    }
}
