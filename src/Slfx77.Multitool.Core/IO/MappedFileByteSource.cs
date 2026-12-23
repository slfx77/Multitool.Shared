// SPDX-License-Identifier: 0BSD
// Owned BMT adaptation; see NOTICE.md in this folder for source provenance.

using System.Diagnostics.CodeAnalysis;
using System.IO.MemoryMappedFiles;

namespace Slfx77.Multitool.Core.IO;

/// <summary>
///     A memory-mapped file read in place: owned when opened from a path, borrowed when it wraps a mapping or view
///     accessor that a session already holds (a memory dump).
/// </summary>
/// <remarks>
///     <see cref="Length" /> is the file's length or the declared length, never the view's capacity, which Windows
///     rounds up to whole pages when a view covers the whole mapping. Reads copy straight from the mapped view and
///     complete synchronously; nothing is cached or written. Disposing a source over a borrowed accessor or mapping
///     leaves the borrowed object open and usable; its owner keeps it alive until this source is disposed and cancels
///     <see cref="SourceCancellation" /> when it retires it.
/// </remarks>
public sealed class MappedFileByteSource : IByteSource
{
    private readonly MemoryMappedFile? _ownedFile;
    private readonly bool _ownsView;
    private readonly MemoryMappedViewAccessor? _view;
    private int _disposed;

    /// <summary>Takes the parts a factory prepared.</summary>
    /// <param name="ownedFile">A mapping this source closes on disposal, or null when there is none or it is borrowed.</param>
    /// <param name="view">The view read from, or null for an empty source.</param>
    /// <param name="ownsView">Whether this source closes <paramref name="view" /> on disposal.</param>
    /// <param name="length">The exact length, no more than the view's capacity.</param>
    /// <param name="sourceCancellation">Canceled when a borrowed mapping retires.</param>
    private MappedFileByteSource(MemoryMappedFile? ownedFile, MemoryMappedViewAccessor? view, bool ownsView,
        long length, CancellationToken sourceCancellation)
    {
        _ownedFile = ownedFile;
        _view = view;
        _ownsView = ownsView;
        Length = length;
        SourceCancellation = sourceCancellation;
    }

    /// <summary>The exact length, kept after disposal.</summary>
    public long Length { get; }

    /// <summary>Always <see cref="ByteSourceAccess.RandomAccess" />.</summary>
    public ByteSourceAccess Access => ByteSourceAccess.RandomAccess;

    /// <summary>The caller's retirement token, if supplied when opening or borrowing the mapping.</summary>
    public CancellationToken SourceCancellation { get; }

    /// <summary>Opens an owned read-only mapping without an external lifetime.</summary>
    public static MappedFileByteSource Open(string path) => Open(path, CancellationToken.None);

    /// <summary>Maps a file read-only and owns the mapping and its view.</summary>
    /// <param name="path">The file to map.</param>
    /// <param name="sourceCancellation">Cancels reads when the source retires. The caller still disposes the reader.</param>
    /// <returns>A source whose length is the file's length when it was opened. An empty file maps nothing.</returns>
    /// <exception cref="ArgumentException">The path is empty or invalid.</exception>
    /// <exception cref="ArgumentNullException">The path is null.</exception>
    /// <exception cref="FileNotFoundException">The file does not exist.</exception>
    /// <exception cref="IOException">
    ///     The file cannot be opened or mapped, or another program changed its length while it was being mapped.
    /// </exception>
    /// <exception cref="UnauthorizedAccessException">The file cannot be read.</exception>
    /// <remarks>
    ///     The file is opened once and shared with every other program: readers, writers, renames and deletes are
    ///     all admitted, so a viewer never locks the user's file. Its length is read from that handle and the mapping
    ///     is made from the same handle; the path is never read a second time. Once mapped, Windows refuses to shrink
    ///     the file, so the view stays valid, and in-place writes by other programs show through it. A program that
    ///     changes the length between the length read and the mapping makes the open fail with an
    ///     <see cref="IOException" />.
    /// </remarks>
    [SuppressMessage("Reliability", "CA2000:Dispose objects before losing scope",
        Justification = "The finally block disposes an untransferred stream or mapping. The mapping takes the stream (leaveOpen is false) and the returned source takes the mapping, each before its local is cleared.")]
    public static MappedFileByteSource Open(string path, CancellationToken sourceCancellation)
    {
        ArgumentException.ThrowIfNullOrEmpty(path);
        sourceCancellation.ThrowIfCancellationRequested();
        FileStream? stream = null;
        MemoryMappedFile? file = null;
        try
        {
            stream = new FileStream(path, FileMode.Open, FileAccess.Read,
                FileShare.ReadWrite | FileShare.Delete);
            var length = stream.Length;
            if (length == 0)
            {
                // Windows cannot map an empty file, so an empty source holds nothing at all.
                return new MappedFileByteSource(null, null, false, 0, sourceCancellation);
            }

            MemoryMappedViewAccessor view;
            try
            {
                file = MemoryMappedFile.CreateFromFile(stream, null, 0, MemoryMappedFileAccess.Read,
                    HandleInheritability.None, leaveOpen: false);
                stream = null;
                view = file.CreateViewAccessor(0, length, MemoryMappedFileAccess.Read);
            }
            catch (Exception exception) when (exception is ArgumentException or UnauthorizedAccessException)
            {
                // The file shrank (to nothing, or below the length read) after its length was read.
                throw new IOException("The file changed length while it was being mapped.", exception);
            }

            var source = new MappedFileByteSource(file, view, true, length, sourceCancellation);
            file = null;
            return source;
        }
        finally
        {
            file?.Dispose();
            stream?.Dispose();
        }
    }

    /// <summary>Wraps a view accessor that a session owns, without taking it over.</summary>
    /// <param name="accessor">A readable view whose position zero is the first byte of the source.</param>
    /// <param name="length">The exact length (the file's length), no more than the accessor's capacity.</param>
    /// <param name="sourceCancellation">Canceled when the session retires the accessor.</param>
    /// <returns>A source that never disposes <paramref name="accessor" />.</returns>
    /// <exception cref="ArgumentNullException">The accessor is null.</exception>
    /// <exception cref="ArgumentException">The accessor cannot be read or is closed.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The length is negative or exceeds the accessor's capacity.</exception>
    /// <exception cref="OperationCanceledException">The session has already retired the accessor.</exception>
    public static MappedFileByteSource Borrow(MemoryMappedViewAccessor accessor, long length,
        CancellationToken sourceCancellation = default)
    {
        ArgumentNullException.ThrowIfNull(accessor);
        sourceCancellation.ThrowIfCancellationRequested();
        if (!accessor.CanRead)
        {
            throw new ArgumentException("The borrowed accessor cannot be read.", nameof(accessor));
        }

        ArgumentOutOfRangeException.ThrowIfNegative(length);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(length, accessor.Capacity);
        return new MappedFileByteSource(null, accessor, false, length, sourceCancellation);
    }

    /// <summary>Opens a read-only view over a mapping that a session owns; disposal closes only that view.</summary>
    /// <param name="file">The borrowed mapping, readable from offset zero.</param>
    /// <param name="length">The exact length (the file's length), within the mapping.</param>
    /// <param name="sourceCancellation">Canceled when the session retires the mapping.</param>
    /// <returns>A source that owns its view and never disposes <paramref name="file" />.</returns>
    /// <exception cref="ArgumentNullException">The mapping is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The length is negative.</exception>
    /// <exception cref="IOException">The view cannot be created.</exception>
    /// <exception cref="UnauthorizedAccessException">
    ///     The mapping cannot be read, or the length runs past the end of the mapping.
    /// </exception>
    /// <exception cref="OperationCanceledException">The session has already retired the mapping.</exception>
    public static MappedFileByteSource Borrow(MemoryMappedFile file, long length,
        CancellationToken sourceCancellation = default)
    {
        ArgumentNullException.ThrowIfNull(file);
        sourceCancellation.ThrowIfCancellationRequested();
        ArgumentOutOfRangeException.ThrowIfNegative(length);
        if (length == 0)
        {
            // A view of size zero would cover the whole mapping, so an empty source maps no view.
            return new MappedFileByteSource(null, null, false, 0, sourceCancellation);
        }

        var view = file.CreateViewAccessor(0, length, MemoryMappedFileAccess.Read);
        return new MappedFileByteSource(null, view, true, length, sourceCancellation);
    }

    /// <summary>Copies up to destination.Length bytes starting at offset; short only at Length.</summary>
    /// <param name="offset">The first byte to copy, from zero through <see cref="Length" />.</param>
    /// <param name="destination">The caller's buffer; its length bounds the read.</param>
    /// <param name="cancellationToken">Cancels this read without retiring the source.</param>
    /// <returns>The completed count, or a canceled result when the call or the source was canceled.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The offset is negative or greater than <see cref="Length" />.</exception>
    /// <exception cref="ObjectDisposedException">This source, or a borrowed view's owner, closed the view.</exception>
    public ValueTask<int> ReadAsync(long offset, Memory<byte> destination, CancellationToken cancellationToken)
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref _disposed) != 0, this);
        ArgumentOutOfRangeException.ThrowIfNegative(offset);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(offset, Length);
        if (cancellationToken.IsCancellationRequested)
        {
            return ValueTask.FromCanceled<int>(cancellationToken);
        }

        if (SourceCancellation.IsCancellationRequested)
        {
            return ValueTask.FromCanceled<int>(SourceCancellation);
        }

        var count = (int)Math.Min(destination.Length, Length - offset);
        if (count == 0)
        {
            return ValueTask.FromResult(0);
        }

        // The view's handle starts at a page boundary; PointerOffset is where position zero lies inside it. The
        // handle counts its own references, so a view closed by its owner throws instead of reading freed memory.
        var view = _view!;
        view.SafeMemoryMappedViewHandle.ReadSpan(checked((ulong)(view.PointerOffset + offset)),
            destination.Span[..count]);
        return ValueTask.FromResult(count);
    }

    /// <summary>Closes the view and mapping this source owns; a borrowed accessor or mapping stays open.</summary>
    /// <returns>A completed task. Repeated calls do nothing.</returns>
    public ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref _disposed, 1) == 0)
        {
            if (_ownsView)
            {
                _view?.Dispose();
            }

            _ownedFile?.Dispose();
        }

        return ValueTask.CompletedTask;
    }
}
