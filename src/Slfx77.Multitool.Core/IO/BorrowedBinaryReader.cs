using System.Text;

namespace Slfx77.Multitool.Core.IO;

/// <summary>Reads bounded metadata ranges from borrowed bytes or a borrowed seekable payload.</summary>
/// <remarks>
///     The caller owns stream lifetime and position restoration. Stream offsets are relative to its captured incoming
///     position.
/// </remarks>
public readonly ref struct BorrowedBinaryReader
{
    private readonly ReadOnlySpan<byte> _data;
    private readonly Stream? _stream;
    private readonly long _origin;
    private readonly CancellationToken _cancellationToken;

    /// <summary>Captures a borrowed span without retaining any owner or allocating a copy.</summary>
    /// <param name="data">The complete parser payload.</param>
    public BorrowedBinaryReader(ReadOnlySpan<byte> data) : this(data, default)
    {
    }

    /// <summary>Captures borrowed bytes and the lifetime shared by decoding and downstream processing.</summary>
    /// <param name="data">The unchanged parser payload; no copy or owner is retained.</param>
    /// <param name="cancellationToken">Observed by reads and slices and available for subsequent encoding.</param>
    public BorrowedBinaryReader(ReadOnlySpan<byte> data, CancellationToken cancellationToken)
    {
        _data = data;
        Length = data.Length;
        _cancellationToken = cancellationToken;
    }

    /// <summary>Captures the remaining extent of a readable, seekable stream.</summary>
    /// <param name="stream">The borrowed payload positioned at its first byte.</param>
    /// <param name="cancellationToken">Checked before each bounded read and between partial reads.</param>
    /// <exception cref="ArgumentException">The stream cannot read/seek or its position exceeds its length.</exception>
    public BorrowedBinaryReader(Stream stream, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(stream);
        if (!stream.CanRead || !stream.CanSeek)
        {
            throw new ArgumentException("Metadata requires a readable, seekable payload.", nameof(stream));
        }

        _stream = stream;
        _origin = stream.Position;
        Length = stream.Length - _origin;
        if (_origin < 0 || Length < 0)
        {
            throw new ArgumentException("The payload position is outside its stream.", nameof(stream));
        }

        _cancellationToken = cancellationToken;
    }

    /// <summary>Creates a bounded view of an existing borrowed stream without reading or moving it.</summary>
    /// <param name="stream">The original borrowed stream.</param>
    /// <param name="origin">The absolute first byte of the validated range.</param>
    /// <param name="length">The validated range length.</param>
    /// <param name="cancellationToken">The original owner's cancellation token.</param>
    private BorrowedBinaryReader(Stream stream, long origin, long length, CancellationToken cancellationToken)
    {
        _stream = stream;
        _origin = origin;
        Length = length;
        _cancellationToken = cancellationToken;
    }

    /// <summary>Restricts a borrowed source to a nested payload without copying bytes or changing ownership.</summary>
    /// <param name="offset">The nested payload start relative to this reader's origin.</param>
    /// <param name="length">The nested payload length.</param>
    /// <returns>A reader whose offsets begin at the nested payload; cancellation remains shared.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The nested extent exceeds this reader.</exception>
    public BorrowedBinaryReader Slice(long offset, long length)
    {
        CheckCancellation();
        if (offset < 0 || offset > Length || length < 0 || length > Length - offset)
        {
            throw new ArgumentOutOfRangeException(nameof(offset), "The nested range exceeds the payload.");
        }

        return _stream is null
            ? new BorrowedBinaryReader(_data.Slice((int)offset, (int)length), _cancellationToken)
            : new BorrowedBinaryReader(_stream, checked(_origin + offset), length, _cancellationToken);
    }

    /// <summary>The borrowed extent measured from the captured payload origin.</summary>
    public long Length { get; }

    /// <summary>The original request lifetime, retained unchanged by nested views and available to downstream processing.</summary>
    public CancellationToken CancellationToken => _cancellationToken;

    /// <summary>Observes caller cancellation without touching the source.</summary>
    public void CheckCancellation()
    {
        _cancellationToken.ThrowIfCancellationRequested();
    }

    /// <summary>Reads only the requested metadata bytes, tolerating partial underlying reads.</summary>
    /// <param name="offset">The payload-relative byte offset.</param>
    /// <param name="destination">The caller's bounded buffer to fill.</param>
    /// <exception cref="ArgumentOutOfRangeException">The range lies outside the captured payload.</exception>
    /// <exception cref="EndOfStreamException">The underlying stream ends before its captured extent.</exception>
    public void Read(long offset, scoped Span<byte> destination)
    {
        CheckCancellation();
        if (offset < 0 || offset > Length || destination.Length > Length - offset)
        {
            throw new ArgumentOutOfRangeException(nameof(offset), "The metadata range exceeds the payload.");
        }

        if (_stream is null)
        {
            _data.Slice((int)offset, destination.Length).CopyTo(destination);
            return;
        }

        _stream.Position = _origin + offset;
        while (!destination.IsEmpty)
        {
            CheckCancellation();
            var read = _stream.Read(destination);
            if (read == 0)
            {
                throw new EndOfStreamException("The metadata stream ended before its captured extent.");
            }

            destination = destination[read..];
        }
    }

    /// <summary>Decodes Latin-1 metadata with a fixed I/O buffer and optional C-string/whitespace rules.</summary>
    /// <param name="offset">The payload-relative text start.</param>
    /// <param name="length">The declared metadata length; it does not determine an initial allocation.</param>
    /// <param name="stopAtNull">Whether the first zero byte terminates the reported text.</param>
    /// <param name="trim">Whether surrounding Unicode whitespace is removed as in the existing metadata parser.</param>
    /// <returns>The actual reported string; retained text may scale with recognized metadata.</returns>
    public string ReadLatin1(long offset, int length, bool stopAtNull = false, bool trim = false)
    {
        CheckCancellation();
        if (length < 0 || offset < 0 || offset > Length || length > Length - offset)
        {
            throw new ArgumentOutOfRangeException(nameof(length), "The text range exceeds the payload.");
        }

        var text = new StringBuilder();
        Span<byte> buffer = stackalloc byte[1024];
        while (length > 0)
        {
            var count = Math.Min(length, buffer.Length);
            var part = buffer[..count];
            Read(offset, part);
            var end = stopAtNull ? part.IndexOf((byte)0) : -1;
            text.Append(Encoding.Latin1.GetString(end < 0 ? part : part[..end]));
            if (end >= 0)
            {
                break;
            }

            offset += count;
            length -= count;
        }

        var result = text.ToString();
        return trim ? result.Trim() : result;
    }
}
