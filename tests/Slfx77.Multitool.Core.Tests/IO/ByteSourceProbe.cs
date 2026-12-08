// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.IO;

namespace Slfx77.Multitool.Core.Tests.IO;

/// <summary>A synthetic byte source whose byte at offset i is i mod 251; it records every read and disposal.</summary>
internal sealed class ByteSourceProbe : IByteSource
{
    private readonly List<(long Offset, int Count)> _reads = [];

    /// <summary>Describes the synthetic source.</summary>
    /// <param name="length">The source length.</param>
    /// <param name="access">The access the probe reports.</param>
    /// <param name="sourceCancellation">The retirement token the probe reports.</param>
    internal ByteSourceProbe(long length, ByteSourceAccess access = ByteSourceAccess.RandomAccess,
        CancellationToken sourceCancellation = default)
    {
        Length = length;
        Access = access;
        SourceCancellation = sourceCancellation;
    }

    /// <summary>The source length.</summary>
    public long Length { get; }

    /// <summary>The access given at construction.</summary>
    public ByteSourceAccess Access { get; }

    /// <summary>The retirement token given at construction.</summary>
    public CancellationToken SourceCancellation { get; }

    /// <summary>Each read's offset and returned count, in order.</summary>
    internal IReadOnlyList<(long Offset, int Count)> Reads => _reads;

    /// <summary>How many times the probe was disposed.</summary>
    internal int Disposals { get; private set; }

    /// <summary>The byte at an offset.</summary>
    /// <param name="offset">The offset.</param>
    /// <returns>offset mod 251.</returns>
    internal static byte ByteAt(long offset) => (byte)(offset % 251);

    /// <summary>Fills the destination with the synthetic bytes and records the read.</summary>
    /// <param name="offset">The first byte, from zero through the length.</param>
    /// <param name="destination">The buffer to fill.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>The count copied.</returns>
    public ValueTask<int> ReadAsync(long offset, Memory<byte> destination, CancellationToken cancellationToken)
    {
        ObjectDisposedException.ThrowIf(Disposals > 0, this);
        ArgumentOutOfRangeException.ThrowIfNegative(offset);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(offset, Length);
        cancellationToken.ThrowIfCancellationRequested();
        var count = (int)Math.Min(destination.Length, Length - offset);
        var span = destination.Span;
        for (var index = 0; index < count; index++)
        {
            span[index] = ByteAt(offset + index);
        }

        _reads.Add((offset, count));
        return ValueTask.FromResult(count);
    }

    /// <summary>Counts the disposal.</summary>
    /// <returns>A completed task.</returns>
    public ValueTask DisposeAsync()
    {
        Disposals++;
        return ValueTask.CompletedTask;
    }
}
