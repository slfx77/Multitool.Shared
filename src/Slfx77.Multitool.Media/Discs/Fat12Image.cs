using System.Text;

namespace Slfx77.Multitool.Media.Discs;

/// <summary>Owns an unpartitioned FAT12 image and a validated, immutable file catalog.</summary>
/// <remarks>
///     Entry streams borrow this owner's handle and must finish before it is disposed.
///     Separate entry streams have independent cursors and may read concurrently. Long-name records
///     are ignored; DOS short aliases are retained. Game detection and output path policy belong to callers.
/// </remarks>
public sealed class Fat12Image : IDisposable
{
    /// <summary>The validated metadata and cluster maps, never modified after opening.</summary>
    private readonly Fat12Catalog _catalog;

    /// <summary>The sole owned image handle, shared through cursor-independent reads.</summary>
    private readonly FileStream _stream;

    /// <summary>Whether the owner has released its handle.</summary>
    private int _disposed;

    /// <summary>Accepts the image handle only after the complete catalog has been validated.</summary>
    private Fat12Image(FileStream stream, Fat12Catalog catalog)
    {
        _stream = stream;
        _catalog = catalog;
    }

    /// <summary>Gets files in depth-first authored directory order, including empty and hidden files.</summary>
    public IReadOnlyList<Fat12Entry> Entries => _catalog.Entries;

    /// <summary>Gets whether borrowed entry streams can still use the image.</summary>
    internal bool IsDisposed => Volatile.Read(ref _disposed) != 0;

    /// <summary>Opens an unpartitioned FAT12 image using DOS CP437 for short aliases.</summary>
    /// <param name="imagePath">The image itself, with its BPB at byte zero; no partition table is interpreted.</param>
    /// <param name="cancellationToken">Cancellation before opening and throughout the metadata scan.</param>
    /// <returns>An owner that must outlive all streams returned by <see cref="OpenEntry" />.</returns>
    /// <remarks>
    ///     FAT does not record an OEM code page. CP437 is an explicit default, not detected from the image;
    ///     use the encoding overload for an image authored with another OEM code page.
    /// </remarks>
    /// <exception cref="InvalidDataException">The geometry, FAT copies, name or live cluster chains are invalid.</exception>
    /// <exception cref="IOException">The image cannot be opened or read completely.</exception>
    /// <exception cref="UnauthorizedAccessException">The caller cannot read the image file.</exception>
    /// <exception cref="NotSupportedException">The DOS CP437 encoding is unavailable.</exception>
    /// <exception cref="OperationCanceledException">The metadata scan is canceled.</exception>
    public static Fat12Image Open(string imagePath, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var encoding = CodePagesEncodingProvider.Instance.GetEncoding(437)
                       ?? throw new NotSupportedException("The DOS CP437 encoding is unavailable.");
        return Open(imagePath, encoding, cancellationToken);
    }

    /// <summary>Opens an unpartitioned FAT12 image with an explicitly selected OEM short-name encoding.</summary>
    /// <param name="imagePath">The image file, with its BPB at byte zero.</param>
    /// <param name="shortNameEncoding">An ASCII-compatible OEM encoding; invalid byte sequences are rejected.</param>
    /// <param name="cancellationToken">Cancellation before opening and between metadata reads and records.</param>
    /// <returns>An image owner with fully validated live file and directory cluster chains.</returns>
    /// <exception cref="InvalidDataException">The geometry, FAT copies, name or live cluster chains are invalid.</exception>
    /// <exception cref="IOException">The image cannot be opened or read completely.</exception>
    /// <exception cref="UnauthorizedAccessException">The caller cannot read the image file.</exception>
    /// <exception cref="OperationCanceledException">The metadata scan is canceled.</exception>
    public static Fat12Image Open(string imagePath, Encoding shortNameEncoding,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(shortNameEncoding);
        cancellationToken.ThrowIfCancellationRequested();
        var encoding = (Encoding)shortNameEncoding.Clone();
        encoding.DecoderFallback = DecoderFallback.ExceptionFallback;
        if (encoding.GetString("ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789 ."u8) !=
            "ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789 .")
        {
            throw new ArgumentException("Short-name encoding must be ASCII-compatible.", nameof(shortNameEncoding));
        }

        var stream = File.OpenRead(imagePath);
        try
        {
            var catalog = Fat12Catalog.Read(stream, encoding, cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();
            return new Fat12Image(stream, catalog);
        }
        catch
        {
            stream.Dispose();
            throw;
        }
    }

    /// <summary>Opens an independent seekable view of this catalog entry's exact declared bytes.</summary>
    /// <param name="entry">An entry object obtained from this owner's <see cref="Entries" /> collection.</param>
    /// <param name="cancellationToken">Cancellation retained for every read and seek of the returned stream.</param>
    /// <returns>A caller-owned read-only stream borrowing the image handle.</returns>
    /// <exception cref="ArgumentException">The entry is not an object from this owner's catalog.</exception>
    /// <exception cref="ObjectDisposedException">This owner has been disposed.</exception>
    public Stream OpenEntry(Fat12Entry entry, CancellationToken cancellationToken = default)
    {
        ThrowIfDisposed();
        ArgumentNullException.ThrowIfNull(entry);
        cancellationToken.ThrowIfCancellationRequested();
        if (!_catalog.Clusters.TryGetValue(entry, out var clusters))
        {
            throw new ArgumentException("The entry does not belong to this image's catalog.", nameof(entry));
        }

        return new Fat12EntryStream(this, clusters, entry.Length, cancellationToken);
    }

    /// <summary>Closes the image; borrowed streams cannot subsequently read, including at EOF.</summary>
    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) == 0)
        {
            _stream.Dispose();
        }
    }

    /// <summary>Reads one contiguous piece of an entry, bounded by its current allocation cluster.</summary>
    internal int Read(int[] clusters, long position, Span<byte> buffer, CancellationToken sourceCancellation,
        CancellationToken cancellationToken)
    {
        ThrowIfDisposed();
        var clusterIndex = (int)(position / _catalog.ClusterSize);
        var clusterOffset = (int)(position % _catalog.ClusterSize);
        var take = Math.Min(buffer.Length, _catalog.ClusterSize - clusterOffset);
        var offset = _catalog.DataOffset + (long)(clusters[clusterIndex] - 2) * _catalog.ClusterSize + clusterOffset;
        ReadExactly(_stream, offset, buffer[..take], _catalog.VolumeLength, sourceCancellation, cancellationToken);
        ThrowIfDisposed();
        return take;
    }

    /// <summary>Rejects every operation requiring the retained image after disposal.</summary>
    internal void ThrowIfDisposed()
    {
        ObjectDisposedException.ThrowIf(IsDisposed, this);
    }

    /// <summary>Reads exact bytes without changing a shared cursor or manufacturing missing image data.</summary>
    internal static void ReadExactly(FileStream stream, long offset, Span<byte> buffer, long limit,
        CancellationToken sourceCancellation, CancellationToken cancellationToken = default)
    {
        sourceCancellation.ThrowIfCancellationRequested();
        cancellationToken.ThrowIfCancellationRequested();
        if (offset < 0 || offset > limit || buffer.Length > limit - offset)
        {
            throw new InvalidDataException("The FAT12 extent lies outside the image volume.");
        }

        var read = 0;
        while (read < buffer.Length)
        {
            sourceCancellation.ThrowIfCancellationRequested();
            cancellationToken.ThrowIfCancellationRequested();
            var count = RandomAccess.Read(stream.SafeFileHandle, buffer[read..], offset + read);
            if (count == 0)
            {
                throw new EndOfStreamException("The FAT12 image ended before the declared extent.");
            }

            read += count;
        }

        sourceCancellation.ThrowIfCancellationRequested();
        cancellationToken.ThrowIfCancellationRequested();
    }
}
