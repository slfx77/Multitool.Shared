// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Media.Audio;

/// <summary>Inspects complete single-stream Ogg/Vorbis containers without decoding or buffering their whole payload.</summary>
/// <remarks>
///     Requires version-zero pages, exact checksums, one serial, consecutive sequence numbers from zero,
///     matching continuation flags, first-page-only BOS, a complete EOS and exact EOF. The identification packet is
///     checked; comment and setup packets retain only their original minimum-length/type/signature checks. Audio
///     packet bodies remain opaque. Chained or multiplexed streams and trailing bytes remain unsupported.
/// </remarks>
public static class OggVorbisContainerReader
{
    private const int HeaderBytes = 27;
    private const int MaximumPageBytes = HeaderBytes + 255 + 255 * 255;

    /// <summary>Inspects borrowed bytes through the same page and packet validator as forward input.</summary>
    /// <param name="data">The complete stable encoded carrier, borrowed without copying.</param>
    /// <param name="maximumBytes">The inclusive nonnegative carrier byte limit.</param>
    /// <param name="cancellationToken">Cancels page, checksum and packet inspection.</param>
    /// <returns>Declared stream metadata, or null for malformed, unsupported or oversized content.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The byte limit is negative.</exception>
    /// <exception cref="OperationCanceledException">The original request is canceled.</exception>
    public static OggVorbisContainerInfo? Read(ReadOnlySpan<byte> data, long maximumBytes = long.MaxValue,
        CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(maximumBytes);
        cancellationToken.ThrowIfCancellationRequested();
        if (data.Length > maximumBytes)
        {
            return null;
        }

        Span<byte> packetPrefix = stackalloc byte[30];
        var state = new OggVorbisContainerState(packetPrefix);
        var offset = 0;
        while (offset < data.Length)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var remaining = data[offset..];
            if (!state.HasSupportedHeader(remaining))
            {
                return null;
            }

            var pageSize = OggVorbisContainerState.PageSize(remaining);
            if (pageSize == 0 || pageSize > remaining.Length ||
                !state.TryReadPage(remaining[..pageSize], cancellationToken))
            {
                return null;
            }

            offset += pageSize;
        }

        cancellationToken.ThrowIfCancellationRequested();
        return state.Complete(data.Length);
    }

    /// <summary>Consumes an encoded carrier from the current cursor using one fixed maximum-page buffer.</summary>
    /// <param name="source">The borrowed readable cursor at its Ogg header; it is never closed or repositioned.</param>
    /// <param name="maximumBytes">The inclusive nonnegative carrier byte limit.</param>
    /// <param name="cancellationToken">Cancels bounded reads and page inspection.</param>
    /// <returns>Declared metadata after exact EOF, or null for malformed, unsupported or oversized content.</returns>
    /// <exception cref="ArgumentNullException">The source is null.</exception>
    /// <exception cref="ArgumentException">The source is unreadable.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The byte limit is negative.</exception>
    /// <exception cref="InvalidDataException">The source returns an invalid read count.</exception>
    /// <exception cref="IOException">Original source I/O fails.</exception>
    /// <exception cref="OperationCanceledException">The original request is canceled.</exception>
    /// <remarks>
    ///     Never queries Length or Position and never seeks. Invalid content may stop early; successful
    ///     admission consumes through EOF. At most maximumBytes plus one actual byte is read to distinguish an exact
    ///     limit from overflow. The caller retains cursor restoration, serialization and source ownership.
    /// </remarks>
    public static OggVorbisContainerInfo? Read(Stream source, long maximumBytes = long.MaxValue,
        CancellationToken cancellationToken = default)
    {
        return Read(source, ReadOnlySpan<byte>.Empty, maximumBytes, cancellationToken);
    }

    /// <summary>Replays an already-read header prefix once, then inspects the same borrowed forward cursor.</summary>
    /// <param name="source">The readable cursor immediately after the supplied prefix, retained by its caller.</param>
    /// <param name="alreadyReadPrefix">Zero through twenty-seven original header bytes, borrowed until return.</param>
    /// <param name="maximumBytes">The inclusive nonnegative carrier byte limit, including the supplied prefix.</param>
    /// <param name="cancellationToken">Cancels bounded reads, checksum work and packet inspection.</param>
    /// <returns>Declared metadata after exact EOF, or null for malformed, unsupported or oversized content.</returns>
    /// <exception cref="ArgumentNullException">The source is null.</exception>
    /// <exception cref="ArgumentException">The source is unreadable or the prefix exceeds twenty-seven bytes.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The byte limit is negative.</exception>
    /// <exception cref="InvalidDataException">The source returns an invalid read count.</exception>
    /// <exception cref="IOException">Original source I/O fails.</exception>
    /// <exception cref="OperationCanceledException">The original request is canceled.</exception>
    /// <remarks>
    ///     No encoded snapshot, replay stream or complete packet allocation is created. Storage is one
    ///     65,307-byte page buffer plus thirty bytes of packet-prefix scratch and scalar state. Already-read bytes
    ///     count once toward the limit; remaining input reads require at most maximumBytes minus prefix length plus
    ///     one actual byte. No Length/Position query, seeking, restoration or source disposal is performed.
    /// </remarks>
    public static OggVorbisContainerInfo? Read(Stream source, ReadOnlySpan<byte> alreadyReadPrefix,
        long maximumBytes = long.MaxValue, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentOutOfRangeException.ThrowIfNegative(maximumBytes);
        if (!source.CanRead)
        {
            throw new ArgumentException("Ogg input must be readable.", nameof(source));
        }

        if (alreadyReadPrefix.Length > HeaderBytes)
        {
            throw new ArgumentException("The supplied Ogg prefix must not exceed twenty-seven bytes.",
                nameof(alreadyReadPrefix));
        }

        cancellationToken.ThrowIfCancellationRequested();
        if (alreadyReadPrefix.Length > maximumBytes)
        {
            return null;
        }

        var page = new byte[MaximumPageBytes];
        alreadyReadPrefix.CopyTo(page);
        Span<byte> packetPrefix = stackalloc byte[30];
        var state = new OggVorbisContainerState(packetPrefix);
        long total = alreadyReadPrefix.Length;
        var prefixed = alreadyReadPrefix.Length;
        while (true)
        {
            var pageSize = ReadPage(source, page, prefixed, state, ref total, maximumBytes, cancellationToken);
            prefixed = 0;
            if (pageSize == 0)
            {
                return state.Complete(total);
            }

            if (pageSize < 0 || !state.TryReadPage(page.AsSpan(0, pageSize), cancellationToken))
            {
                return null;
            }

            if (state.Ended)
            {
                return ReadChecked(source, page.AsSpan(0, 1), cancellationToken) == 0 ? state.Complete(total) : null;
            }
        }
    }

    /// <summary>Computes the original non-reflected Ogg page checksum with checksum-field bytes treated as zero.</summary>
    /// <param name="page">Borrowed page bytes; positions twenty-two through twenty-five are logically zeroed.</param>
    /// <returns>The polynomial-0x04C11DB7 checksum with zero initial state and no final XOR.</returns>
    /// <remarks>The bytes are never changed. Computing a checksum alone does not validate page framing.</remarks>
    public static uint ComputePageChecksum(ReadOnlySpan<byte> page)
    {
        uint crc = 0;
        for (var index = 0; index < page.Length; index++)
        {
            crc ^= (uint)(index is >= 22 and < 26 ? 0 : page[index]) << 24;
            for (var bit = 0; bit < 8; bit++)
            {
                crc = (crc & 0x80000000) != 0 ? (crc << 1) ^ 0x04c11db7 : crc << 1;
            }
        }

        return crc;
    }

    /// <summary>Fills one bounded page after the shared state admits its fixed header.</summary>
    /// <param name="source">The same borrowed forward cursor.</param>
    /// <param name="page">The single maximum-page buffer, reused for every page.</param>
    /// <param name="prefilled">The first page's already-copied and counted header prefix, or zero.</param>
    /// <param name="state">The current logical stream state, borrowed only for fixed-header validation.</param>
    /// <param name="total">The logical carrier extent consumed so far.</param>
    /// <param name="maximumBytes">The inclusive carrier byte limit.</param>
    /// <param name="cancellationToken">Cancels each bounded source read.</param>
    /// <returns>The complete page size, zero for clean EOF, or minus one for unsupported, truncated or oversized data.</returns>
    private static int ReadPage(Stream source, Span<byte> page, int prefilled, OggVorbisContainerState state,
        ref long total, long maximumBytes, CancellationToken cancellationToken)
    {
        var headerRead = ReadHeader(source, page[..HeaderBytes], prefilled, ref total, maximumBytes, cancellationToken);
        if (headerRead <= 0)
        {
            return headerRead;
        }

        if (!state.HasSupportedHeader(page[..HeaderBytes]))
        {
            return -1;
        }

        var headerSize = HeaderBytes + page[26];
        if (!ReadRequired(source, page.Slice(HeaderBytes, page[26]), ref total, maximumBytes, cancellationToken))
        {
            return -1;
        }

        var pageSize = OggVorbisContainerState.PageSize(page[..headerSize]);
        return ReadRequired(source, page.Slice(headerSize, pageSize - headerSize), ref total,
            maximumBytes, cancellationToken)
            ? pageSize
            : -1;
    }

    /// <summary>Fills one fixed header while distinguishing clean EOF from truncation or an exceeded limit.</summary>
    /// <param name="source">The same borrowed forward cursor.</param>
    /// <param name="header">The fixed twenty-seven-byte destination, possibly prefixed only on the first page.</param>
    /// <param name="prefilled">The actual prefix bytes already copied and counted toward the total.</param>
    /// <param name="total">The complete logical byte count, never advanced beyond the limit.</param>
    /// <param name="maximumBytes">The inclusive carrier limit.</param>
    /// <param name="cancellationToken">Cancels each bounded source read.</param>
    /// <returns>Twenty-seven for completion, zero for clean EOF, or minus one for truncation or overflow.</returns>
    private static int ReadHeader(Stream source, Span<byte> header, int prefilled, ref long total,
        long maximumBytes, CancellationToken cancellationToken)
    {
        var filled = prefilled;
        while (filled < header.Length)
        {
            var remaining = maximumBytes - total;
            if (remaining == 0)
            {
                return filled == 0 && ReadChecked(source, header[..1], cancellationToken) == 0 ? 0 : -1;
            }

            var requested = (int)Math.Min(header.Length - filled, remaining);
            var read = ReadChecked(source, header.Slice(filled, requested), cancellationToken);
            if (read == 0)
            {
                return filled == 0 ? 0 : -1;
            }

            filled += read;
            total += read;
        }

        return header.Length;
    }

    /// <summary>Fills an admitted lacing or payload extent without reading beyond the configured limit.</summary>
    /// <param name="source">The same borrowed forward cursor.</param>
    /// <param name="destination">The bounded page-buffer region to fill.</param>
    /// <param name="total">Logical carrier bytes consumed, including the replayed prefix.</param>
    /// <param name="maximumBytes">The inclusive carrier limit.</param>
    /// <param name="cancellationToken">Cancels each partial read and the empty-range boundary.</param>
    /// <returns>False for a truncated or oversized required extent; original source failures propagate.</returns>
    private static bool ReadRequired(Stream source, Span<byte> destination, ref long total, long maximumBytes,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (destination.Length > maximumBytes - total)
        {
            return false;
        }

        while (!destination.IsEmpty)
        {
            var read = ReadChecked(source, destination, cancellationToken);
            if (read == 0)
            {
                return false;
            }

            total += read;
            destination = destination[read..];
        }

        return true;
    }

    /// <summary>Preserves original I/O failures while validating read counts and observing cancellation after EOF.</summary>
    /// <param name="source">The caller-owned readable cursor.</param>
    /// <param name="destination">The nonempty, bounded destination.</param>
    /// <param name="cancellationToken">The unchanged request token.</param>
    /// <returns>The original count, including zero only after a post-read cancellation check.</returns>
    /// <exception cref="InvalidDataException">The source reports a count outside the requested extent.</exception>
    private static int ReadChecked(Stream source, Span<byte> destination, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var read = source.Read(destination);
        if ((uint)read > (uint)destination.Length)
        {
            throw new InvalidDataException("The Ogg source returned an invalid read count.");
        }

        cancellationToken.ThrowIfCancellationRequested();
        return read;
    }
}
