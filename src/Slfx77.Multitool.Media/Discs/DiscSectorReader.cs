using Microsoft.Win32.SafeHandles;

namespace Slfx77.Multitool.Media.Discs;

/// <summary>Reads 2048-byte payloads from cooked or raw CD sectors without sharing a file cursor.</summary>
/// <remarks>The archive source owns the borrowed file handle and must remain open while sectors are read.</remarks>
internal sealed class DiscSectorReader
{
    /// <summary>The number of filesystem bytes carried by either supported sector layout.</summary>
    private const int UserDataSize = 2048;

    /// <summary>The physical size of a raw CD sector, including its header and correction bytes.</summary>
    private const int RawSectorSize = 2352;

    /// <summary>The borrowed handle used for cursor-independent reads.</summary>
    private readonly SafeFileHandle _handle;

    /// <summary>The detected physical sector size.</summary>
    private readonly int _sectorSize;

    /// <summary>Validates the sector layout and borrows the readable image without taking ownership.</summary>
    /// <param name="stream">The readable image, retained by the surrounding source.</param>
    /// <param name="sectorSize">The detected physical layout: 2048 or 2352 bytes.</param>
    /// <exception cref="InvalidDataException">The image has a partial final sector.</exception>
    internal DiscSectorReader(FileStream stream, int sectorSize)
    {
        ArgumentNullException.ThrowIfNull(stream);
        if (!stream.CanRead || !stream.CanSeek)
        {
            throw new ArgumentException("A disc image requires a readable, seekable file.", nameof(stream));
        }

        if (sectorSize is not (UserDataSize or RawSectorSize))
        {
            throw new ArgumentOutOfRangeException(nameof(sectorSize), sectorSize, "Unsupported CD sector size.");
        }

        if (stream.Length % sectorSize != 0)
        {
            throw new InvalidDataException("The disc image ends with an incomplete sector.");
        }

        _handle = stream.SafeFileHandle;
        _sectorSize = sectorSize;
        SectorCount = stream.Length / sectorSize;
    }

    /// <summary>Gets the complete physical sector count captured when the image was opened.</summary>
    internal long SectorCount { get; }

    /// <summary>Fills the first 2048 destination bytes with one sector's user data, checking cancellation before I/O.</summary>
    /// <param name="lba">The zero-based physical sector address.</param>
    /// <param name="destination">A buffer holding at least 2048 bytes; any extra bytes are left unchanged.</param>
    /// <param name="token">Cancellation before each positional read.</param>
    /// <exception cref="InvalidDataException">The sector address is outside the image.</exception>
    /// <exception cref="EndOfStreamException">The retained image was truncated.</exception>
    internal void Read(long lba, Span<byte> destination, CancellationToken token = default)
    {
        token.ThrowIfCancellationRequested();
        if (destination.Length < UserDataSize)
        {
            throw new ArgumentException("A sector destination must hold at least 2048 bytes.", nameof(destination));
        }

        if (lba < 0 || lba >= SectorCount)
        {
            throw new InvalidDataException($"Sector {lba} lies outside the {SectorCount}-sector disc image.");
        }

        var offset = lba * _sectorSize;
        if (_sectorSize == UserDataSize)
        {
            ReadExactly(destination[..UserDataSize], offset, token);
            return;
        }

        Span<byte> sector = stackalloc byte[RawSectorSize];
        ReadExactly(sector, offset, token);
        // Mode 2 has an eight-byte subheader following the common sync and header bytes.
        var payloadOffset = sector[15] == 2 ? 24 : 16;
        sector.Slice(payloadOffset, UserDataSize).CopyTo(destination);
    }

    /// <summary>Completes a bounded positional read or reports truncation without changing the borrowed file cursor.</summary>
    private void ReadExactly(Span<byte> destination, long offset, CancellationToken token)
    {
        while (!destination.IsEmpty)
        {
            token.ThrowIfCancellationRequested();
            var read = RandomAccess.Read(_handle, destination, offset);
            if (read == 0)
            {
                throw new EndOfStreamException("The disc image ended before a complete sector could be read.");
            }

            destination = destination[read..];
            offset += read;
        }
    }
}
