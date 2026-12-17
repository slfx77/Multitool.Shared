// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Media.Tests;

/// <summary>Provides small stored regions inside a seekable logical source while recording actual decoder reads.</summary>
internal sealed class DdsMipReadStream : Stream
{
    private readonly (long Offset, byte[] Bytes)[] _regions;
    private long _position;

    /// <summary>Exposes a logical source whose unprovided regions read as zero without allocating those regions.</summary>
    /// <param name="length">The logical source length.</param>
    /// <param name="regions">Small test-owned byte regions at explicit absolute offsets.</param>
    internal DdsMipReadStream(long length, params (long Offset, byte[] Bytes)[] regions)
    {
        Length = length;
        _regions = regions;
    }

    /// <summary>The exact offset and actual count returned by each source read.</summary>
    internal List<(long Offset, int Count)> Reads { get; } = [];

    /// <summary>The maximum caller-requested read span, independent of short-read behavior.</summary>
    internal int MaximumRequest { get; private set; }

    /// <summary>Limits individual reads to exercise short-read handling.</summary>
    internal int MaximumRead { get; set; } = int.MaxValue;

    /// <summary>Simulates a source ending earlier than its advertised length.</summary>
    internal long ReadableLength { get; set; } = long.MaxValue;

    /// <summary>Runs immediately after a successful source read, allowing deterministic cancellation or failure.</summary>
    internal Action? AfterRead { get; set; }

    /// <summary>Whether the source owner has disposed this stream.</summary>
    internal bool Disposed { get; private set; }

    /// <inheritdoc />
    /// <summary>Reports readable capability while the sparse logical source has not been disposed.</summary>
    public override bool CanRead => !Disposed;

    /// <inheritdoc />
    /// <summary>Reports seekable capability while the sparse logical source has not been disposed.</summary>
    public override bool CanSeek => !Disposed;

    /// <inheritdoc />
    /// <summary>Reports no writing to the retained test-owned regions.</summary>
    public override bool CanWrite => false;

    /// <inheritdoc />
    public override long Length { get; }

    /// <inheritdoc />
    /// <summary>Gets or sets the logical cursor without reading or allocating skipped regions.</summary>
    /// <remarks>Rejects negative assignments but permits positions beyond Length and does not check disposal.</remarks>
    public override long Position
    {
        /// <summary>Returns the logical cursor.</summary>
        get => _position;
        /// <summary>Moves the logical cursor without reading or allocating skipped regions.</summary>
        set => _position = value >= 0 ? value : throw new ArgumentOutOfRangeException(nameof(value));
    }

    /// <summary>Fills only the requested logical region and records its actual source extent.</summary>
    /// <param name="buffer">The caller's destination.</param>
    /// <returns>The available bytes, capped by the deterministic short-read limit.</returns>
    public override int Read(Span<byte> buffer)
    {
        ObjectDisposedException.ThrowIf(Disposed, this);
        MaximumRequest = Math.Max(MaximumRequest, buffer.Length);
        var remaining = Math.Max(0, Math.Min(Length, ReadableLength) - _position);
        var count = (int)Math.Min(remaining, Math.Min(buffer.Length, MaximumRead));
        if (count == 0)
        {
            return 0;
        }

        buffer[..count].Clear();
        foreach (var (offset, bytes) in _regions)
        {
            var first = Math.Max(offset, _position);
            var last = Math.Min(offset + bytes.Length, _position + count);
            if (first < last)
            {
                bytes.AsSpan((int)(first - offset), (int)(last - first)).CopyTo(buffer[(int)(first - _position)..]);
            }
        }

        Reads.Add((_position, count));
        _position += count;
        AfterRead?.Invoke();
        return count;
    }

    /// <summary>Routes ordinary array reads through the same observed span path.</summary>
    public override int Read(byte[] buffer, int offset, int count)
    {
        return Read(buffer.AsSpan(offset, count));
    }

    /// <summary>Changes the cursor relative to the requested origin without allocating skipped bytes.</summary>
    public override long Seek(long offset, SeekOrigin origin)
    {
        Position = checked(origin switch
        {
            SeekOrigin.Begin => offset,
            SeekOrigin.Current => _position + offset,
            SeekOrigin.End => Length + offset,
            _ => throw new ArgumentOutOfRangeException(nameof(origin))
        });
        return _position;
    }

    /// <summary>Rejects unsupported writes to the test-owned source.</summary>
    public override void Write(byte[] buffer, int offset, int count)
    {
        throw new NotSupportedException();
    }

    /// <summary>Rejects changes to the test-declared logical extent.</summary>
    public override void SetLength(long value)
    {
        throw new NotSupportedException();
    }

    /// <summary>Has no buffered writes to flush.</summary>
    public override void Flush()
    {
    }

    /// <summary>Records source disposal so decoder ownership is observable.</summary>
    protected override void Dispose(bool disposing)
    {
        Disposed = true;
        base.Dispose(disposing);
    }
}
