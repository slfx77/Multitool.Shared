// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Media.Tests;

/// <summary>Retains an actual synchronous PNG write before throwing one caller-supplied I/O failure.</summary>
/// <param name="failure">The exact failure expected to escape encoding without replacement.</param>
/// <param name="beforeFailure">An optional callback, used to cancel concurrently with the original I/O failure.</param>
internal sealed class PngBorrowedImageFailureStream(IOException failure, Action? beforeFailure = null) : MemoryStream
{
    /// <summary>Retains the encoder's array write, then reports the original failure.</summary>
    /// <param name="buffer">The borrowed encoded bytes.</param>
    /// <param name="offset">The first byte to retain.</param>
    /// <param name="count">The number of bytes to retain.</param>
    /// <exception cref="IOException">The supplied failure is thrown unchanged after the physical write.</exception>
    public override void Write(byte[] buffer, int offset, int count)
    {
        base.Write(buffer, offset, count);
        beforeFailure?.Invoke();
        throw failure;
    }

    /// <summary>Retains the encoder's span write, then reports the original failure.</summary>
    /// <param name="buffer">The borrowed encoded bytes.</param>
    /// <exception cref="IOException">The supplied failure is thrown unchanged after the physical write.</exception>
    public override void Write(ReadOnlySpan<byte> buffer)
    {
        base.Write(buffer);
        beforeFailure?.Invoke();
        throw failure;
    }
}
