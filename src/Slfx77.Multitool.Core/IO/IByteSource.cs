// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.IO;

/// <summary>
///     Read-only bytes at any offset, for viewers. The caller owns it. Reads may run at the same time (a search runs
///     beside the view's reads), so every implementation must allow concurrent ReadAsync calls.
/// </summary>
/// <remarks>
///     <see cref="Length" /> is exact and known before the first read: a host builds a source from decoded bytes,
///     never from a stored or compressed size. A viewer asks for at most 64 KiB per call
///     (<see cref="Slfx77.Multitool.Core.Documents.AssetContentReader.MaximumReadBytes" />); an implementation may
///     accept more. Implementations never write to disk or keep a cache file. Disposal releases only what the source
///     owns: a wrapper over a borrowed accessor, stream or source leaves the borrowed object usable.
/// </remarks>
public interface IByteSource : IAsyncDisposable
{
    /// <summary>Exact length in bytes, known before the first read.</summary>
    long Length { get; }

    /// <summary>RandomAccess: every offset costs the same. ForwardReplay: moving backward reopens and skips.</summary>
    ByteSourceAccess Access { get; }

    /// <summary>Canceled when the underlying source retires (dump closed, browser snapshot replaced).</summary>
    CancellationToken SourceCancellation { get; }

    /// <summary>Copies up to destination.Length bytes starting at offset; short only at Length.</summary>
    /// <param name="offset">The first byte to copy, from zero through <see cref="Length" />.</param>
    /// <param name="destination">The caller's buffer; its length bounds the read.</param>
    /// <param name="cancellationToken">Cancels this read without retiring the source.</param>
    /// <returns>
    ///     min(destination.Length, Length - offset): zero only for an empty destination or at <see cref="Length" />.
    /// </returns>
    /// <exception cref="ArgumentOutOfRangeException">The offset is negative or greater than <see cref="Length" />.</exception>
    /// <exception cref="ObjectDisposedException">The source was disposed.</exception>
    /// <exception cref="OperationCanceledException">The call or the source was canceled.</exception>
    ValueTask<int> ReadAsync(long offset, Memory<byte> destination, CancellationToken cancellationToken);
}
