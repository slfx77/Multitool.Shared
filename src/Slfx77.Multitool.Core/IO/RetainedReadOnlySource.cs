// SPDX-License-Identifier: 0BSD

using Microsoft.Win32.SafeHandles;

namespace Slfx77.Multitool.Core.IO;

/// <summary>Owns a readable file or borrows existing bytes while independent bounded cursors retain admitted reads.</summary>
/// <remarks>
///     Disposal rejects new cursors immediately. Existing cursors remain usable until disposed;
///     asynchronous disposal waits for all of them before releasing the handle. Each cursor must
///     finish its own reads before disposal. Different cursors and source retirement may overlap.
///     File reads retain the opened object across pathname replacement, not an immutable snapshot
///     of external in-place writes. Borrowed arrays must remain unchanged while any cursor uses them.
///     Storage is constant per source and cursor; opening ranges never copies the payload.
/// </remarks>
public sealed class RetainedReadOnlySource : IDisposable, IAsyncDisposable
{
    private readonly byte[]? _bytes;
    private readonly TaskCompletionSource _drained = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly object _gate = new();
    private readonly SafeFileHandle? _handle;
    private readonly Action _releaseRead;
    private int _readers;
    private bool _retired;

    /// <summary>Borrows an existing array without copying or taking responsibility for its contents.</summary>
    /// <param name="borrowedBytes">Bytes that remain unchanged until every admitted cursor has closed.</param>
    /// <exception cref="ArgumentNullException">The array is null.</exception>
    public RetainedReadOnlySource(byte[] borrowedBytes)
    {
        ArgumentNullException.ThrowIfNull(borrowedBytes);
        _bytes = borrowedBytes;
        Length = borrowedBytes.LongLength;
        _releaseRead = ReleaseRead;
    }

    /// <summary>Accepts an opened readable handle after its length has been obtained successfully.</summary>
    /// <param name="handle">The handle transferred by <see cref="OpenFile" />.</param>
    /// <param name="length">Its captured byte length.</param>
    private RetainedReadOnlySource(SafeFileHandle handle, long length)
    {
        _handle = handle;
        Length = length;
        _releaseRead = ReleaseRead;
    }

    /// <summary>Gets the source extent captured when the source was created, even after retirement.</summary>
    public long Length { get; }

    /// <summary>Rejects new cursors and awaits actual release, including after an earlier synchronous disposal.</summary>
    /// <returns>The same retirement completion on repeated calls.</returns>
    public ValueTask DisposeAsync()
    {
        Dispose();
        return new ValueTask(_drained.Task);
    }

    /// <summary>Rejects new cursors and releases the file once the last admitted cursor closes.</summary>
    /// <remarks>This does not block on readers. Use <see cref="DisposeAsync" /> to observe completed retirement.</remarks>
    public void Dispose()
    {
        lock (_gate)
        {
            _retired = true;
            CompleteRetirementIfIdle();
        }
    }

    /// <summary>Opens one file handle without buffering its contents or reopening it for later cursors.</summary>
    /// <param name="path">The file to open for bounded random-access reads.</param>
    /// <returns>A caller-owned source; close every returned cursor before awaiting its retirement.</returns>
    /// <exception cref="ArgumentException">The path is invalid.</exception>
    /// <exception cref="IOException">Opening the file or obtaining its extent fails.</exception>
    /// <exception cref="UnauthorizedAccessException">The file cannot be read.</exception>
    /// <remarks>Read and delete sharing permit staged pathname replacement; write sharing is not requested.</remarks>
    public static RetainedReadOnlySource OpenFile(string path)
    {
        var handle = File.OpenHandle(path, FileMode.Open, FileAccess.Read,
            FileShare.Read | FileShare.Delete, FileOptions.RandomAccess);
        try
        {
            return new RetainedReadOnlySource(handle, RandomAccess.GetLength(handle));
        }
        catch
        {
            handle.Dispose();
            throw;
        }
    }

    /// <summary>Admits a read-only cursor whose lifetime retains this source without blocking sibling cursors.</summary>
    /// <param name="offset">The nonnegative source-relative start.</param>
    /// <param name="length">The nonnegative extent, bounded by the captured source length.</param>
    /// <param name="cancellationToken">Rejects canceled admission; supply read tokens to the returned stream separately.</param>
    /// <returns>An independent stream that releases its admitted read when disposed.</returns>
    /// <exception cref="OperationCanceledException">Admission was canceled.</exception>
    /// <exception cref="ObjectDisposedException">The source has retired.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The range exceeds the captured or current file extent.</exception>
    /// <exception cref="IOException">The opened file extent cannot be read.</exception>
    public Stream OpenRead(long offset, long length, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_retired, this);
            ArgumentOutOfRangeException.ThrowIfNegative(offset);
            ArgumentOutOfRangeException.ThrowIfNegative(length);
            ArgumentOutOfRangeException.ThrowIfGreaterThan(offset, Length);
            ArgumentOutOfRangeException.ThrowIfGreaterThan(length, Length - offset);
            // Construction can fail before ownership transfers. Count only a successfully constructed cursor.
            Stream stream = _bytes is not null
                ? new RetainedMemoryRangeStream(_bytes, checked((int)offset), checked((int)length), _releaseRead)
                : new ReadOnlyFileRangeStream(_handle!, offset, length, _releaseRead);
            _readers++;
            return stream;
        }
    }

    /// <summary>Releases exactly one cursor admission and completes a requested retirement after the final read.</summary>
    private void ReleaseRead()
    {
        lock (_gate)
        {
            _readers--;
            CompleteRetirementIfIdle();
        }
    }

    /// <summary>Releases the owned handle once under the lifetime lock and records any release failure.</summary>
    private void CompleteRetirementIfIdle()
    {
        if (!_retired || _readers != 0 || _drained.Task.IsCompleted)
        {
            return;
        }

        try
        {
            _handle?.Dispose();
            _drained.TrySetResult();
        }
        catch (Exception error)
        {
            _drained.TrySetException(error);
            throw;
        }
    }
}
