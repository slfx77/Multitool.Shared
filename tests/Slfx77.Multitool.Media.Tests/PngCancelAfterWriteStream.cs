namespace Slfx77.Multitool.Media.Tests;

/// <summary>Cancels immediately after an encoder's first physical asynchronous write.</summary>
/// <param name="cancellation">The test-owned cancellation source.</param>
internal sealed class PngCancelAfterWriteStream(CancellationTokenSource cancellation) : MemoryStream
{
    /// <summary>Writes a borrowed buffer and then cancels subsequent encoder work.</summary>
    /// <param name="buffer">The encoder's current output chunk.</param>
    /// <param name="cancellationToken">Cancellation applied to this physical write.</param>
    /// <returns>Completion after the bytes are retained and cancellation is signaled.</returns>
    public override async ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default)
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
    public override Task WriteAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) =>
        WriteAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();
}
