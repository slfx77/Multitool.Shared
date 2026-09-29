// SPDX-License-Identifier: 0BSD

using System.Buffers;
using System.Security.Cryptography;

namespace Slfx77.Multitool.Core.IO;

/// <summary>Owns a bounded, seekable temporary copy of the remaining bytes of a borrowed input.</summary>
/// <remarks>
///     The input remains open and advances through the copied bytes; an over-limit input advances by at most
///     one additional byte. Source length and seek support are not trusted or required. The returned stream
///     is read-only, begins at zero, and stays valid only until this owner is disposed. Callers must complete
///     all reads before disposing the snapshot; operations on its cursor must not overlap. The temporary
///     file uses delete-on-close semantics and no per-snapshot directory. Working memory is one 64 KiB
///     pooled copy buffer plus fixed stream/hash state; that buffer is returned before creation completes.
/// </remarks>
public sealed class SeekableInputSnapshot : IDisposable
{
    private const int CopyBufferSize = 64 * 1024;
    internal const string TemporaryFilePrefix = "multitool-seekable-";
    private readonly FileStream _owner;
    private readonly ReadOnlyFileRangeStream _stream;

    /// <summary>Retains an initialized temporary file and exposes its fixed extent through a read-only cursor.</summary>
    /// <param name="owner">The private temporary file whose ownership transfers after construction succeeds.</param>
    /// <param name="length">The verified copied byte count.</param>
    /// <param name="sha256">The lowercase SHA-256 of exactly those bytes.</param>
    private SeekableInputSnapshot(FileStream owner, long length, string sha256)
    {
        _stream = new ReadOnlyFileRangeStream(owner.SafeFileHandle, 0, length);
        _owner = owner;
        Length = length;
        Sha256 = sha256;
    }

    /// <summary>Gets the borrowed read-only cursor over this owner's snapshot; its initial position is zero.</summary>
    public Stream Stream => _stream;

    /// <summary>Gets the copied byte count, which remains available after disposal.</summary>
    public long Length { get; }

    /// <summary>Gets the lowercase SHA-256 of the copied bytes, which remains available after disposal.</summary>
    public string Sha256 { get; }

    /// <summary>Closes the borrowed cursor and private temporary file; repeated disposal is harmless.</summary>
    /// <remarks>The input supplied to <see cref="Create" /> is never closed. Do not dispose while a snapshot read is pending.</remarks>
    public void Dispose()
    {
        _stream.Dispose();
        _owner.Dispose();
    }

    /// <summary>Copies the input from its current position to EOF without retaining the encoded payload in memory.</summary>
    /// <param name="input">A borrowed readable stream, never disposed or rewound by this operation.</param>
    /// <param name="maximumBytes">The nonnegative maximum accepted byte count; zero admits only an empty remainder.</param>
    /// <param name="cancellationToken">
    ///     Cancellation checked before temporary creation and at each read, write, and completion
    ///     boundary.
    /// </param>
    /// <returns>An owning snapshot whose read-only stream is positioned at zero.</returns>
    /// <exception cref="ArgumentNullException">The input is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The byte limit is negative.</exception>
    /// <exception cref="ArgumentException">The input is not readable.</exception>
    /// <exception cref="NotSupportedException">The input has more remaining bytes than the limit.</exception>
    /// <exception cref="OperationCanceledException">Cancellation is observed; any temporary file is closed and deleted.</exception>
    /// <exception cref="IOException">Reading, temporary-file creation, writing, or flushing fails.</exception>
    /// <exception cref="UnauthorizedAccessException">Temporary storage cannot be accessed.</exception>
    /// <remarks>Failure never disposes the input. Its cursor retains any advancement made before the failure.</remarks>
    public static SeekableInputSnapshot Create(Stream input, long maximumBytes,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(input);
        ArgumentOutOfRangeException.ThrowIfNegative(maximumBytes);
        if (!input.CanRead) throw new ArgumentException("The snapshot input must be readable.", nameof(input));
        cancellationToken.ThrowIfCancellationRequested();

        var path = Path.Combine(Path.GetTempPath(), TemporaryFilePrefix + Guid.NewGuid().ToString("N") + ".tmp");
        cancellationToken.ThrowIfCancellationRequested();
        var temporary = new FileStream(path, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None,
            1, FileOptions.DeleteOnClose | FileOptions.RandomAccess);
        try
        {
            var (length, sha256) = Copy(input, temporary, maximumBytes, cancellationToken);
            return new SeekableInputSnapshot(temporary, length, sha256);
        }
        catch
        {
            temporary.Dispose();
            throw;
        }
    }

    /// <summary>Copies and hashes bounded chunks, probing one additional byte only when needed to reject an overflow.</summary>
    /// <param name="input">The borrowed stream at its current cursor.</param>
    /// <param name="output">The private temporary file, retained by the caller.</param>
    /// <param name="maximumBytes">The maximum allowed copied extent.</param>
    /// <param name="cancellationToken">Cancellation checked around input and output I/O.</param>
    /// <returns>The completed file extent and digest.</returns>
    private static (long Length, string Sha256) Copy(Stream input, FileStream output, long maximumBytes,
        CancellationToken cancellationToken)
    {
        var buffer = ArrayPool<byte>.Shared.Rent(CopyBufferSize);
        try
        {
            using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            long total = 0;
            while (true)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var remaining = maximumBytes - total;
                var requested = remaining >= CopyBufferSize ? CopyBufferSize : (int)remaining + 1;
                var read = input.Read(buffer.AsSpan(0, requested));
                cancellationToken.ThrowIfCancellationRequested();
                if ((uint)read > (uint)requested)
                    throw new IOException("The snapshot input returned an invalid read count.");
                if (read == 0) break;
                if (read > remaining)
                    throw new NotSupportedException("The snapshot input exceeds the allowed byte count.");
                output.Write(buffer.AsSpan(0, read));
                cancellationToken.ThrowIfCancellationRequested();
                hash.AppendData(buffer, 0, read);
                total += read;
            }

            cancellationToken.ThrowIfCancellationRequested();
            output.Flush();
            cancellationToken.ThrowIfCancellationRequested();
            return (total, Convert.ToHexStringLower(hash.GetHashAndReset()));
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(buffer, true);
        }
    }
}
