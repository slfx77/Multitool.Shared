using Slfx77.Multitool.Core.Assets;
using Slfx77.Multitool.Core.Browsing;

namespace Slfx77.Multitool.Core.Documents;

/// <summary>Reads and searches bounded original byte windows through one serialized lazy source stream.</summary>
/// <remarks>
///     The existing application or browser lifetime remains the source owner. This preview owns only its transferred
///     dependency lease
///     and one stream. Source replacement, reader retirement and individual calls cancel work; retirement drains every
///     admitted operation before releasing the stream and lease. Failed stream retirement retains both for an explicit
///     retry.
/// </remarks>
public sealed class AssetContentReader : IAsyncDisposable
{
    /// <summary>The largest page and underlying read request, in bytes.</summary>
    public const int MaximumReadBytes = 65_536;

    /// <summary>The inclusive byte-pattern limit for bounded first-match searches.</summary>
    public const int MaximumPatternBytes = 4096;

    private readonly IAsyncDisposable _lease;
    private readonly CancellationTokenSource _lifetime;
    private readonly Func<CancellationToken, ValueTask<Stream>> _openRead;
    private readonly SemaphoreSlim _operationGate;
    private readonly object _stateGate = new();
    private int _activeOperations;
    private Task? _disposeTask;
    private TaskCompletionSource? _drained;
    private bool _fullyRetired;
    private long _position;
    private bool _retiring;
    private Stream? _stream;
    private CancellationTokenSource? _streamCancellation;
    private bool _streamUnusable;

    /// <summary>Validates a preview dependency and takes ownership only after successful construction.</summary>
    /// <param name="lease">An acquired existing browser lease; the caller retains it if construction fails.</param>
    /// <param name="reference">The complete original asset identity, including any occurrence token.</param>
    /// <param name="length">The nonnegative declared byte length; no payload is opened during construction.</param>
    /// <exception cref="ArgumentNullException">The lease or reference is null.</exception>
    /// <exception cref="ArgumentException">The reference belongs to another source.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The declared length is negative.</exception>
    /// <exception cref="OperationCanceledException">The supplied snapshot has already retired.</exception>
    public AssetContentReader(BrowserLease lease, AssetReference reference, long length)
        : this(CreateBrowserOpener(lease, reference, length), lease, reference, length,
            lease.Snapshot.CancellationToken)
    {
    }

    /// <summary>Retains an exact original input through an existing lease without introducing a browser source.</summary>
    /// <param name="openRead">
    ///     Opens a fresh independently owned readable cursor at original offset zero; invoked lazily and
    ///     again when replay is needed.
    /// </param>
    /// <param name="lease">
    ///     An acquired dependency lease transferred only after successful construction; the caller retains it
    ///     on rejection.
    /// </param>
    /// <param name="reference">The unchanged source/path/occurrence identity captured by the caller for this exact opener.</param>
    /// <param name="length">The nonnegative declared original byte length; construction does not open or read the input.</param>
    /// <param name="sourceCancellation">The captured source-generation token, independent of individual read cancellation.</param>
    /// <remarks>
    ///     The caller binds the opener and identity to the same retained occurrence, including nested archive entries that
    ///     the root browser source cannot open. The opener must remain valid until lease retirement and must not require
    ///     a UI thread. The reader serializes opening and reads, drains them before disposal, and closes each cursor before
    ///     releasing the dependency lease. Failed stream or lease retirement remains retryable on this reader.
    /// </remarks>
    /// <exception cref="ArgumentNullException">The opener, lease or reference is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The declared length is negative.</exception>
    /// <exception cref="OperationCanceledException">The captured source generation has already retired.</exception>
    public AssetContentReader(Func<CancellationToken, ValueTask<Stream>> openRead, IAsyncDisposable lease,
        AssetReference reference, long length, CancellationToken sourceCancellation)
    {
        ArgumentNullException.ThrowIfNull(openRead);
        ArgumentNullException.ThrowIfNull(lease);
        ArgumentNullException.ThrowIfNull(reference);
        ArgumentOutOfRangeException.ThrowIfNegative(length);
        sourceCancellation.ThrowIfCancellationRequested();
        var operationGate = new SemaphoreSlim(1, 1);
        CancellationTokenSource? lifetime = null;
        try
        {
            lifetime = CancellationTokenSource.CreateLinkedTokenSource(sourceCancellation);
            lifetime.Token.ThrowIfCancellationRequested();
            _operationGate = operationGate;
            _lifetime = lifetime;
            Reference = reference;
            Length = length;
            SourceCancellation = sourceCancellation;
            _lease = lease;
            _openRead = openRead;
        }
        catch
        {
            lifetime?.Dispose();
            operationGate.Dispose();
            throw;
        }
    }

    /// <summary>The unchanged nonnegative declared original byte length.</summary>
    public long Length { get; }

    /// <summary>The unchanged original source/path/occurrence identity.</summary>
    public AssetReference Reference { get; }

    /// <summary>The captured source-retirement token, which remains safe to inspect after this reader is disposed.</summary>
    public CancellationToken SourceCancellation { get; }

    /// <summary>Cancels and drains admitted operations before closing the stream and releasing the preview lease.</summary>
    /// <returns>The shared retirement attempt. Failed stream or lease disposal is retried by a later call.</returns>
    /// <remarks>
    ///     New reads are rejected from the first call onward. A failed stream release never releases the source
    ///     underneath that stream; callers must retain this reader until both stream and lease retirement succeed.
    /// </remarks>
    public ValueTask DisposeAsync()
    {
        TaskCompletionSource completion;
        Task drain;
        lock (_stateGate)
        {
            if (_disposeTask is { IsCompleted: false } || _fullyRetired)
            {
                return new ValueTask(_disposeTask!);
            }

            _retiring = true;
            drain = _activeOperations == 0
                ? Task.CompletedTask
                : (_drained ??= new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously)).Task;
            completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            _disposeTask = completion.Task;
        }

        _ = RetireAsync(drain, completion);
        return new ValueTask(completion.Task);
    }

    /// <summary>Reads an exact bounded window, shortening only at the declared asset end.</summary>
    /// <param name="offset">Original byte offset from zero through <see cref="Length" />.</param>
    /// <param name="count">Requested byte count from zero through <see cref="MaximumReadBytes" />.</param>
    /// <param name="cancellationToken">Cancels this operation without retiring other callers or the reader.</param>
    /// <returns>An independently owned page containing min(count, remaining) original bytes.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The requested offset or count is invalid.</exception>
    /// <exception cref="IOException">The stream ends before its declared length or returns an invalid read/seek result.</exception>
    /// <exception cref="ObjectDisposedException">Reader retirement has begun.</exception>
    /// <exception cref="OperationCanceledException">The call, source snapshot or reader lifetime is canceled.</exception>
    public async Task<AssetContentPage> ReadAsync(long offset, int count, CancellationToken cancellationToken = default)
    {
        RequireOffset(offset);
        if (count is < 0 or > MaximumReadBytes)
        {
            throw new ArgumentOutOfRangeException(nameof(count));
        }

        var operation = BeginOperation(cancellationToken);
        var entered = false;
        try
        {
            await _operationGate.WaitAsync(operation.Token).ConfigureAwait(false);
            entered = true;
            operation.Token.ThrowIfCancellationRequested();
            var size = (int)Math.Min(count, Length - offset);
            if (size == 0)
            {
                return new AssetContentPage(offset, Length, ReadOnlySpan<byte>.Empty);
            }

            await PositionAsync(offset, operation.Token).ConfigureAwait(false);
            var bytes = new byte[size];
            await ReadExactlyAsync(bytes, operation.Token).ConfigureAwait(false);
            operation.Token.ThrowIfCancellationRequested();
            return new AssetContentPage(offset, Length, bytes);
        }
        catch
        {
            if (entered)
            {
                _streamUnusable = true;
            }

            throw;
        }
        finally
        {
            if (entered)
            {
                _operationGate.Release();
            }

            operation.Dispose();
            EndOperation();
        }
    }

    /// <summary>Finds the first exact byte pattern at or after an offset without retaining a match list or complete payload.</summary>
    /// <param name="pattern">One through <see cref="MaximumPatternBytes" /> bytes, copied before the first asynchronous wait.</param>
    /// <param name="startOffset">Original search start from zero through <see cref="Length" />; no wrapping is performed.</param>
    /// <param name="cancellationToken">Cancels positioning, reads and bounded pattern comparisons.</param>
    /// <returns>The first original matching offset, including matches across buffers, or null.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The offset or pattern length is outside its admitted range.</exception>
    /// <exception cref="IOException">The source ends before the declared range.</exception>
    /// <exception cref="ObjectDisposedException">Reader retirement has begun.</exception>
    /// <exception cref="OperationCanceledException">The call, snapshot or reader lifetime is canceled.</exception>
    /// <remarks>
    ///     Streaming prefix matching costs O(bytes scanned + pattern length), with one 64 KiB buffer and
    ///     O(pattern length) prefix state. Seeking a forward-only source backward reopens it and replays bounded reads.
    /// </remarks>
    public async Task<long?> FindAsync(ReadOnlyMemory<byte> pattern, long startOffset,
        CancellationToken cancellationToken = default)
    {
        RequireOffset(startOffset);
        if (pattern.Length is < 1 or > MaximumPatternBytes)
        {
            throw new ArgumentOutOfRangeException(nameof(pattern));
        }

        var operation = BeginOperation(cancellationToken);
        var entered = false;
        try
        {
            var needle = pattern.ToArray();
            await _operationGate.WaitAsync(operation.Token).ConfigureAwait(false);
            entered = true;
            operation.Token.ThrowIfCancellationRequested();
            if (needle.Length > Length - startOffset)
            {
                return null;
            }

            var prefix = BuildPrefix(needle, operation.Token);
            await PositionAsync(startOffset, operation.Token).ConfigureAwait(false);
            var buffer = new byte[MaximumReadBytes];
            var matched = 0;
            while (_position < Length)
            {
                operation.Token.ThrowIfCancellationRequested();
                var blockOffset = _position;
                var count = (int)Math.Min(buffer.Length, Length - blockOffset);
                await ReadExactlyAsync(buffer.AsMemory(0, count), operation.Token).ConfigureAwait(false);
                for (var index = 0; index < count; index++)
                {
                    if ((index & 255) == 0)
                    {
                        operation.Token.ThrowIfCancellationRequested();
                    }

                    while (matched > 0 && buffer[index] != needle[matched])
                    {
                        matched = prefix[matched - 1];
                    }

                    if (buffer[index] == needle[matched])
                    {
                        matched++;
                    }

                    if (matched != needle.Length)
                    {
                        continue;
                    }

                    operation.Token.ThrowIfCancellationRequested();
                    return blockOffset + index + 1 - needle.Length;
                }
            }

            operation.Token.ThrowIfCancellationRequested();
            return null;
        }
        catch
        {
            if (entered)
            {
                _streamUnusable = true;
            }

            throw;
        }
        finally
        {
            if (entered)
            {
                _operationGate.Release();
            }

            operation.Dispose();
            EndOperation();
        }
    }

    /// <summary>Preserves the browser constructor's strict admission before capturing its existing source opener.</summary>
    /// <param name="lease">The existing browser dependency, still caller-owned during validation.</param>
    /// <param name="reference">The complete original identity that must belong to the leased source.</param>
    /// <param name="length">The declared original length, validated in the original argument order.</param>
    /// <returns>A lazy opener retaining the same source and exact occurrence without acquiring another lease.</returns>
    /// <exception cref="ArgumentNullException">The lease or reference is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The declared length is negative.</exception>
    /// <exception cref="ArgumentException">The reference belongs to another source.</exception>
    private static Func<CancellationToken, ValueTask<Stream>> CreateBrowserOpener(BrowserLease lease,
        AssetReference reference, long length)
    {
        ArgumentNullException.ThrowIfNull(lease);
        ArgumentNullException.ThrowIfNull(reference);
        ArgumentOutOfRangeException.ThrowIfNegative(length);
        var snapshot = lease.Snapshot;
        if (!StringComparer.Ordinal.Equals(reference.SourceId, snapshot.Source.Id))
        {
            throw new ArgumentException("The asset reference belongs to another browser source.", nameof(reference));
        }

        return token => snapshot.Source.OpenReadAsync(reference, token);
    }

    /// <summary>Links one call to the existing source and retirement lifetime before it can enter the serial queue.</summary>
    private CancellationTokenSource BeginOperation(CancellationToken cancellationToken)
    {
        lock (_stateGate)
        {
            ObjectDisposedException.ThrowIf(_retiring, this);
            cancellationToken.ThrowIfCancellationRequested();
            _lifetime.Token.ThrowIfCancellationRequested();
            var operation = CancellationTokenSource.CreateLinkedTokenSource(_lifetime.Token, cancellationToken);
            _activeOperations++;
            return operation;
        }
    }

    /// <summary>Publishes a full drain only after a caller has left the serial gate and disposed its token links.</summary>
    private void EndOperation()
    {
        lock (_stateGate)
        {
            _activeOperations--;
            if (_activeOperations == 0)
            {
                _drained?.TrySetResult();
            }
        }
    }

    /// <summary>Opens lazily, seeks where supported, or replays forward-only sources in bounded discard chunks.</summary>
    private async Task PositionAsync(long offset, CancellationToken cancellationToken)
    {
        if (_streamUnusable || (_stream is { CanSeek: false } && offset < _position))
        {
            await RetireStreamAsync().ConfigureAwait(false);
        }

        if (_stream is null)
        {
            await OpenStreamAsync(cancellationToken).ConfigureAwait(false);
        }

        cancellationToken.ThrowIfCancellationRequested();
        if (_stream!.CanSeek)
        {
            if (_stream.Seek(offset, SeekOrigin.Begin) != offset)
            {
                throw new IOException("The asset stream did not seek to the requested original offset.");
            }

            _position = offset;
            cancellationToken.ThrowIfCancellationRequested();
            return;
        }

        if (_position == offset)
        {
            return;
        }

        var discard = new byte[MaximumReadBytes];
        while (_position < offset)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var count = (int)Math.Min(discard.Length, offset - _position);
            await ReadExactlyAsync(discard.AsMemory(0, count), cancellationToken).ConfigureAwait(false);
        }
    }

    /// <summary>
    ///     Forwards call cancellation only during opening so canceling an old call cannot poison a successfully cached
    ///     stream.
    /// </summary>
    private async Task OpenStreamAsync(CancellationToken cancellationToken)
    {
        var streamCancellation = CancellationTokenSource.CreateLinkedTokenSource(_lifetime.Token);
        var forwardedCancellation = Task.CompletedTask;
        var registration =
            cancellationToken.UnsafeRegister(_ => forwardedCancellation = streamCancellation.CancelAsync(), null);
        var transferred = false;
        try
        {
            var stream = await _openRead(streamCancellation.Token)
                             .ConfigureAwait(false)
                         ?? throw new IOException("The asset source returned no readable stream.");
            _stream = stream;
            _streamCancellation = streamCancellation;
            transferred = true;
            _position = 0;
            _streamUnusable = false;
            if (!stream.CanRead)
            {
                throw new IOException("The asset source returned an unreadable stream.");
            }
        }
        finally
        {
            await registration.DisposeAsync().ConfigureAwait(false);
            try
            {
                await forwardedCancellation.ConfigureAwait(false);
            }
            finally
            {
                if (!transferred)
                {
                    streamCancellation.Dispose();
                }
            }
        }

        cancellationToken.ThrowIfCancellationRequested();
    }

    /// <summary>Fills one bounded destination exactly and advances only the serialized cursor, rejecting premature source EOF.</summary>
    private async Task ReadExactlyAsync(Memory<byte> buffer, CancellationToken cancellationToken)
    {
        var filled = 0;
        while (filled < buffer.Length)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var read = await _stream!.ReadAsync(buffer[filled..], cancellationToken).ConfigureAwait(false);
            if (read <= 0 || read > buffer.Length - filled)
            {
                throw new IOException("The asset stream ended early or returned an invalid byte count.");
            }

            _position = checked(_position + read);
            filled += read;
            cancellationToken.ThrowIfCancellationRequested();
        }
    }

    /// <summary>Builds the bounded failure-function table used to resume overlapping pattern matches across read buffers.</summary>
    private static int[] BuildPrefix(byte[] pattern, CancellationToken cancellationToken)
    {
        var prefix = new int[pattern.Length];
        var matched = 0;
        for (var index = 1; index < pattern.Length; index++)
        {
            if ((index & 255) == 0)
            {
                cancellationToken.ThrowIfCancellationRequested();
            }

            while (matched > 0 && pattern[index] != pattern[matched])
            {
                matched = prefix[matched - 1];
            }

            if (pattern[index] == pattern[matched])
            {
                matched++;
            }

            prefix[index] = matched;
        }

        return prefix;
    }

    /// <summary>Disposes the current stream before dropping its token links; failure retains both for a later retry.</summary>
    private async Task RetireStreamAsync()
    {
        if (_stream is not null)
        {
            await _stream.DisposeAsync().ConfigureAwait(false);
        }

        _stream = null;
        _streamCancellation?.Dispose();
        _streamCancellation = null;
        _position = 0;
        _streamUnusable = false;
    }

    /// <summary>Completes an already published retirement attempt, retaining unfinished stream or lease cleanup for retry.</summary>
    private async Task RetireAsync(Task drain, TaskCompletionSource completion)
    {
        Exception? cancellationFailure = null;
        try
        {
            try
            {
                await _lifetime.CancelAsync().ConfigureAwait(false);
            }
            catch (Exception exception)
            {
                cancellationFailure = exception;
            }

            await drain.ConfigureAwait(false);
            try
            {
                await RetireStreamAsync().ConfigureAwait(false);
            }
            catch (Exception exception)
            {
                if (cancellationFailure is not null)
                {
                    throw new AggregateException(cancellationFailure, exception);
                }

                throw;
            }

            await _lease.DisposeAsync().ConfigureAwait(false);
            _lifetime.Dispose();
            _operationGate.Dispose();
            lock (_stateGate)
            {
                _fullyRetired = true;
            }

            if (cancellationFailure is not null)
            {
                completion.TrySetException(cancellationFailure);
            }
            else
            {
                completion.TrySetResult();
            }
        }
        catch (Exception exception)
        {
            completion.TrySetException(exception);
        }
    }

    /// <summary>Rejects positions outside the declared asset without opening or seeking a source stream.</summary>
    private void RequireOffset(long offset)
    {
        if (offset < 0 || offset > Length)
        {
            throw new ArgumentOutOfRangeException(nameof(offset));
        }
    }
}
