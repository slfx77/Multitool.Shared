namespace Slfx77.Multitool.Media.Tests;

/// <summary>Exposes sparse WAV segments, changing geometry and forward-only fragments without allocating sample bodies.</summary>
internal sealed class WaveContainerReaderTestStream : Stream
{
    private readonly (long Offset, byte[] Bytes)[] _segments;
    private bool _disposed;

    /// <summary>Provides one complete small fixture with the same observations as sparse input.</summary>
    /// <param name="bytes">The borrowed independent fixture bytes.</param>
    internal WaveContainerReaderTestStream(byte[] bytes) : this(bytes.Length, (0, bytes))
    {
    }

    /// <summary>Reports a large logical stream while retaining only explicit metadata and endpoint segments.</summary>
    /// <param name="length">The initial reported source length.</param>
    /// <param name="segments">Borrowed readable segments; unprovided ranges reject actual reads.</param>
    internal WaveContainerReaderTestStream(long length, params (long Offset, byte[] Bytes)[] segments)
    {
        ReportedLength = length;
        _segments = segments;
    }

    /// <summary>Gets or sets the reported geometry to model length changes during inspection.</summary>
    internal long ReportedLength { get; set; }

    /// <summary>Gets whether this fixture exposes seekable geometry.</summary>
    internal bool SupportsSeek { get; init; } = true;

    /// <summary>Gets whether Length can be queried independently of Position support.</summary>
    internal bool SupportsLength { get; init; } = true;

    /// <summary>Gets the maximum actual fragment returned by a successful read.</summary>
    internal int MaximumReadBytes { get; init; } = int.MaxValue;

    /// <summary>Gets an optional true EOF that may contradict reported Length.</summary>
    internal long? ActualEof { get; init; }

    /// <summary>Gets or sets a callback after successful reads or EOF observations.</summary>
    internal Action? AfterRead { get; set; }

    /// <summary>Gets or sets a callback after positioning, including cursor restoration.</summary>
    internal Action? AfterPosition { get; set; }

    /// <summary>Gets the observed cursor without pretending forward-only Position is supported.</summary>
    internal long Cursor { get; private set; }

    /// <summary>Gets actual fixture bytes read, excluding correctly skipped bodies.</summary>
    internal long BytesRead { get; private set; }

    /// <summary>Gets the largest buffer requested by the container reader.</summary>
    internal int MaximumRequestedBytes { get; private set; }

    /// <summary>Gets the count of actual EOF reads.</summary>
    internal int EofReads { get; private set; }

    /// <summary>Gets the number of source Length queries.</summary>
    internal int LengthQueries { get; private set; }

    /// <summary>Gets the number of source Position getter queries.</summary>
    internal int PositionQueries { get; private set; }

    /// <summary>Gets the number of distinct disposals.</summary>
    internal int Disposals { get; private set; }

    /// <summary>Gets whether fixture reading remains available.</summary>
    public override bool CanRead => !_disposed;

    /// <summary>Gets whether seekable geometry is implemented.</summary>
    public override bool CanSeek => SupportsSeek && !_disposed;

    /// <summary>Gets false because the original fixture is immutable through this stream.</summary>
    public override bool CanWrite => false;

    /// <summary>Gets observed reported Length or rejects unsupported queries.</summary>
    public override long Length
    {
        get
        {
            LengthQueries++;
            if (!SupportsSeek || !SupportsLength)
            {
                throw new NotSupportedException();
            }

            return ReportedLength;
        }
    }

    /// <summary>Gets or updates observed positioning, rejecting forward-only access.</summary>
    public override long Position
    {
        get
        {
            PositionQueries++;
            if (!SupportsSeek)
            {
                throw new NotSupportedException();
            }

            return Cursor;
        }
        set
        {
            if (!SupportsSeek)
            {
                throw new NotSupportedException();
            }

            ArgumentOutOfRangeException.ThrowIfNegative(value);
            Cursor = value;
            AfterPosition?.Invoke();
        }
    }

    /// <summary>Reads only declared segments in bounded fragments; unallocated sample bodies must be skipped.</summary>
    /// <param name="buffer">The reader's fixed working-buffer slice.</param>
    /// <param name="cancellationToken">The caller's original token.</param>
    /// <returns>Actual read bytes or EOF; unsupported body reads fail explicitly.</returns>
    public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        cancellationToken.ThrowIfCancellationRequested();
        MaximumRequestedBytes = Math.Max(MaximumRequestedBytes, buffer.Length);
        var end = ActualEof ?? ReportedLength;
        if (Cursor >= end)
        {
            EofReads++;
            AfterRead?.Invoke();
            return ValueTask.FromResult(0);
        }

        foreach (var segment in _segments)
        {
            if (Cursor < segment.Offset || Cursor - segment.Offset >= segment.Bytes.Length)
            {
                continue;
            }

            var index = (int)(Cursor - segment.Offset);
            var count = (int)Math.Min(end - Cursor,
                Math.Min(segment.Bytes.Length - index, Math.Min(buffer.Length, MaximumReadBytes)));
            segment.Bytes.AsMemory(index, count).CopyTo(buffer);
            Cursor += count;
            BytesRead += count;
            AfterRead?.Invoke();
            return ValueTask.FromResult(count);
        }

        throw new InvalidOperationException("Inspection read an unallocated sparse sample or suffix body.");
    }

    /// <summary>Rejects accidental synchronous reading.</summary>
    /// <param name="buffer">The unsupported destination.</param>
    /// <param name="offset">The unsupported destination start.</param>
    /// <param name="count">The unsupported request length.</param>
    /// <returns>Never returns a read result.</returns>
    public override int Read(byte[] buffer, int offset, int count)
    {
        throw new NotSupportedException();
    }

    /// <summary>Moves the same observed cursor using explicit seek origins.</summary>
    /// <param name="offset">The requested displacement.</param>
    /// <param name="origin">The requested source origin.</param>
    /// <returns>The new observed position.</returns>
    public override long Seek(long offset, SeekOrigin origin)
    {
        Position = origin switch
        {
            SeekOrigin.Begin => offset,
            SeekOrigin.Current => checked(Cursor + offset),
            SeekOrigin.End => checked(ReportedLength + offset),
            _ => throw new ArgumentOutOfRangeException(nameof(origin))
        };
        return Position;
    }

    /// <summary>Rejects flushing on this input-only fixture.</summary>
    public override void Flush()
    {
        throw new NotSupportedException();
    }

    /// <summary>Rejects source resizing.</summary>
    /// <param name="value">The unsupported requested size.</param>
    public override void SetLength(long value)
    {
        throw new NotSupportedException();
    }

    /// <summary>Rejects writes to borrowed fixture bytes.</summary>
    /// <param name="buffer">The unsupported bytes.</param>
    /// <param name="offset">The unsupported source offset.</param>
    /// <param name="count">The unsupported byte count.</param>
    public override void Write(byte[] buffer, int offset, int count)
    {
        throw new NotSupportedException();
    }

    /// <summary>Records one distinct disposal without releasing the borrowed fixture arrays.</summary>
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
