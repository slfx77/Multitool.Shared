// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Media.Tests.Images;

/// <summary>Observes sequential borrowed output, bounded writes and exact injected destination failures.</summary>
internal sealed class DdsExportTestStream : Stream
{
    private readonly MemoryStream _bytes = new();

    /// <summary>Gets accepted output bytes without closing the borrowed destination.</summary>
    internal byte[] Bytes => _bytes.ToArray();

    /// <summary>Gets each attempted write extent, including a deliberately failed write.</summary>
    internal List<int> WriteSizes { get; } = [];

    /// <summary>Gets the number of requested flushes.</summary>
    internal int FlushCount { get; private set; }

    /// <summary>Gets whether the exporter or caller disposed this exact stream.</summary>
    internal bool Closed { get; private set; }

    /// <summary>Gets or initializes the one-based write attempt that raises the configured original error.</summary>
    internal int FailOnWrite { get; init; } = 1;

    /// <summary>Gets or initializes the exact independent error raised before the configured write accepts any bytes.</summary>
    internal Exception? WriteFailure { get; init; }

    /// <summary>Gets or sets a synchronous callback after an accepted write, used for deterministic cancellation.</summary>
    internal Action? AfterWrite { get; set; }

    /// <inheritdoc />
    public override bool CanRead => false;
    /// <inheritdoc />
    public override bool CanSeek => false;
    /// <inheritdoc />
    public override bool CanWrite => !Closed;
    /// <inheritdoc />
    public override long Length => _bytes.Length;
    /// <summary>Rejects both position reads and assignments because this fixture permits sequential writes only.</summary>
    /// <exception cref="NotSupportedException">Either the getter or setter is called.</exception>
    public override long Position
    {
        // Reading position must not be required by the exporter.
        get => throw new NotSupportedException();
        // Repositioning must not be required by the exporter.
        set => throw new NotSupportedException();
    }

    /// <summary>Records any unexpected exporter flush without changing the written bytes.</summary>
    public override void Flush()
    {
        ObjectDisposedException.ThrowIf(Closed, this);
        FlushCount++;
    }

    /// <summary>Validates and forwards an array write through the same observed span path.</summary>
    /// <param name="buffer">The caller's borrowed array.</param>
    /// <param name="offset">The first byte.</param>
    /// <param name="count">The attempted byte extent.</param>
    public override void Write(byte[] buffer, int offset, int count)
    {
        ValidateBufferArguments(buffer, offset, count);
        Write(buffer.AsSpan(offset, count));
    }

    /// <summary>Records one physical write, preserving earlier output when the configured original failure escapes.</summary>
    /// <param name="buffer">The caller's borrowed output bytes.</param>
    public override void Write(ReadOnlySpan<byte> buffer)
    {
        ObjectDisposedException.ThrowIf(Closed, this);
        WriteSizes.Add(buffer.Length);
        if (WriteFailure is { } failure && WriteSizes.Count == FailOnWrite)
        {
            throw failure;
        }
        _bytes.Write(buffer);
        AfterWrite?.Invoke();
    }

    /// <inheritdoc />
    public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    /// <inheritdoc />
    public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
    /// <inheritdoc />
    public override void SetLength(long value) => throw new NotSupportedException();

    /// <summary>Records caller-owned test cleanup and releases only this fixture's in-memory storage.</summary>
    /// <param name="disposing">Whether managed fixture storage should close.</param>
    protected override void Dispose(bool disposing)
    {
        if (disposing && !Closed)
        {
            Closed = true;
            _bytes.Dispose();
        }
        base.Dispose(disposing);
    }
}
