// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Media.Tests;

/// <summary>Forces forward inspection through short reads and rejects accidental geometry queries.</summary>
internal sealed class XboxImaAdpcmForwardStream(byte[] bytes, Action? afterRead = null) : MemoryStream(bytes, false)
{
    internal int MaximumRequest { get; private set; }

    /// <summary>Reports false so consumers use their forward-only input path.</summary>
    public override bool CanSeek => false;

    /// <summary>Rejects length queries so forward inspection cannot depend on known input size.</summary>
    public override long Length => throw new NotSupportedException();

    /// <summary>Rejects both position queries and assignments to expose seek-dependent consumer behavior.</summary>
    public override long Position
    {
        get => throw new NotSupportedException();
        set => throw new NotSupportedException();
    }

    /// <summary>
    ///     Checks cancellation, records the full requested buffer size, reads at most three bytes synchronously and
    ///     invokes the callback before returning the count.
    /// </summary>
    /// <param name="buffer">Destination whose full length is recorded even though each read is limited to three bytes.</param>
    /// <param name="cancellationToken">
    ///     Token checked before reading; callback-triggered cancellation is not checked again
    ///     here.
    /// </param>
    public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        MaximumRequest = Math.Max(MaximumRequest, buffer.Length);
        var count = Read(buffer.Span[..Math.Min(3, buffer.Length)]);
        afterRead?.Invoke();
        return ValueTask.FromResult(count);
    }
}
