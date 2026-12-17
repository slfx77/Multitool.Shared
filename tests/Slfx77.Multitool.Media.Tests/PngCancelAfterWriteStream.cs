namespace Slfx77.Multitool.Media.Tests;

/// <summary>Cancels immediately after an encoder's first physical write, including synchronous PNG headers.</summary>
/// <param name="cancellation">The test-owned cancellation source.</param>
internal sealed class PngCancelAfterWriteStream(CancellationTokenSource cancellation) : MemoryStream
{
    /// <summary>Cancels after a synchronous header or chunk reaches the destination.</summary>
    /// <param name="buffer">The encoded bytes.</param>
    /// <param name="offset">The first byte.</param>
    /// <param name="count">The number of bytes to retain.</param>
    public override void Write(byte[] buffer, int offset, int count)
    {
        base.Write(buffer, offset, count);
        cancellation.Cancel();
    }

    /// <summary>Cancels after a synchronous span is written by the encoder.</summary>
    /// <param name="buffer">The borrowed encoded bytes.</param>
    public override void Write(ReadOnlySpan<byte> buffer)
    {
        base.Write(buffer);
        cancellation.Cancel();
    }

    /// <summary>Writes a borrowed buffer and then cancels subsequent encoder work.</summary>
    /// <param name="buffer">The encoder's current output chunk.</param>
    /// <param name="cancellationToken">Cancellation applied to this physical write.</param>
    /// <returns>Completion after the bytes are retained and cancellation is signaled.</returns>
    public override async ValueTask WriteAsync(ReadOnlyMemory<byte> buffer,
        CancellationToken cancellationToken = default)
    {
        await base.WriteAsync(buffer, cancellationToken).ConfigureAwait(false);
        cancellation.Cancel();
    }

    /// <summary>Routes array-based writes through the same cancellation boundary.</summary>
    /// <param name="buffer">The encoder's output storage.</param>
    /// <param name="offset">The first byte to write.</param>
    /// <param name="count">The number of bytes.</param>
    /// <param name="cancellationToken">Cancellation applied to the physical write.</param>
    /// <returns>Completion after the bytes are written and cancellation is signaled.</returns>
    public override Task WriteAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
    {
        return WriteAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();
    }
}
