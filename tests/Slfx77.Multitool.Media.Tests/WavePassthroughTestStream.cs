namespace Slfx77.Multitool.Media.Tests;

/// <summary>Supplies fragmented forward-only fixture bytes while observing bounds, EOF and borrowed lifetime.</summary>
internal sealed class WavePassthroughTestStream : Stream
{
    private readonly byte[] _bytes;
    private readonly int _fragment;
    private bool _disposed;

    /// <summary>Borrows fixture bytes without providing length, position or seeking.</summary>
    /// <param name="bytes">The independent original fixture payload.</param>
    /// <param name="fragment">Maximum bytes returned by one successful read.</param>
    internal WavePassthroughTestStream(byte[] bytes, int fragment = int.MaxValue)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(fragment);
        _bytes = bytes;
        _fragment = fragment;
    }

    /// <summary>Gets the largest read buffer requested by the producer.</summary>
    internal int MaximumRequested { get; private set; }

    /// <summary>Gets the total source bytes consumed exactly once.</summary>
    internal int BytesRead { get; private set; }

    /// <summary>Gets the number of actual EOF observations.</summary>
    internal int EofReads { get; private set; }

    /// <summary>Gets the number of distinct source disposals.</summary>
    internal int Disposals { get; private set; }

    /// <summary>Gets or sets an optional callback after a successful read, including EOF.</summary>
    internal Action? AfterRead { get; set; }

    /// <summary>Gets or sets the exact transport exception injected at the chosen byte boundary.</summary>
    internal IOException? ReadFailure { get; set; }

    /// <summary>Gets or sets the consumed-byte boundary after which the next read fails.</summary>
    internal int FailureAfterBytes { get; set; } = int.MaxValue;

    /// <summary>Gets whether the borrowed test source is still open.</summary>
    public override bool CanRead => !_disposed;

    /// <summary>Gets false because this fixture exercises forward-only input.</summary>
    public override bool CanSeek => false;

    /// <summary>Gets false because source mutation is unsupported.</summary>
    public override bool CanWrite => false;

    /// <summary>Rejects length queries so tests detect accidental full-source geometry requirements.</summary>
    public override long Length => throw new NotSupportedException();

    /// <summary>Rejects cursor queries and updates so only sequential reads are possible.</summary>
    public override long Position
    {
        get => throw new NotSupportedException();
        set => throw new NotSupportedException();
    }

    /// <summary>Reads the requested array range using the same observed fragmented source cursor.</summary>
    /// <param name="buffer">The caller's working buffer.</param>
    /// <param name="offset">The first writable position.</param>
    /// <param name="count">Maximum requested bytes.</param>
    /// <returns>Actual source bytes returned.</returns>
    public override int Read(byte[] buffer, int offset, int count)
    {
        return Read(buffer.AsSpan(offset, count));
    }

    /// <summary>Returns one independent fragment or the original injected failure without seeking or copying the source.</summary>
    /// <param name="buffer">The caller's bounded output span.</param>
    /// <returns>Actual returned bytes, or zero at EOF.</returns>
    public override int Read(Span<byte> buffer)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        MaximumRequested = Math.Max(MaximumRequested, buffer.Length);
        if (BytesRead >= FailureAfterBytes && ReadFailure is { } failure)
        {
            throw failure;
        }

        var count = Math.Min(Math.Min(buffer.Length, _fragment), _bytes.Length - BytesRead);
        _bytes.AsSpan(BytesRead, count).CopyTo(buffer);
        BytesRead += count;
        if (count == 0)
        {
            EofReads++;
        }

        AfterRead?.Invoke();
        return count;
    }

    /// <summary>Honors cancellation before returning the same fragmented bytes used by synchronous reads.</summary>
    /// <param name="buffer">The caller's bounded output memory.</param>
    /// <param name="cancellationToken">The operation's original cancellation token.</param>
    /// <returns>The observed source read result without background work.</returns>
    public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return ValueTask.FromResult(Read(buffer.Span));
    }

    /// <summary>Rejects flushing because this is an input-only fixture.</summary>
    public override void Flush()
    {
        throw new NotSupportedException();
    }

    /// <summary>Rejects seeking to keep bounded forward-only behavior observable.</summary>
    /// <param name="offset">The unsupported requested offset.</param>
    /// <param name="origin">The unsupported requested origin.</param>
    /// <returns>Never returns a cursor.</returns>
    public override long Seek(long offset, SeekOrigin origin)
    {
        throw new NotSupportedException();
    }

    /// <summary>Rejects source resizing.</summary>
    /// <param name="value">The unsupported requested length.</param>
    public override void SetLength(long value)
    {
        throw new NotSupportedException();
    }

    /// <summary>Rejects source writes.</summary>
    /// <param name="buffer">The unsupported input bytes.</param>
    /// <param name="offset">The unsupported start offset.</param>
    /// <param name="count">The unsupported write count.</param>
    public override void Write(byte[] buffer, int offset, int count)
    {
        throw new NotSupportedException();
    }

    /// <summary>Records source release once without modifying the independent fixture bytes.</summary>
    /// <param name="disposing">Whether managed disposal was requested.</param>
    protected override void Dispose(bool disposing)
    {
        if (!_disposed)
        {
            _disposed = true;
            Disposals++;
        }

        base.Dispose(disposing);
    }
}
