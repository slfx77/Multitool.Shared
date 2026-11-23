using System.Buffers.Binary;

namespace Slfx77.Multitool.Media.Discs;

/// <summary>Owns a cooked or raw CD image and an immutable ISO9660 file catalog.</summary>
/// <remarks>
///     Entry streams borrow the image handle and must finish before this owner is disposed.
///     CUE resolution and output path policy belong to the caller. Raw Mode 1 payloads begin at +16;
///     Mode 2 payloads begin at +24. Only the first 2048 payload bytes of each sector are exposed.
/// </remarks>
public sealed class Iso9660Image : IDisposable
{
    /// <summary>The physical size of a raw CD sector.</summary>
    private const int RawSectorSize = 2352;

    /// <summary>The logical filesystem sector size and physical size of a cooked sector.</summary>
    private const int UserDataSize = 2048;

    /// <summary>The logical sector containing the primary volume descriptor.</summary>
    private const int PvdLba = 16;

    /// <summary>The cursor-independent sector reader borrowing the owned handle.</summary>
    private readonly DiscSectorReader _reader;

    /// <summary>The file owned until all borrowed payload streams have finished.</summary>
    private readonly FileStream _stream;

    /// <summary>Whether the image has released its handle.</summary>
    private bool _disposed;

    /// <summary>Accepts ownership after the primary descriptor and directory catalog are validated.</summary>
    private Iso9660Image(FileStream stream, DiscSectorReader reader, IReadOnlyList<Iso9660Entry> entries)
    {
        _stream = stream;
        _reader = reader;
        Entries = entries;
    }

    /// <summary>The twelve-byte sync marker identifying the beginning of a raw CD sector.</summary>
    private static ReadOnlySpan<byte> SyncPattern =>
        [0x00, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0x00];

    /// <summary>Gets the immutable catalog in authored directory order, retaining duplicate names and empty files.</summary>
    public IReadOnlyList<Iso9660Entry> Entries { get; }

    /// <summary>Closes the image after all borrowed entry streams have finished; repeated calls have no effect.</summary>
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _stream.Dispose();
    }

    /// <summary>Opens a cooked 2048-byte or raw 2352-byte image and scans its ISO9660 directory metadata.</summary>
    /// <param name="imagePath">The image file itself; callers resolve any track sheets before opening.</param>
    /// <param name="cancellationToken">Cancellation before opening and between metadata sectors and records.</param>
    /// <returns>An image owner that must outlive all streams returned by <see cref="OpenEntry" />.</returns>
    /// <exception cref="InvalidDataException">The layout, primary descriptor, or a directory record is invalid.</exception>
    /// <exception cref="IOException">The image cannot be opened or read completely.</exception>
    /// <exception cref="OperationCanceledException">The metadata scan is canceled.</exception>
    public static Iso9660Image Open(string imagePath, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var stream = File.OpenRead(imagePath);
        try
        {
            var sectorSize = DetectSectorSize(stream);
            if (sectorSize == 0)
            {
                throw new InvalidDataException($"'{imagePath}' is not a recognized CD image.");
            }

            var reader = new DiscSectorReader(stream, sectorSize);
            Span<byte> pvd = stackalloc byte[UserDataSize];
            reader.Read(PvdLba, pvd, cancellationToken);
            if (!pvd.Slice(1, 5).SequenceEqual("CD001"u8) || pvd[0] != 1)
            {
                throw new InvalidDataException(
                    $"'{imagePath}' has no ISO9660 primary volume descriptor at sector {PvdLba}.");
            }

            var rootExtent = BinaryPrimitives.ReadUInt32LittleEndian(pvd.Slice(158, 4));
            var rootLength = BinaryPrimitives.ReadUInt32LittleEndian(pvd.Slice(166, 4));
            var entries = Iso9660DirectoryReader.Read(reader, rootExtent, rootLength, cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();
            return new Iso9660Image(stream, reader, entries);
        }
        catch
        {
            stream.Dispose();
            throw;
        }
    }

    /// <summary>Checks a file's physical sector layout without requiring a particular extension or scanning directories.</summary>
    /// <param name="path">The image file to probe; CUE sheets are not interpreted.</param>
    /// <returns>Whether an accessible file has a supported layout; this does not validate its ISO9660 metadata.</returns>
    public static bool IsSupportedImage(string path)
    {
        if (!File.Exists(path))
        {
            return false;
        }

        try
        {
            using var stream = File.OpenRead(path);
            return DetectSectorSize(stream) > 0;
        }
        catch (IOException)
        {
            return false;
        }
    }

    /// <summary>Opens an independent, seekable stream over the entry's exact declared extent.</summary>
    /// <param name="entry">The logical sector and payload length to expose within this image.</param>
    /// <param name="cancellationToken">Cancellation retained through every read of the returned stream.</param>
    /// <returns>A caller-owned, read-only stream borrowing this image's handle.</returns>
    /// <exception cref="ObjectDisposedException">This image owner has been disposed.</exception>
    /// <exception cref="InvalidDataException">The entry extent lies outside this image.</exception>
    /// <exception cref="OperationCanceledException">The entry operation is canceled.</exception>
    public Stream OpenEntry(Iso9660Entry entry, CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentNullException.ThrowIfNull(entry);
        cancellationToken.ThrowIfCancellationRequested();
        return new DiscImageEntryStream(_reader, entry.Sector, entry.Length, cancellationToken);
    }

    /// <summary>Returns the physical sector size, or zero when neither supported layout fits the image.</summary>
    internal static int DetectSectorSize(FileStream stream)
    {
        Span<byte> probe = stackalloc byte[12];
        stream.Position = 0;
        if (stream.ReadAtLeast(probe, probe.Length, false) == probe.Length &&
            probe.SequenceEqual(SyncPattern) && stream.Length % RawSectorSize == 0)
        {
            return RawSectorSize;
        }

        return stream.Length % UserDataSize == 0 ? UserDataSize : 0;
    }
}
