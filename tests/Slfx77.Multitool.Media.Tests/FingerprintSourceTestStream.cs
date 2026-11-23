namespace Slfx77.Multitool.Media.Tests;

/// <summary>Provides sparse, fragmented, mutable, and failing source behavior without allocating its declared extent.</summary>
internal sealed class FingerprintSourceTestStream : Stream
{
    private long _position;

    /// <summary>Gets or sets the declared source extent, independently of storage allocation.</summary>
    public long DeclaredLength { get; set; } = 8;

    /// <summary>Gets or sets the maximum source fragment returned per read.</summary>
    public int FragmentBytes { get; set; } = int.MaxValue;

    /// <summary>Gets or sets a byte adjustment used to mutate subsequent observed data.</summary>
    public byte Adjustment { get; set; }

    /// <summary>Gets or sets the exception thrown before a payload read.</summary>
    public Exception? ReadFailure { get; set; }

    /// <summary>Gets or sets the exception thrown before a seek.</summary>
    public Exception? SeekFailure { get; set; }

    /// <summary>Gets or sets the exception thrown when obtaining source length.</summary>
    public Exception? LengthFailure { get; set; }

    /// <summary>Gets or sets the exception thrown when obtaining source position.</summary>
    public Exception? PositionFailure { get; set; }

    /// <summary>Gets or sets the exception thrown while disposing the source.</summary>
    public Exception? DisposeFailure { get; set; }

    /// <summary>Gets or sets a token source canceled after a successful underlying read.</summary>
    public CancellationTokenSource? CancelAfterRead { get; set; }

    /// <summary>Gets the total number of underlying read calls.</summary>
    public int Reads { get; private set; }

    /// <summary>Gets the largest requested read buffer, independently of returned fragment size.</summary>
    public int MaximumReadRequest { get; private set; }

    /// <summary>Gets the total successful payload bytes read.</summary>
    public long BytesRead { get; private set; }

    /// <summary>Gets how many times source disposal was requested.</summary>
    public int Disposals { get; private set; }

    /// <summary>Gets how many owning close attempts completed instead of retaining this source after failure.</summary>
    public int SuccessfulDisposals { get; private set; }

    /// <summary>Gets or sets whether this fixture advertises seek support.</summary>
    public bool Seekable { get; set; } = true;

    /// <summary>Gets whether the fixture has not been disposed.</summary>
    public override bool CanRead => SuccessfulDisposals == 0;

    /// <summary>Gets whether this open fixture advertises seek support.</summary>
    public override bool CanSeek => Seekable && SuccessfulDisposals == 0;

    /// <summary>Gets false because writes are unnecessary for fixture mutation.</summary>
    public override bool CanWrite => false;

    /// <summary>Returns the declared length or the configured exact exception.</summary>
    public override long Length => LengthFailure is null ? DeclaredLength : throw LengthFailure;

    /// <summary>Gets or sets the synthetic cursor without allocating source storage.</summary>
    public override long Position
    {
        get => PositionFailure is null ? _position : throw PositionFailure;
        set => _position = value;
    }

    /// <summary>Reads a validated array segment through the synthetic span implementation.</summary>
    /// <param name="buffer">Destination array.</param>
    /// <param name="offset">Destination start.</param>
    /// <param name="count">Maximum requested bytes.</param>
    /// <returns>The synthetic fragment length.</returns>
    public override int Read(byte[] buffer, int offset, int count)
    {
        return Read(buffer.AsSpan(offset, count));
    }

    /// <summary>Generates only the requested fragment from its absolute offset and current mutation value.</summary>
    /// <param name="buffer">Bounded destination span.</param>
    /// <returns>The bytes generated, including zero at the declared end.</returns>
    public override int Read(Span<byte> buffer)
    {
        Reads++;
        MaximumReadRequest = Math.Max(MaximumReadRequest, buffer.Length);
        if (ReadFailure is not null)
        {
            throw ReadFailure;
        }

        var count = (int)Math.Min(Math.Min(buffer.Length, FragmentBytes), Math.Max(0, DeclaredLength - _position));
        for (var index = 0; index < count; index++)
        {
            buffer[index] = (byte)((_position + index + Adjustment) % 251);
        }

        _position += count;
        BytesRead += count;
        CancelAfterRead?.Cancel();
        return count;
    }

    /// <summary>Performs one immediately completed cancellable synthetic read.</summary>
    /// <param name="buffer">Bounded destination.</param>
    /// <param name="cancellationToken">Canceled before touching the synthetic input.</param>
    /// <returns>The completed actual read count.</returns>
    public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return ValueTask.FromResult(Read(buffer.Span));
    }

    /// <summary>Moves the synthetic cursor or throws the configured exact seek exception.</summary>
    /// <param name="offset">Cursor displacement.</param>
    /// <param name="origin">Displacement origin.</param>
    /// <returns>The resulting cursor.</returns>
    public override long Seek(long offset, SeekOrigin origin)
    {
        if (SeekFailure is not null)
        {
            throw SeekFailure;
        }

        _position = checked(offset + origin switch
        {
            SeekOrigin.Begin => 0,
            SeekOrigin.Current => _position,
            SeekOrigin.End => DeclaredLength,
            _ => throw new ArgumentOutOfRangeException(nameof(origin))
        });
        return _position;
    }

    /// <summary>Does nothing because no writes are buffered.</summary>
    public override void Flush()
    {
    }

    /// <summary>Rejects changing length through the stream API.</summary>
    /// <param name="value">Unsupported length.</param>
    public override void SetLength(long value)
    {
        throw new NotSupportedException();
    }

    /// <summary>Rejects writes; test mutations use the adjustment property.</summary>
    /// <param name="buffer">Unsupported bytes.</param>
    /// <param name="offset">Unsupported offset.</param>
    /// <param name="count">Unsupported count.</param>
    public override void Write(byte[] buffer, int offset, int count)
    {
        throw new NotSupportedException();
    }

    /// <summary>Counts actual ownership cleanup, even when configured disposal fails.</summary>
    /// <param name="disposing">Whether explicit managed cleanup was requested.</param>
    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            Disposals++;
            if (DisposeFailure is not null)
            {
                throw DisposeFailure;
            }
        }

        base.Dispose(disposing);
        if (disposing)
        {
            SuccessfulDisposals++;
        }
    }
}
