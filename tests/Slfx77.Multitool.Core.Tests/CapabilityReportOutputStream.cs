// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Tests;

/// <summary>
///     Records borrowed-stream use and injects output failures or registration/cancellation callbacks at a physical
///     write.
/// </summary>
internal sealed class CapabilityReportOutputStream : MemoryStream
{
    /// <summary>The optional original output failure raised after accepting a small prefix.</summary>
    public IOException? WriteFailure { get; init; }

    /// <summary>An optional caller action after a successful physical write.</summary>
    public Action? Written { get; init; }

    /// <summary>The number of asynchronous writes requested by the JSON writer.</summary>
    public int AsyncWrites { get; private set; }

    /// <summary>The number of synchronous writes that must not be introduced during JSON disposal.</summary>
    public int SynchronousWrites { get; private set; }

    /// <summary>The number of asynchronous output flushes.</summary>
    public int AsyncFlushes { get; private set; }

    /// <summary>The number of synchronous output flushes that must not be introduced during JSON disposal.</summary>
    public int SynchronousFlushes { get; private set; }

    /// <summary>Whether the stream's actual owner has disposed it.</summary>
    public bool IsDisposed { get; private set; }

    /// <summary>Records asynchronous writes, preserving caller cancellation and any exact synthetic failure.</summary>
    /// <param name="buffer">The report bytes to append.</param>
    /// <param name="cancellationToken">The original report token.</param>
    /// <returns>Completion after accepting the bytes or the injected output failure.</returns>
    public override ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        AsyncWrites++;
        if (WriteFailure is { } failure)
        {
            foreach (var value in buffer.Span[..Math.Min(8, buffer.Length)])
            {
                WriteByte(value);
            }

            return ValueTask.FromException(failure);
        }

        foreach (var value in buffer.Span)
        {
            WriteByte(value);
        }

        Written?.Invoke();
        return ValueTask.CompletedTask;
    }

    /// <summary>Routes the compatibility asynchronous array overload through the same observable write.</summary>
    /// <param name="buffer">The report byte array.</param>
    /// <param name="offset">The first report byte.</param>
    /// <param name="count">The number of report bytes.</param>
    /// <param name="cancellationToken">The original report token.</param>
    /// <returns>The observable asynchronous write task.</returns>
    public override Task WriteAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
    {
        ValidateBufferArguments(buffer, offset, count);
        return WriteAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();
    }

    /// <summary>Records unexpected synchronous writes while preserving ordinary memory-stream behavior.</summary>
    /// <param name="buffer">The caller's source span.</param>
    public override void Write(ReadOnlySpan<byte> buffer)
    {
        SynchronousWrites++;
        base.Write(buffer);
    }

    /// <summary>Records unexpected synchronous array writes.</summary>
    /// <param name="buffer">The caller's source array.</param>
    /// <param name="offset">The first source byte.</param>
    /// <param name="count">The number of bytes to write.</param>
    public override void Write(byte[] buffer, int offset, int count)
    {
        SynchronousWrites++;
        base.Write(buffer, offset, count);
    }

    /// <summary>Observes asynchronous flushes without hiding cancellation raised during a preceding write.</summary>
    /// <param name="cancellationToken">The original report token.</param>
    /// <returns>A completed flush or the original cancellation.</returns>
    public override Task FlushAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        AsyncFlushes++;
        return Task.CompletedTask;
    }

    /// <summary>Records an unexpected uncancelable flush of the borrowed output.</summary>
    public override void Flush()
    {
        SynchronousFlushes++;
    }

    /// <summary>Records when the actual caller releases its stream.</summary>
    /// <param name="disposing">Whether managed disposal was requested.</param>
    protected override void Dispose(bool disposing)
    {
        IsDisposed = true;
        base.Dispose(disposing);
    }
}
