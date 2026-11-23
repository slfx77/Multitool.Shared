// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Media.Tests;

/// <summary>Cancels image preparation after one physical encoded read while retaining ordinary seek and disposal behavior.</summary>
internal sealed class ThumbnailCancelAfterReadStream : MemoryStream
{
    private readonly CancellationTokenSource _cancellation;

    /// <summary>Borrows the test's cancellation signal and wraps immutable fixture bytes.</summary>
    /// <param name="bytes">The encoded fixture storage.</param>
    /// <param name="cancellation">The signal set after every physical read.</param>
    public ThumbnailCancelAfterReadStream(byte[] bytes, CancellationTokenSource cancellation)
        : base(bytes, false)
    {
        _cancellation = cancellation;
    }

    /// <summary>Gets the number of completed physical reads, including zero-byte end reads.</summary>
    public int ReadCount { get; private set; }

    /// <summary>Reads a span before signaling cancellation to the decoder.</summary>
    /// <param name="buffer">The decoder's borrowed destination.</param>
    /// <returns>The bytes copied by the underlying memory stream.</returns>
    public override int Read(Span<byte> buffer)
    {
        var scratch = new byte[Math.Min(buffer.Length, 64)];
        var read = base.Read(scratch, 0, scratch.Length);
        scratch.AsSpan(0, read).CopyTo(buffer);
        ReadCount++;
        _cancellation.Cancel();
        return read;
    }

    /// <summary>Routes array reads through the same physical-read cancellation boundary.</summary>
    /// <param name="buffer">The decoder's borrowed destination.</param>
    /// <param name="offset">The first destination index.</param>
    /// <param name="count">The maximum requested byte count.</param>
    /// <returns>The bytes copied before cancellation is signaled.</returns>
    public override int Read(byte[] buffer, int offset, int count)
    {
        return Read(buffer.AsSpan(offset, count));
    }

    /// <summary>Checks request cancellation and reads fixture bytes without losing the test's cancellation boundary.</summary>
    /// <param name="buffer">The decoder's borrowed destination.</param>
    /// <param name="cancellationToken">The decoder's request token.</param>
    /// <returns>A completed read or a canceled asynchronous result.</returns>
    public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
    {
        if (cancellationToken.IsCancellationRequested)
        {
            return ValueTask.FromCanceled<int>(cancellationToken);
        }

        return ValueTask.FromResult(Read(buffer.Span));
    }

    /// <summary>Routes asynchronous array reads through the memory overload.</summary>
    /// <param name="buffer">The decoder's borrowed destination.</param>
    /// <param name="offset">The first destination index.</param>
    /// <param name="count">The maximum requested byte count.</param>
    /// <param name="cancellationToken">The decoder's request token.</param>
    /// <returns>Completion after the physical read and cancellation signal.</returns>
    public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
    {
        return ReadAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();
    }
}
