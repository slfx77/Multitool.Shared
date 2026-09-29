// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Tests.IO;

/// <summary>Supplies controlled partial reads without exposing a trustworthy length or rewinding capability.</summary>
/// <param name="bytes">The borrowed synthetic payload.</param>
/// <param name="maximumRead">The maximum number of bytes returned by one read.</param>
/// <param name="reportedLength">An optional invented length; null makes length and position unavailable.</param>
internal sealed class SnapshotInputTestStream(byte[] bytes, int maximumRead = int.MaxValue, long? reportedLength = null)
    : Stream
{
    /// <summary>Gets the number of bytes consumed from the payload.</summary>
    internal int Consumed { get; private set; }

    /// <summary>Gets the number of input read calls, including EOF probes and failures.</summary>
    internal int ReadCalls { get; private set; }

    /// <summary>Gets the largest buffer requested by the consumer.</summary>
    internal int MaximumRequested { get; private set; }

    /// <summary>Gets whether this borrowed input has been disposed.</summary>
    internal bool IsDisposed { get; private set; }

    /// <summary>Gets or sets a callback invoked after counting a read but before returning bytes.</summary>
    internal Action? BeforeRead { get; set; }

    /// <summary>Gets or sets a callback invoked after advancing the cursor, including an EOF read.</summary>
    internal Action? AfterRead { get; set; }

    /// <summary>Gets whether the borrowed source remains readable.</summary>
    public override bool CanRead => !IsDisposed;

    /// <summary>Gets whether this source advertises its invented length.</summary>
    public override bool CanSeek => reportedLength.HasValue;

    /// <summary>Gets false because test inputs are read-only.</summary>
    public override bool CanWrite => false;

    /// <summary>Gets the invented length, or throws for a forward-only source.</summary>
    public override long Length => reportedLength ?? throw new NotSupportedException();

    /// <summary>Gets the consumed-byte position only for a source advertising seek support.</summary>
    public override long Position
    {
        get => CanSeek ? Consumed : throw new NotSupportedException();
        set => throw new NotSupportedException();
    }

    /// <summary>Forwards array reads to the same controlled partial-read implementation.</summary>
    /// <param name="buffer">The caller's destination.</param>
    /// <param name="offset">The first writable destination byte.</param>
    /// <param name="count">The maximum number of bytes requested.</param>
    /// <returns>The number of bytes read.</returns>
    public override int Read(byte[] buffer, int offset, int count)
    {
        return Read(buffer.AsSpan(offset, count));
    }

    /// <summary>Returns at most the configured chunk and permits deterministic failure or cancellation callbacks.</summary>
    /// <param name="buffer">The caller's writable destination.</param>
    /// <returns>The available partial read, or zero at EOF.</returns>
    public override int Read(Span<byte> buffer)
    {
        ObjectDisposedException.ThrowIf(IsDisposed, this);
        ReadCalls++;
        MaximumRequested = Math.Max(MaximumRequested, buffer.Length);
        BeforeRead?.Invoke();
        var count = Math.Min(Math.Min(buffer.Length, maximumRead), bytes.Length - Consumed);
        bytes.AsSpan(Consumed, count).CopyTo(buffer);
        Consumed += count;
        AfterRead?.Invoke();
        return count;
    }

    /// <summary>Rejects flushing this read-only input.</summary>
    public override void Flush()
    {
        throw new NotSupportedException();
    }

    /// <summary>Rejects seeking even if the test advertises an invented length.</summary>
    /// <param name="offset">The requested offset.</param>
    /// <param name="origin">The requested seek origin.</param>
    /// <returns>Never returns because input rewinding is forbidden.</returns>
    public override long Seek(long offset, SeekOrigin origin)
    {
        throw new NotSupportedException();
    }

    /// <summary>Rejects changing the borrowed input extent.</summary>
    /// <param name="value">The requested length.</param>
    public override void SetLength(long value)
    {
        throw new NotSupportedException();
    }

    /// <summary>Rejects writes to borrowed test bytes.</summary>
    /// <param name="buffer">The attempted write buffer.</param>
    /// <param name="offset">The first attempted byte.</param>
    /// <param name="count">The attempted byte count.</param>
    public override void Write(byte[] buffer, int offset, int count)
    {
        throw new NotSupportedException();
    }

    /// <summary>Records disposal so tests distinguish input ownership from snapshot ownership.</summary>
    /// <param name="disposing">Whether managed cleanup was requested.</param>
    protected override void Dispose(bool disposing)
    {
        IsDisposed = true;
        base.Dispose(disposing);
    }
}
