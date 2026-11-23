namespace Slfx77.Multitool.Media.Discs;

/// <summary>Exposes one exact ISO9660 payload through an independent cursor and one reusable sector buffer.</summary>
/// <remarks>The owning archive source must remain open. Reads, seeks, and disposal on this instance must not overlap.</remarks>
internal sealed class DiscImageEntryStream : Stream
{
    /// <summary>The number of file bytes carried by a CD filesystem sector.</summary>
    private const int UserDataSize = 2048;

    /// <summary>The first logical block belonging to the entry.</summary>
    private readonly long _firstSector;

    /// <summary>The exact declared payload length, excluding final-sector padding.</summary>
    private readonly long _length;

    /// <summary>The shared reader whose underlying image remains owned by the archive source.</summary>
    private readonly DiscSectorReader _reader;

    /// <summary>The sole reusable buffer for the current sector's payload.</summary>
    private readonly byte[] _sector = new byte[UserDataSize];

    /// <summary>The cancellation token retained throughout this entry's lifetime.</summary>
    private readonly CancellationToken _sourceCancellation;

    /// <summary>The entry-relative sector currently cached, or minus one before the first read.</summary>
    private long _cachedSector = -1;

    /// <summary>Whether this view has been disposed without releasing the archive source.</summary>
    private bool _disposed;

    /// <summary>The independent payload-relative cursor.</summary>
    private long _position;

    /// <summary>Validates the entire declared extent before borrowing its sector reader.</summary>
    /// <param name="reader">The image reader owned by the surrounding source.</param>
    /// <param name="firstSector">The payload's zero-based logical block address.</param>
    /// <param name="length">The exact byte length, excluding sector padding.</param>
    /// <param name="token">Cancellation retained through reads and seeks.</param>
    /// <exception cref="InvalidDataException">The declared extent is outside the retained image.</exception>
    internal DiscImageEntryStream(DiscSectorReader reader, long firstSector, long length, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(reader);
        ArgumentOutOfRangeException.ThrowIfNegative(firstSector);
        ArgumentOutOfRangeException.ThrowIfNegative(length);
        token.ThrowIfCancellationRequested();
        var sectorCount = length / UserDataSize + (length % UserDataSize == 0 ? 0 : 1);
        if (firstSector > reader.SectorCount || sectorCount > reader.SectorCount - firstSector)
        {
            throw new InvalidDataException("The file extent lies outside the disc image.");
        }

        _reader = reader;
        _firstSector = firstSector;
        _length = length;
        _sourceCancellation = token;
    }

    /// <summary>Gets whether this entry view remains readable.</summary>
    public override bool CanRead => !_disposed;

    /// <summary>Gets whether this entry's independent cursor remains seekable.</summary>
    public override bool CanSeek => !_disposed;

    /// <summary>Gets false because disc payloads cannot be modified.</summary>
    public override bool CanWrite => false;

    /// <summary>Gets the declared byte length without reading the payload.</summary>
    public override long Length
    {
        get
        {
            ThrowIfDisposed();
            return _length;
        }
    }

    /// <summary>Gets or sets the independent cursor within the declared payload.</summary>
    public override long Position
    {
        get
        {
            ThrowIfDisposed();
            return _position;
        }
        set
        {
            CheckRead(default);
            if (value < 0 || value > _length)
            {
                throw new ArgumentOutOfRangeException(nameof(value), value, "The cursor must remain within the entry.");
            }

            _position = value;
        }
    }

    /// <summary>Reads a validated array segment under the entry's retained cancellation token.</summary>
    public override int Read(byte[] buffer, int offset, int count)
    {
        ValidateBufferArguments(buffer, offset, count);
        return Read(buffer.AsSpan(offset, count));
    }

    /// <summary>Reads payload bytes through the reusable sector cache without returning sector padding.</summary>
    public override int Read(Span<byte> buffer)
    {
        return ReadCore(buffer, default);
    }

    /// <summary>Reads one byte without allocating a temporary array.</summary>
    public override int ReadByte()
    {
        Span<byte> value = stackalloc byte[1];
        return Read(value) == 0 ? -1 : value[0];
    }

    /// <summary>Reads an array segment with both retained and per-call cancellation.</summary>
    public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
    {
        ValidateBufferArguments(buffer, offset, count);
        return ReadAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();
    }

    /// <summary>Completes bounded sector reads synchronously without allocating buffers or linked cancellation sources.</summary>
    public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
    {
        try
        {
            return ValueTask.FromResult(ReadCore(buffer.Span, cancellationToken));
        }
        catch (OperationCanceledException exception)
        {
            return ValueTask.FromCanceled<int>(exception.CancellationToken);
        }
        catch (Exception exception) when (exception is IOException or ObjectDisposedException)
        {
            return ValueTask.FromException<int>(exception);
        }
    }

    /// <summary>Copies only declared payload bytes, checking both cancellation tokens at every sector boundary.</summary>
    private int ReadCore(Span<byte> buffer, CancellationToken cancellationToken)
    {
        CheckRead(cancellationToken);
        var requested = (int)Math.Min(buffer.Length, _length - _position);
        var read = 0;
        while (read < requested)
        {
            CheckRead(cancellationToken);
            var sectorIndex = _position / UserDataSize;
            if (_cachedSector != sectorIndex)
            {
                _cachedSector = -1;
                _reader.Read(_firstSector + sectorIndex, _sector, _sourceCancellation);
                _cachedSector = sectorIndex;
            }

            CheckRead(cancellationToken);
            var sectorOffset = (int)(_position % UserDataSize);
            var take = Math.Min(requested - read, UserDataSize - sectorOffset);
            _sector.AsSpan(sectorOffset, take).CopyTo(buffer[read..]);
            _position += take;
            read += take;
        }

        CheckRead(cancellationToken);
        return read;
    }

    /// <summary>Moves this cursor within the exact payload, with checked arithmetic for long offsets.</summary>
    public override long Seek(long offset, SeekOrigin origin)
    {
        CheckRead(default);
        var basis = origin switch
        {
            SeekOrigin.Begin => 0,
            SeekOrigin.Current => _position,
            SeekOrigin.End => _length,
            _ => throw new ArgumentOutOfRangeException(nameof(origin), origin, "Unknown seek origin.")
        };
        long position;
        try
        {
            position = checked(basis + offset);
        }
        catch (OverflowException exception)
        {
            throw new IOException("The seek position exceeds the supported range.", exception);
        }

        if (position < 0 || position > _length)
        {
            throw new IOException("The seek position lies outside the entry.");
        }

        _position = position;
        return position;
    }

    /// <summary>Performs no I/O because this read-only view has no output buffer.</summary>
    public override void Flush()
    {
        ThrowIfDisposed();
    }

    /// <summary>Rejects changes to the declared payload length.</summary>
    public override void SetLength(long value)
    {
        throw new NotSupportedException("Disc image entry streams are read-only.");
    }

    /// <summary>Rejects modifications through an array segment.</summary>
    public override void Write(byte[] buffer, int offset, int count)
    {
        throw new NotSupportedException("Disc image entry streams are read-only.");
    }

    /// <summary>Rejects modifications through a span without allocating a fallback buffer.</summary>
    public override void Write(ReadOnlySpan<byte> buffer)
    {
        throw new NotSupportedException("Disc image entry streams are read-only.");
    }

    /// <summary>Rejects modifications of a single byte.</summary>
    public override void WriteByte(byte value)
    {
        throw new NotSupportedException("Disc image entry streams are read-only.");
    }

    /// <summary>Rejects asynchronous modifications through an array segment.</summary>
    public override Task WriteAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
    {
        throw new NotSupportedException("Disc image entry streams are read-only.");
    }

    /// <summary>Rejects asynchronous modifications through memory.</summary>
    public override ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default)
    {
        throw new NotSupportedException("Disc image entry streams are read-only.");
    }

    /// <summary>Retires this cursor without closing or draining the borrowed image.</summary>
    protected override void Dispose(bool disposing)
    {
        _disposed = true;
        base.Dispose(disposing);
    }

    /// <summary>Checks the view's lifetime and both cancellation scopes, including empty and EOF reads.</summary>
    private void CheckRead(CancellationToken cancellationToken)
    {
        ThrowIfDisposed();
        _sourceCancellation.ThrowIfCancellationRequested();
        cancellationToken.ThrowIfCancellationRequested();
    }

    /// <summary>Rejects operations after this entry view has been retired.</summary>
    private void ThrowIfDisposed()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
    }
}
