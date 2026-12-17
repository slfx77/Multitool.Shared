// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Media.Tests;

/// <summary>Injects cancellation after encoded bytes were consumed, without interrupting a native operation.</summary>
internal sealed class XboxImaAdpcmObservedStream(byte[] bytes) : MemoryStream(bytes, false)
{
    internal Action? AfterRead { get; set; }

    /// <summary>
    ///     Checks cancellation, consumes bytes synchronously and invokes the callback before returning the consumed
    ///     count.
    /// </summary>
    /// <param name="buffer">Destination passed to the inherited memory-stream read.</param>
    /// <param name="cancellationToken">
    ///     Token checked before consumption; cancellation raised by the callback is left for the
    ///     caller to observe.
    /// </param>
    public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var count = Read(buffer.Span);
        AfterRead?.Invoke();
        return ValueTask.FromResult(count);
    }
}
