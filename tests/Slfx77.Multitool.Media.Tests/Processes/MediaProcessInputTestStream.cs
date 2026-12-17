namespace Slfx77.Multitool.Media.Tests.Processes;

/// <summary>Records bounded reads and copy failures, optionally rejecting all seek and length operations.</summary>
internal sealed class MediaProcessInputTestStream : Stream
{
    private readonly bool _canRead;
    private readonly bool _canSeek;
    private readonly MemoryStream _input;
    private readonly int _maximumRead;

    /// <summary>Wraps deterministic fixture bytes with optional short reads and declared capability restrictions.</summary>
    /// <param name="bytes">Fixture payload, borrowed by the memory stream.</param>
    /// <param name="maximumRead">Largest actual read returned, independent of the requested size.</param>
    /// <param name="canRead">Declared input readability.</param>
    /// <param name="canSeek">Whether seeking, Length and Position are available; false represents an unknown-length stream.</param>
    public MediaProcessInputTestStream(byte[] bytes, int maximumRead = int.MaxValue,
        bool canRead = true, bool canSeek = true)
    {
        _input = new MemoryStream(bytes, false);
        _maximumRead = maximumRead;
        _canRead = canRead;
        _canSeek = canSeek;
    }

    /// <summary>Gets the largest asynchronous read request seen by this fixture.</summary>
    public int MaximumRequested { get; private set; }

    /// <summary>Gets the number of bytes consumed by asynchronous reads.</summary>
    public long BytesRead { get; private set; }

    /// <summary>Gets whether a caller disposed the borrowed stream.</summary>
    public bool WasDisposed { get; private set; }

    /// <summary>Gets or sets a callback after each asynchronous read, including end of stream.</summary>
    public Action? AfterRead { get; set; }

    /// <summary>Gets the configured read capability while the fixture remains open.</summary>
    public override bool CanRead => _canRead && !WasDisposed;

    /// <summary>Gets the configured seek capability while the fixture remains open.</summary>
    public override bool CanSeek => _canSeek && !WasDisposed;

    /// <summary>Gets false because copying must not write into the borrowed source.</summary>
    public override bool CanWrite => false;

    /// <summary>Gets the fixture's complete byte length only when seeking is supported.</summary>
    /// <exception cref="NotSupportedException">This fixture represents an unknown-length forward-only source.</exception>
    public override long Length => _canSeek ? _input.Length : throw new NotSupportedException();

    /// <summary>Gets or sets the underlying fixture position only when seeking is supported.</summary>
    /// <exception cref="NotSupportedException">This fixture represents a forward-only source.</exception>
    public override long Position
    {
        /// <summary>Gets the position advanced by reads, rejecting forward-only fixtures.</summary>
        get => _canSeek ? _input.Position : throw new NotSupportedException();
        /// <summary>Sets an explicit starting or verification position, rejecting forward-only fixtures.</summary>
        set
        {
            if (!_canSeek)
            {
                throw new NotSupportedException();
            }

            _input.Position = value;
        }
    }

    /// <summary>Records a request and returns at most the fixture's configured short-read size.</summary>
    /// <param name="buffer">Destination supplied by production copying.</param>
    /// <param name="cancellationToken">The request token, checked before reading.</param>
    /// <returns>The bytes read, or a synchronous injected failure from AfterRead.</returns>
    public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        MaximumRequested = Math.Max(MaximumRequested, buffer.Length);
        var read = _input.Read(buffer.Span[..Math.Min(buffer.Length, _maximumRead)]);
        BytesRead += read;
        AfterRead?.Invoke();
        return ValueTask.FromResult(read);
    }

    /// <summary>Supports explicit caller reads independently from production's asynchronous accounting.</summary>
    /// <param name="buffer">Destination bytes.</param>
    /// <param name="offset">Destination offset.</param>
    /// <param name="count">Maximum requested bytes.</param>
    /// <returns>The fixture bytes read.</returns>
    public override int Read(byte[] buffer, int offset, int count)
    {
        return _input.Read(buffer, offset, count);
    }

    /// <summary>Moves the fixture position for caller ownership checks.</summary>
    /// <param name="offset">Position delta or absolute position.</param>
    /// <param name="origin">Seek reference.</param>
    /// <returns>The resulting position.</returns>
    /// <exception cref="NotSupportedException">This fixture represents a forward-only source.</exception>
    public override long Seek(long offset, SeekOrigin origin)
    {
        if (!_canSeek)
        {
            throw new NotSupportedException();
        }

        return _input.Seek(offset, origin);
    }

    /// <summary>Does nothing because the fixture is read-only.</summary>
    public override void Flush()
    {
    }

    /// <summary>Rejects changing the borrowed fixture payload.</summary>
    /// <param name="value">Requested byte length.</param>
    /// <exception cref="NotSupportedException">Always thrown.</exception>
    public override void SetLength(long value)
    {
        throw new NotSupportedException();
    }

    /// <summary>Rejects writing into the borrowed fixture payload.</summary>
    /// <param name="buffer">Source bytes.</param>
    /// <param name="offset">Source offset.</param>
    /// <param name="count">Requested byte count.</param>
    /// <exception cref="NotSupportedException">Always thrown.</exception>
    public override void Write(byte[] buffer, int offset, int count)
    {
        throw new NotSupportedException();
    }

    /// <summary>Records caller disposal and releases the memory stream.</summary>
    /// <param name="disposing">Whether managed resources should be released.</param>
    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            WasDisposed = true;
            _input.Dispose();
        }

        base.Dispose(disposing);
    }
}
