namespace Slfx77.Multitool.Media.Discs;

/// <summary>Exposes a validated fragmented FAT12 file through an independent, bounded read-only cursor.</summary>
/// <remarks>Reads, seeks and disposal on this instance must not overlap; separate entry streams are independent.</remarks>
internal sealed class Fat12EntryStream : Stream
{
    /// <summary>The validated immutable cluster map owned by the catalog.</summary>
    private readonly int[] _clusters;

    /// <summary>The image owner borrowed for this view's lifetime.</summary>
    private readonly Fat12Image _image;

    /// <summary>The exact declared byte length, excluding allocation slack.</summary>
    private readonly long _length;

    /// <summary>The cancellation scope retained from OpenEntry.</summary>
    private readonly CancellationToken _sourceCancellation;

    /// <summary>Whether this view has been retired without closing the image.</summary>
    private bool _disposed;

    /// <summary>The view's independent byte position.</summary>
    private long _position;

    /// <summary>Borrows a catalog-validated chain without copying or reopening the image.</summary>
    internal Fat12EntryStream(Fat12Image image, int[] clusters, long length, CancellationToken token)
    {
        _image = image;
        _clusters = clusters;
        _length = length;
        _sourceCancellation = token;
    }

    /// <summary>Gets whether both this cursor and its image owner remain readable.</summary>
    public override bool CanRead => !_disposed && !_image.IsDisposed;

    /// <summary>Gets whether this cursor can still seek within its declared payload.</summary>
    public override bool CanSeek => CanRead;

    /// <summary>Gets false because this view cannot modify the image.</summary>
    public override bool CanWrite => false;

    /// <summary>Gets the exact declared payload size.</summary>
    public override long Length
    {
        get
        {
            ThrowIfDisposed();
            return _length;
        }
    }

    /// <summary>Gets or sets the byte position within the declared payload.</summary>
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

    /// <summary>Reads a validated array segment under the retained cancellation scope.</summary>
    public override int Read(byte[] buffer, int offset, int count)
    {
        ValidateBufferArguments(buffer, offset, count);
        return Read(buffer.AsSpan(offset, count));
    }

    /// <summary>Reads exact file bytes across any fragmented clusters.</summary>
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

    /// <summary>Reads an array segment using both retained and per-call cancellation.</summary>
    public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
    {
        ValidateBufferArguments(buffer, offset, count);
        return ReadAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();
    }

    /// <summary>Performs bounded synchronous image reads without allocating a full payload or linked token source.</summary>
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
        catch (Exception exception) when (exception is IOException or InvalidDataException or ObjectDisposedException)
        {
            return ValueTask.FromException<int>(exception);
        }
    }

    /// <summary>Stops exactly at the declared length, checking both cancellation scopes between physical reads.</summary>
    private int ReadCore(Span<byte> buffer, CancellationToken cancellationToken)
    {
        CheckRead(cancellationToken);
        var requested = (int)Math.Min(buffer.Length, _length - _position);
        var read = 0;
        while (read < requested)
        {
            CheckRead(cancellationToken);
            var count = _image.Read(_clusters, _position, buffer.Slice(read, requested - read),
                _sourceCancellation, cancellationToken);
            _position += count;
            read += count;
        }

        CheckRead(cancellationToken);
        return read;
    }

    /// <summary>Moves within the exact payload using checked byte-position arithmetic.</summary>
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

    /// <summary>Rejects payload size changes.</summary>
    public override void SetLength(long value)
    {
        throw new NotSupportedException("FAT12 entry streams are read-only.");
    }

    /// <summary>Rejects writes through array segments.</summary>
    public override void Write(byte[] buffer, int offset, int count)
    {
        throw new NotSupportedException("FAT12 entry streams are read-only.");
    }

    /// <summary>Rejects writes through spans.</summary>
    public override void Write(ReadOnlySpan<byte> buffer)
    {
        throw new NotSupportedException("FAT12 entry streams are read-only.");
    }

    /// <summary>Rejects single-byte writes.</summary>
    public override void WriteByte(byte value)
    {
        throw new NotSupportedException("FAT12 entry streams are read-only.");
    }

    /// <summary>Rejects asynchronous array writes.</summary>
    public override Task WriteAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
    {
        throw new NotSupportedException("FAT12 entry streams are read-only.");
    }

    /// <summary>Rejects asynchronous memory writes.</summary>
    public override ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default)
    {
        throw new NotSupportedException("FAT12 entry streams are read-only.");
    }

    /// <summary>Retires this cursor without disposing the borrowed image.</summary>
    protected override void Dispose(bool disposing)
    {
        _disposed = true;
        base.Dispose(disposing);
    }

    /// <summary>Checks both lifetimes and cancellation scopes, even for empty and EOF reads.</summary>
    private void CheckRead(CancellationToken token)
    {
        ThrowIfDisposed();
        _sourceCancellation.ThrowIfCancellationRequested();
        token.ThrowIfCancellationRequested();
    }

    /// <summary>Rejects operations on either a retired cursor or retired image owner.</summary>
    private void ThrowIfDisposed()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        _image.ThrowIfDisposed();
    }
}
