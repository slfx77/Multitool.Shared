// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.IO;

namespace Slfx77.Multitool.Core.Documents.Hex;

/// <summary>
///     A bounded RAM cache of 64 KiB windows over one byte source that serves only the hex view's latest request, so a
///     scroll render of bytes already read copies them instead of reading again.
/// </summary>
/// <remarks>
///     <para>
///         At most <see cref="MaximumWindows" /> windows of <see cref="WindowBytes" /> each stay in RAM
///         (<see cref="MaximumBytes" />, 1 MiB). Nothing is written to disk. Windows are evicted least recently used
///         first. On a <see cref="ByteSourceAccess.ForwardReplay" /> source the <see cref="RetainedBehindWindows" />
///         windows just behind the latest request, and the request's own windows, are evicted last, because reading
///         backward there reopens the source and replays it from the start.
///     </para>
///     <para>
///         Every request supersedes the ones before it. A superseded request starts no further read and returns null;
///         a read it already has in flight finishes and its window is kept, because canceling a read on a forward-only
///         reader would force the next read to replay. Reads reach the source one at a time, in request order. The cache
///         does not own the source; a host drains it with <see cref="DrainAsync" /> before disposing the source. Members
///         may be called from any thread.
///     </para>
/// </remarks>
public sealed class ByteWindowCache
{
    /// <summary>The bytes in one window and the largest request: 64 KiB, the reader's largest read.</summary>
    public const int WindowBytes = AssetContentReader.MaximumReadBytes;

    /// <summary>The most windows kept in RAM.</summary>
    public const int MaximumWindows = 16;

    /// <summary>The most bytes kept in RAM: 16 windows of 64 KiB, 1 MiB.</summary>
    public const long MaximumBytes = (long)WindowBytes * MaximumWindows;

    /// <summary>On a forward-replay source, how many windows just behind the latest request are evicted last.</summary>
    public const int RetainedBehindWindows = 4;

    private readonly Lock _gate = new();

    /// <summary>The resident windows by window index, most recently used first.</summary>
    private readonly List<(long Index, byte[] Bytes)> _windows = new(MaximumWindows);

    private long _anchorFirst;
    private long _anchorLast;
    private long _generation;
    private Task _tail = Task.CompletedTask;

    /// <summary>Creates an empty cache over a source it does not own.</summary>
    /// <param name="source">The source to read; the caller keeps it alive until <see cref="DrainAsync" /> completes.</param>
    /// <exception cref="ArgumentNullException">The source is null.</exception>
    public ByteWindowCache(IByteSource source)
    {
        ArgumentNullException.ThrowIfNull(source);
        Source = source;
    }

    /// <summary>The source the windows come from.</summary>
    public IByteSource Source { get; }

    /// <summary>How many windows are resident, for tests.</summary>
    internal int ResidentWindows
    {
        get
        {
            lock (_gate)
            {
                return _windows.Count;
            }
        }
    }

    /// <summary>How many bytes the resident windows hold, for tests.</summary>
    internal long ResidentBytes
    {
        get
        {
            lock (_gate)
            {
                long total = 0;
                foreach (var window in _windows)
                {
                    total += window.Bytes.Length;
                }

                return total;
            }
        }
    }

    /// <summary>Whether the window holding an offset is resident, without changing its recency; for tests.</summary>
    /// <param name="offset">Any offset inside the window.</param>
    /// <returns>Whether the window is in RAM.</returns>
    internal bool IsResident(long offset)
    {
        lock (_gate)
        {
            return Find(offset / WindowBytes) >= 0;
        }
    }

    /// <summary>Gets bytes for the view's latest request, from RAM when every window they span is resident.</summary>
    /// <param name="offset">The first byte, from zero through the source length.</param>
    /// <param name="count">How many bytes, from zero through <see cref="WindowBytes" />.</param>
    /// <param name="cancellationToken">Cancels this request, including its wait behind earlier reads.</param>
    /// <returns>
    ///     A new array of min(count, Length - offset) bytes, or null when a later request superseded this one before
    ///     its bytes were ready. A request served from RAM completes synchronously.
    /// </returns>
    /// <exception cref="ArgumentOutOfRangeException">The offset or count is outside its range.</exception>
    /// <exception cref="IOException">The source returned fewer bytes than its length promised.</exception>
    /// <exception cref="OperationCanceledException">The call or the source was canceled.</exception>
    public ValueTask<byte[]?> ReadLatestAsync(long offset, int count, CancellationToken cancellationToken)
    {
        var length = Source.Length;
        ArgumentOutOfRangeException.ThrowIfNegative(offset);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(offset, length);
        ArgumentOutOfRangeException.ThrowIfNegative(count);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(count, WindowBytes);
        if (cancellationToken.IsCancellationRequested)
        {
            return ValueTask.FromCanceled<byte[]?>(cancellationToken);
        }

        var size = (int)Math.Min(count, length - offset);
        var first = offset / WindowBytes;
        var last = size == 0 ? first : (offset + size - 1) / WindowBytes;
        Task previous;
        TaskCompletionSource completion;
        long generation;
        lock (_gate)
        {
            generation = ++_generation;
            _anchorFirst = first;
            _anchorLast = last;
            if (size == 0)
            {
                return ValueTask.FromResult<byte[]?>(Array.Empty<byte>());
            }

            var resident = CopyIfResident(offset, size, first, last);
            if (resident is not null)
            {
                return ValueTask.FromResult<byte[]?>(resident);
            }

            previous = _tail;
            completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            _tail = completion.Task;
        }

        return new ValueTask<byte[]?>(
            LoadAsync(previous, completion, generation, offset, size, first, last, cancellationToken));
    }

    /// <summary>Supersedes every pending request and waits for the read in flight, if any, to finish.</summary>
    /// <returns>A task that completes when no read from this cache is running or queued; it never faults.</returns>
    /// <remarks>Later requests are still served; a host that retires the source stops making them first.</remarks>
    public Task DrainAsync()
    {
        lock (_gate)
        {
            _generation++;
            return _tail;
        }
    }

    /// <summary>
    ///     Waits behind earlier reads, reads each missing window while this request is still the latest, and copies the
    ///     requested bytes out of the windows.
    /// </summary>
    private async Task<byte[]?> LoadAsync(Task previous, TaskCompletionSource completion, long generation,
        long offset, int size, long first, long last, CancellationToken cancellationToken)
    {
        try
        {
            await previous.WaitAsync(cancellationToken).ConfigureAwait(false);
            var windows = new byte[(int)(last - first + 1)][];
            for (var index = first; index <= last; index++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                byte[]? window;
                lock (_gate)
                {
                    if (generation != _generation)
                    {
                        return null;
                    }

                    var position = Find(index);
                    window = position < 0 ? null : MoveToFront(position);
                }

                if (window is null)
                {
                    var start = index * WindowBytes;
                    window = new byte[(int)Math.Min(WindowBytes, Source.Length - start)];
                    var read = await Source.ReadAsync(start, window, cancellationToken).ConfigureAwait(false);
                    if (read != window.Length)
                    {
                        throw new IOException("The byte source returned fewer bytes than its length promised.");
                    }

                    lock (_gate)
                    {
                        Store(index, window);
                    }
                }

                windows[index - first] = window;
            }

            lock (_gate)
            {
                if (generation != _generation)
                {
                    return null;
                }
            }

            return Copy(windows, offset, size, first);
        }
        finally
        {
            // The next request may start only after this one's predecessor and this one's own read have finished.
            if (previous.IsCompleted)
            {
                completion.SetResult();
            }
            else
            {
                _ = ReleaseAfterAsync(previous, completion);
            }
        }
    }

    /// <summary>Completes a canceled request's place in the read order once the read ahead of it finishes.</summary>
    private static async Task ReleaseAfterAsync(Task previous, TaskCompletionSource completion)
    {
        await previous.ConfigureAwait(false);
        completion.SetResult();
    }

    /// <summary>Copies the requested bytes when every window they span is resident, marking those windows used.</summary>
    private byte[]? CopyIfResident(long offset, int size, long first, long last)
    {
        var windows = new byte[(int)(last - first + 1)][];
        for (var index = first; index <= last; index++)
        {
            var position = Find(index);
            if (position < 0)
            {
                return null;
            }

            windows[index - first] = _windows[position].Bytes;
        }

        for (var index = first; index <= last; index++)
        {
            MoveToFront(Find(index));
        }

        return Copy(windows, offset, size, first);
    }

    /// <summary>Copies a byte range out of consecutive windows that start with window <paramref name="first" />.</summary>
    private static byte[] Copy(byte[][] windows, long offset, int size, long first)
    {
        var result = new byte[size];
        var written = 0;
        var position = offset;
        while (written < size)
        {
            var window = windows[(int)((position / WindowBytes) - first)];
            var inside = (int)(position % WindowBytes);
            var take = Math.Min(size - written, window.Length - inside);
            window.AsSpan(inside, take).CopyTo(result.AsSpan(written));
            written += take;
            position += take;
        }

        return result;
    }

    /// <summary>The list position of a window, or -1; the caller holds the lock.</summary>
    private int Find(long index)
    {
        for (var position = 0; position < _windows.Count; position++)
        {
            if (_windows[position].Index == index)
            {
                return position;
            }
        }

        return -1;
    }

    /// <summary>Makes a resident window the most recently used and returns its bytes; the caller holds the lock.</summary>
    private byte[] MoveToFront(int position)
    {
        var window = _windows[position];
        _windows.RemoveAt(position);
        _windows.Insert(0, window);
        return window.Bytes;
    }

    /// <summary>Adds a window as the most recently used, evicting one first when the cache is full.</summary>
    private void Store(long index, byte[] bytes)
    {
        var existing = Find(index);
        if (existing >= 0)
        {
            _windows.RemoveAt(existing);
        }

        if (_windows.Count == MaximumWindows)
        {
            _windows.RemoveAt(Victim());
        }

        _windows.Insert(0, (index, bytes));
    }

    /// <summary>
    ///     The least recently used window, skipping on a forward-replay source the windows just behind and under the
    ///     latest request; the caller holds the lock.
    /// </summary>
    private int Victim()
    {
        if (Source.Access == ByteSourceAccess.ForwardReplay)
        {
            var low = _anchorFirst - RetainedBehindWindows;
            for (var position = _windows.Count - 1; position >= 0; position--)
            {
                var index = _windows[position].Index;
                if (index < low || index > _anchorLast)
                {
                    return position;
                }
            }
        }

        return _windows.Count - 1;
    }
}
