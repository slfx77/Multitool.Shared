using System.Buffers.Binary;
using System.Security.Cryptography;

namespace Slfx77.Multitool.Media.IO;

/// <summary>Hashes bounded read observations before returning borrowed decoder buffers to their caller.</summary>
/// <remarks>One caller serializes cursor access, parent transcript access, and disposal, including asynchronous reads.</remarks>
internal sealed class SourceReadObservationStream : Stream
{
    private const int HashChunkBytes = 64 * 1024;
    private readonly CancellationToken _cancellationToken;
    private readonly byte[]? _identity;
    private readonly long _knownLength;
    private readonly bool _leaveOpen;
    private readonly SourceReadFingerprint _owner;
    private readonly bool _sequential;
    private readonly Stream _source;
    private bool _disposeStarted;
    private bool _disposed;
    private IncrementalHash? _hash;
    private long _sequentialPosition;

    /// <summary>Captures source geometry and creates a bounded incremental hash without reading payload bytes.</summary>
    /// <param name="owner">Serialized parent transcript, retained until this observer closes.</param>
    /// <param name="source">Readable input with an exclusively borrowed cursor.</param>
    /// <param name="identity">Encoded identity, or null when the transcript is unavailable.</param>
    /// <param name="leaveOpen">Whether source disposal remains the caller's responsibility.</param>
    /// <param name="knownLength">Captured extent required for forward-only observation, or checked against seekable input.</param>
    /// <param name="cancellationToken">Parent token used for IO and bounded hashing checks.</param>
    internal SourceReadObservationStream(SourceReadFingerprint owner, Stream source, byte[]? identity,
        bool leaveOpen, long? knownLength, CancellationToken cancellationToken)
    {
        _sequential = !source.CanSeek;
        var length = _sequential ? knownLength!.Value : source.Length;
        var position = _sequential ? 0 : source.Position;
        if (knownLength is { } expected && length != expected)
        {
            throw new IOException("The observed source length differs from its captured extent.");
        }

        _knownLength = length;
        owner.CheckObservationLifetime();
        _owner = owner;
        _source = source;
        _identity = identity;
        _leaveOpen = leaveOpen;
        _cancellationToken = cancellationToken;
        if (identity is null)
        {
            return;
        }

        _hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        try
        {
            _hash.AppendData(_sequential
                ? "Multitool.SourceSequentialReadObservation.v1\0"u8
                : "Multitool.SourceReadObservation.v1\0"u8);
            Span<byte> geometry = stackalloc byte[16];
            BinaryPrimitives.WriteInt64LittleEndian(geometry, length);
            BinaryPrimitives.WriteInt64LittleEndian(geometry[8..], position);
            _hash.AppendData(geometry);
        }
        catch
        {
            _hash.Dispose();
            _hash = null;
            throw;
        }
    }

    /// <summary>Gets whether this observer remains open for reading.</summary>
    public override bool CanRead => !_disposeStarted;

    /// <summary>Gets whether this observer remains open for seeking.</summary>
    public override bool CanSeek => !_disposeStarted && !_sequential;

    /// <summary>Gets false because decoder observations never modify their source.</summary>
    public override bool CanWrite => false;

    /// <summary>Gets and fingerprints the current source length without reading its payload.</summary>
    public override long Length
    {
        get
        {
            try
            {
                CheckLifetime();
                var result = _sequential ? _knownLength : _source.Length;
                RecordMetadata(1, result);
                return result;
            }
            catch
            {
                _owner.DisableObservation();
                throw;
            }
        }
    }

    /// <summary>Gets the observed cursor or sets it through the source's seek implementation.</summary>
    public override long Position
    {
        get
        {
            try
            {
                CheckLifetime();
                var result = _sequential ? _sequentialPosition : _source.Position;
                RecordMetadata(2, result);
                return result;
            }
            catch
            {
                _owner.DisableObservation();
                throw;
            }
        }
        set => Seek(value, SeekOrigin.Begin);
    }

    /// <summary>Reads an array segment and hashes only the bytes actually returned by the source.</summary>
    /// <param name="buffer">Caller-owned destination, not retained by this observer.</param>
    /// <param name="offset">The first writable array index.</param>
    /// <param name="count">The maximum requested byte count.</param>
    /// <returns>The source's count, including zero for EOF or an empty request.</returns>
    public override int Read(byte[] buffer, int offset, int count)
    {
        try
        {
            CheckLifetime();
            ValidateBufferArguments(buffer, offset, count);
            var position = _sequential ? _sequentialPosition : _source.Position;
            var read = _source.Read(buffer, offset, count);
            RecordRead(position, buffer.AsSpan(offset, read), count);
            return read;
        }
        catch
        {
            _owner.DisableObservation();
            throw;
        }
    }

    /// <summary>Reads into borrowed storage and hashes it before the decoder can change its contents.</summary>
    /// <param name="buffer">Caller-owned destination that also bounds the source read.</param>
    /// <returns>The source's actual count, including zero-byte observations.</returns>
    public override int Read(Span<byte> buffer)
    {
        try
        {
            CheckLifetime();
            var position = _sequential ? _sequentialPosition : _source.Position;
            var read = _source.Read(buffer);
            RecordRead(position, buffer[..read], buffer.Length);
            return read;
        }
        catch
        {
            _owner.DisableObservation();
            throw;
        }
    }

    /// <summary>Reads one observed byte with constant stack storage.</summary>
    /// <returns>The byte or -1 when the source returns EOF.</returns>
    public override int ReadByte()
    {
        Span<byte> buffer = stackalloc byte[1];
        return Read(buffer) == 0 ? -1 : buffer[0];
    }

    /// <summary>Reads an array segment through the cancellable memory implementation.</summary>
    /// <param name="buffer">Caller-owned destination retained only until the returned task completes.</param>
    /// <param name="offset">The first writable array index.</param>
    /// <param name="count">The maximum requested byte count.</param>
    /// <param name="cancellationToken">Cancels this operation and disables the incomplete fingerprint.</param>
    /// <returns>The source's actual read count.</returns>
    public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
    {
        try
        {
            ValidateBufferArguments(buffer, offset, count);
            return ReadAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();
        }
        catch
        {
            _owner.DisableObservation();
            throw;
        }
    }

    /// <summary>Reads and hashes asynchronously with both parent and operation cancellation.</summary>
    /// <param name="buffer">Borrowed destination, valid until this operation completes.</param>
    /// <param name="cancellationToken">Optional operation token combined with the parent transcript token.</param>
    /// <returns>The source's actual count after its successful bytes have been fingerprinted.</returns>
    /// <remarks>No overlapping read, seek, disposal, or parent-transcript operation is permitted.</remarks>
    public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
    {
        try
        {
            CheckLifetime();
            cancellationToken.ThrowIfCancellationRequested();
            using var linked = _cancellationToken.CanBeCanceled && cancellationToken.CanBeCanceled
                                                                && _cancellationToken != cancellationToken
                ? CancellationTokenSource.CreateLinkedTokenSource(_cancellationToken, cancellationToken)
                : null;
            var effectiveToken =
                linked?.Token ?? (cancellationToken.CanBeCanceled ? cancellationToken : _cancellationToken);
            var position = _sequential ? _sequentialPosition : _source.Position;
            var read = await _source.ReadAsync(buffer, effectiveToken).ConfigureAwait(false);
            RecordRead(position, buffer.Span[..read], buffer.Length, cancellationToken);
            return read;
        }
        catch
        {
            _owner.DisableObservation();
            throw;
        }
    }

    /// <summary>Delegates seeking and records the returned position; failures disable the entire fingerprint.</summary>
    /// <param name="offset">The displacement relative to the selected origin.</param>
    /// <param name="origin">The source origin used by the seek.</param>
    /// <returns>The source's actual new position.</returns>
    public override long Seek(long offset, SeekOrigin origin)
    {
        try
        {
            CheckLifetime();
            if (_sequential)
            {
                throw new NotSupportedException("A forward-only source cannot seek through its observation.");
            }

            var result = _source.Seek(offset, origin);
            RecordMetadata(3, result);
            return result;
        }
        catch
        {
            _owner.DisableObservation();
            throw;
        }
    }

    /// <summary>Checks lifetime without flushing the borrowed read-only input.</summary>
    public override void Flush()
    {
        CheckLifetime();
    }

    /// <summary>Rejects changing source length through a decoder observation.</summary>
    /// <param name="value">Unsupported requested length.</param>
    public override void SetLength(long value)
    {
        throw new NotSupportedException("Observed sources are read-only.");
    }

    /// <summary>Rejects writing to the source through a decoder observation.</summary>
    /// <param name="buffer">Unsupported source bytes.</param>
    /// <param name="offset">Unsupported source offset.</param>
    /// <param name="count">Unsupported source count.</param>
    public override void Write(byte[] buffer, int offset, int count)
    {
        throw new NotSupportedException("Observed sources are read-only.");
    }

    /// <summary>Closes owned inputs and contributes one completed entry, including observations with no reads.</summary>
    /// <param name="disposing">True requests managed cleanup; there is no finalizer or implicit completion.</param>
    /// <remarks>
    ///     Cancellation or parent disposal never prevents cleanup. A source close failure propagates unchanged,
    ///     disables persistence, and retains the owned source and hash for an explicit disposal retry. No further IO
    ///     is admitted after the first close attempt, and observation completion waits until the source closes.
    /// </remarks>
    protected override void Dispose(bool disposing)
    {
        if (!disposing || _disposed)
        {
            return;
        }

        _disposeStarted = true;
        try
        {
            if (!_leaveOpen)
            {
                _source.Dispose();
            }
        }
        catch
        {
            _owner.DisableObservation();
            throw;
        }

        _disposed = true;
        byte[]? digest = null;
        try
        {
            digest = _hash?.GetHashAndReset();
        }
        catch
        {
            _owner.DisableObservation();
            throw;
        }
        finally
        {
            try
            {
                _hash?.Dispose();
                _hash = null;
                _owner.FinishObservation(_identity, digest);
            }
            finally
            {
                base.Dispose(disposing);
            }
        }
    }

    /// <summary>Hashes one framed successful read with bounded cancellation intervals and no retained payload.</summary>
    /// <param name="position">Source offset before the read.</param>
    /// <param name="bytes">Exact successful bytes still in the decoder's borrowed destination.</param>
    /// <param name="requestedCount">Original buffer length, distinguishing an empty request from observed EOF.</param>
    /// <param name="cancellationToken">Optional asynchronous operation token.</param>
    private void RecordRead(long position, ReadOnlySpan<byte> bytes, int requestedCount,
        CancellationToken cancellationToken = default)
    {
        CheckLifetime();
        cancellationToken.ThrowIfCancellationRequested();
        if (_sequential)
        {
            if (bytes.Length > _knownLength - position ||
                (bytes.IsEmpty && requestedCount > 0 && position != _knownLength))
            {
                throw new IOException("The forward-only observed source differs from its captured extent.");
            }

            _sequentialPosition = position + bytes.Length;
        }

        if (_hash is null)
        {
            return;
        }

        Span<byte> header = stackalloc byte[13];
        header[0] = 0;
        BinaryPrimitives.WriteInt64LittleEndian(header[1..], position);
        BinaryPrimitives.WriteInt32LittleEndian(header[9..], bytes.Length);
        _hash.AppendData(header);
        for (var offset = 0; offset < bytes.Length;)
        {
            CheckLifetime();
            cancellationToken.ThrowIfCancellationRequested();
            var count = Math.Min(HashChunkBytes, bytes.Length - offset);
            _hash.AppendData(bytes.Slice(offset, count));
            offset += count;
        }

        CheckLifetime();
        cancellationToken.ThrowIfCancellationRequested();
    }

    /// <summary>Records cursor and length results that may affect decoder decisions without a payload read.</summary>
    /// <param name="kind">Operation tag: one for length, two for position, or three for seek.</param>
    /// <param name="value">The exact returned metadata value.</param>
    private void RecordMetadata(byte kind, long value)
    {
        CheckLifetime();
        if (_hash is null)
        {
            return;
        }

        Span<byte> bytes = stackalloc byte[9];
        bytes[0] = kind;
        BinaryPrimitives.WriteInt64LittleEndian(bytes[1..], value);
        _hash.AppendData(bytes);
    }

    /// <summary>Rejects observers whose retirement has begun or whose parent has closed, and checks parent cancellation.</summary>
    private void CheckLifetime()
    {
        ObjectDisposedException.ThrowIf(_disposeStarted, this);
        _owner.CheckObservationLifetime();
    }
}
