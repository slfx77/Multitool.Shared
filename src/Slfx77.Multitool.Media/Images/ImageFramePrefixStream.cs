// SPDX-License-Identifier: 0BSD

using System.Buffers.Binary;

namespace Slfx77.Multitool.Media.Images;

/// <summary>Borrows encoded bytes at a relative origin and optionally hides one TIFF next-directory pointer.</summary>
/// <remarks>
///     The caller serializes access, preserves immutable input bytes and restores its cursor after
///     disposing this view. Masking affects only returned bytes, never the source. All four pointer bytes
///     become zero in either byte order. The full encoded extent remains addressable for selected-page strips.
/// </remarks>
internal sealed class ImageFramePrefixStream : Stream
{
    private readonly bool _allowSeekPastEnd;
    private readonly CancellationToken _cancellation;
    private readonly bool _gifTrailer;
    private readonly Stream _input;
    private readonly long _length;
    private readonly long? _mask;
    private readonly long _origin;
    private readonly bool _pngTrailer;
    private readonly byte[]? _riffLength;
    private readonly long _sourceLength;
    private bool _disposed;
    private long _position;

    /// <summary>Validates and positions one borrowed view without reading, copying or acquiring input ownership.</summary>
    /// <param name="input">The readable, seekable immutable encoded input.</param>
    /// <param name="origin">Its first encoded byte, measured from the underlying stream's start.</param>
    /// <param name="tiffNextPointerOffset">A four-byte next-IFD pointer relative to origin, or null for an unmasked view.</param>
    /// <param name="cancellationToken">The complete image operation's lifetime.</param>
    /// <exception cref="ArgumentNullException">The input is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The origin or complete pointer lies outside the input.</exception>
    /// <exception cref="NotSupportedException">The input cannot read and seek.</exception>
    internal ImageFramePrefixStream(Stream input, long origin, long? tiffNextPointerOffset,
        CancellationToken cancellationToken)
        : this(input, origin, tiffNextPointerOffset, false, cancellationToken)
    {
    }

    /// <summary>Creates a borrowed view with explicit decoder-compatible seeking or the existing bounded cursor.</summary>
    /// <param name="input">Readable, seekable encoded input retained by its caller.</param>
    /// <param name="origin">The first encoded byte within the borrowed input.</param>
    /// <param name="tiffNextPointerOffset">An optional four-byte next-directory pointer to mask.</param>
    /// <param name="allowSeekPastEnd">Whether a decoder may seek past EOF and then receive an empty read.</param>
    /// <param name="cancellationToken">Cancels reads and prevents obsolete decoding results.</param>
    /// <exception cref="ArgumentNullException">The input is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The origin or masked pointer lies outside the input.</exception>
    /// <exception cref="NotSupportedException">The input cannot read and seek.</exception>
    internal ImageFramePrefixStream(Stream input, long origin, long? tiffNextPointerOffset,
        bool allowSeekPastEnd, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(input);
        if (!input.CanRead || !input.CanSeek)
        {
            throw new NotSupportedException("Image frames require a readable, seekable input.");
        }

        if (origin < 0 || origin > input.Length)
        {
            throw new ArgumentOutOfRangeException(nameof(origin));
        }

        var length = input.Length - origin;
        if (tiffNextPointerOffset is { } pointer && (pointer < 0 || length < 4 || pointer > length - 4))
        {
            throw new ArgumentOutOfRangeException(nameof(tiffNextPointerOffset));
        }

        cancellationToken.ThrowIfCancellationRequested();
        _input = input;
        _origin = origin;
        _allowSeekPastEnd = allowSeekPastEnd;
        _length = length;
        _sourceLength = length;
        _mask = tiffNextPointerOffset;
        _cancellation = cancellationToken;
        input.Position = origin;
    }

    /// <summary>Bounds native GIF/WebP reads to the admitted prefix without copying or changing source bytes.</summary>
    /// <param name="input">The retained original stream.</param>
    /// <param name="origin">Its original encoded-image offset.</param>
    /// <param name="census">The selected prefix, including its exact GIF/WebP extent or TIFF terminal pointer.</param>
    /// <param name="cancellationToken">Cancels every physical read.</param>
    internal ImageFramePrefixStream(ImageFrameCensus census, Stream input, long origin,
        CancellationToken cancellationToken)
        : this(input, origin, census.TiffNextPointerOffset, cancellationToken)
    {
        if (census.EncodedPrefixLength is not { } extent)
        {
            return;
        }

        if (extent < 0 || extent > _length)
        {
            throw new InvalidDataException("The selected image prefix exceeds its source.");
        }

        _sourceLength = extent;
        _gifTrailer = census.FormatName == "GIF";
        _length = checked(extent + (_gifTrailer ? 1 : 0));
        if (census.FormatName == "WEBP")
        {
            _riffLength = new byte[4];
            BinaryPrimitives.WriteUInt32LittleEndian(_riffLength, checked((uint)(extent - 8)));
        }
    }

    /// <summary>Bounds complete image reads and optionally supplies a missing PNG IEND without copying payloads.</summary>
    /// <param name="input">The original borrowed BMP or PNG.</param>
    /// <param name="origin">Its image signature offset.</param>
    /// <param name="pngLength">The validated original encoded extent, excluding an unrelated enclosing tail.</param>
    /// <param name="appendPngTrailer">Whether the alpha-only compatibility path needs a synthetic IEND.</param>
    /// <param name="token">Cancels each physical or synthetic read.</param>
    internal ImageFramePrefixStream(Stream input, long origin, long pngLength, bool appendPngTrailer,
        CancellationToken token) : this(input, origin, null, token)
    {
        if (pngLength < 0 || pngLength > _length)
        {
            throw new ArgumentOutOfRangeException(nameof(pngLength));
        }

        _sourceLength = pngLength;
        _pngTrailer = appendPngTrailer;
        _length = checked(pngLength + (appendPngTrailer ? 12 : 0));
    }

    /// <summary>Whether the borrowed view still admits reads.</summary>
    public override bool CanRead => !_disposed;

    /// <summary>Whether the relative encoded cursor remains available.</summary>
    public override bool CanSeek => !_disposed;

    /// <summary>The view never exposes writes.</summary>
    public override bool CanWrite => false;

    /// <summary>The captured encoded extent after the borrowed origin.</summary>
    public override long Length
    {
        get
        {
            ThrowIfDisposed();
            return _length;
        }
    }

    /// <summary>The relative decoder cursor, bounded unless explicit decoding permits seeking past EOF.</summary>
    public override long Position
    {
        get
        {
            ThrowIfDisposed();
            return _position;
        }
        set
        {
            ThrowIfDisposed();
            if (value < 0 || (!_allowSeekPastEnd && value > _length))
            {
                throw new ArgumentOutOfRangeException(nameof(value));
            }

            _input.Position = checked(_origin + (_pngTrailer ? Math.Min(value, _sourceLength) : value));
            _position = value;
        }
    }

    /// <summary>Reads bytes without allowing the decoder to access bytes before the encoded origin.</summary>
    /// <param name="buffer">The destination receiving masked bytes.</param>
    /// <returns>The number of bytes read, or zero at EOF.</returns>
    public override int Read(Span<byte> buffer)
    {
        ThrowIfDisposed();
        _cancellation.ThrowIfCancellationRequested();
        if (_position > _length)
        {
            return 0;
        }

        if (_position >= _sourceLength)
        {
            return ReadTrailer(buffer);
        }

        var count = (int)Math.Min(buffer.Length, _sourceLength - _position);
        _input.Position = checked(_origin + _position);
        var read = _input.Read(buffer[..count]);
        Mask(buffer[..read], _position);
        _position += read;
        _cancellation.ThrowIfCancellationRequested();
        return read;
    }

    /// <summary>Validates an array slice and delegates to the same relative, masked read.</summary>
    public override int Read(byte[] buffer, int offset, int count)
    {
        ArgumentNullException.ThrowIfNull(buffer);
        return Read(buffer.AsSpan(offset, count));
    }

    /// <summary>Reads one masked byte, returning minus one only at the captured end.</summary>
    public override int ReadByte()
    {
        Span<byte> value = stackalloc byte[1];
        return Read(value) == 0 ? -1 : value[0];
    }

    /// <summary>Reads asynchronously under both operation and decoder-request cancellation.</summary>
    /// <param name="buffer">The destination receiving masked bytes.</param>
    /// <param name="cancellationToken">The decoder's read lifetime, combined with the owning operation.</param>
    /// <returns>The completed masked byte count; the borrowed source remains open.</returns>
    public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
    {
        ThrowIfDisposed();
        _cancellation.ThrowIfCancellationRequested();
        cancellationToken.ThrowIfCancellationRequested();
        using var linked = _cancellation.CanBeCanceled && cancellationToken.CanBeCanceled &&
                           _cancellation != cancellationToken
            ? CancellationTokenSource.CreateLinkedTokenSource(_cancellation, cancellationToken)
            : null;
        var token = linked?.Token ?? (_cancellation.CanBeCanceled ? _cancellation : cancellationToken);
        if (_position > _length)
        {
            return 0;
        }

        if (_position >= _sourceLength)
        {
            return ReadTrailer(buffer.Span);
        }

        var count = (int)Math.Min(buffer.Length, _sourceLength - _position);
        _input.Position = checked(_origin + _position);
        var read = await _input.ReadAsync(buffer[..count], token).ConfigureAwait(false);
        Mask(buffer.Span[..read], _position);
        _position += read;
        token.ThrowIfCancellationRequested();
        return read;
    }

    /// <summary>Preserves array validation and cancellation through the memory-based read implementation.</summary>
    public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(buffer);
        return ReadAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();
    }

    /// <summary>Seeks using relative coordinates, permitting positions past EOF only for explicit decoder calls.</summary>
    /// <param name="offset">The signed displacement.</param>
    /// <param name="origin">The relative reference point.</param>
    /// <returns>The new relative position.</returns>
    public override long Seek(long offset, SeekOrigin origin)
    {
        var basis = origin switch
        {
            SeekOrigin.Begin => 0,
            SeekOrigin.Current => Position,
            SeekOrigin.End => Length,
            _ => throw new ArgumentOutOfRangeException(nameof(origin))
        };
        Position = checked(basis + offset);
        return Position;
    }

    /// <summary>Clears only the overlap between a returned slice and the selected TIFF next-directory pointer.</summary>
    /// <param name="bytes">The bytes already read into the caller's buffer.</param>
    /// <param name="start">Their first relative source offset.</param>
    private void Mask(Span<byte> bytes, long start)
    {
        if (_riffLength is not null)
        {
            var first = Math.Max(start, 4);
            var end = Math.Min(start + bytes.Length, 8);
            if (end > first)
            {
                _riffLength.AsSpan((int)(first - 4), (int)(end - first)).CopyTo(bytes[(int)(first - start)..]);
            }
        }

        if (_mask is not { } pointer)
        {
            return;
        }

        var overlapStart = Math.Max(start, pointer);
        var overlapEnd = Math.Min(start + bytes.Length, pointer + 4);
        if (overlapEnd > overlapStart)
        {
            bytes.Slice((int)(overlapStart - start), (int)(overlapEnd - overlapStart)).Clear();
        }
    }

    /// <summary>Supplies only an admitted synthetic PNG/GIF terminator, never an unselected source byte.</summary>
    /// <param name="buffer">The caller's borrowed read destination.</param>
    /// <returns>Remaining trailer bytes, or zero at the bounded end.</returns>
    private int ReadTrailer(Span<byte> buffer)
    {
        if (_pngTrailer)
        {
            ReadOnlySpan<byte> iend = [0, 0, 0, 0, 73, 69, 78, 68, 174, 66, 96, 130];
            var offset = (int)(_position - _sourceLength);
            var count = Math.Min(buffer.Length, iend.Length - offset);
            iend.Slice(offset, count).CopyTo(buffer);
            _position += count;
            return count;
        }

        if (!_gifTrailer || _position != _sourceLength || buffer.IsEmpty)
        {
            return 0;
        }

        buffer[0] = 0x3b;
        _position++;
        return 1;
    }

    /// <summary>Rejects use after the view retires without consulting the still-borrowed source.</summary>
    private void ThrowIfDisposed()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
    }

    /// <summary>The read-only view has nothing to flush.</summary>
    public override void Flush()
    {
        ThrowIfDisposed();
    }

    /// <summary>Rejects source mutation through a decoding view.</summary>
    public override void SetLength(long value)
    {
        throw new NotSupportedException("The image frame view is read-only.");
    }

    /// <summary>Rejects source mutation through a decoding view.</summary>
    public override void Write(byte[] buffer, int offset, int count)
    {
        throw new NotSupportedException("The image frame view is read-only.");
    }

    /// <summary>Retires only this view, leaving the caller's original stream open and its cursor observable.</summary>
    protected override void Dispose(bool disposing)
    {
        _disposed = true;
        base.Dispose(disposing);
    }
}
