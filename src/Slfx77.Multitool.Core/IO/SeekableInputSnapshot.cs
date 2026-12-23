// SPDX-License-Identifier: 0BSD

using System.Buffers;
using System.Security.Cryptography;

namespace Slfx77.Multitool.Core.IO;

/// <summary>Owns a bounded, seekable temporary snapshot of borrowed input or generated output.</summary>
/// <remarks>
///     The input remains open and advances through the copied bytes; an over-limit input advances by at most
///     one additional byte. Source length and seek support are not trusted or required. The returned stream
///     is read-only, begins at zero, and stays valid only until this owner is disposed. Callers must complete
///     all reads before disposing the snapshot; operations on its cursor must not overlap. The temporary
///     file uses delete-on-close semantics and no per-snapshot directory. Working memory is one 64 KiB
///     pooled copy buffer plus fixed stream/hash state; that buffer is returned before creation completes.
///     Generated output uses a borrowed forward-write-only cursor and fixed hash state instead of a copy
///     buffer. Its producer must finish synchronous writes before returning and cannot retain write admission.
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
    /// <remarks>The input supplied to <see cref="Create(Stream, long, CancellationToken)" /> is never closed. Do not dispose while a snapshot read is pending.</remarks>
    public void Dispose()
    {
        _stream.Dispose();
        _owner.Dispose();
    }

    /// <summary>Opens an independent bounded cursor without copying bytes or moving the original snapshot cursor.</summary>
    /// <param name="offset">The first captured byte exposed by the cursor.</param>
    /// <param name="length">The number of captured bytes exposed by the cursor.</param>
    /// <param name="cancellationToken">Cancels admission; subsequent reads accept their own tokens.</param>
    /// <returns>A caller-owned cursor borrowing this snapshot's backing handle.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The requested range exceeds the captured extent.</exception>
    /// <exception cref="ObjectDisposedException">This snapshot has been retired.</exception>
    /// <remarks>
    ///     Keep this snapshot alive until the cursor is disposed and its reads finish. Separate cursors
    ///     use independent file offsets and may read concurrently; this method adds no ownership lease.
    /// </remarks>
    public Stream OpenRead(long offset, long length, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return new ReadOnlyFileRangeStream(_owner.SafeFileHandle, offset, length);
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
    /// <remarks>
    ///     Failure never disposes the input. Its cursor retains any advancement made before the failure.
    ///     If private-file retirement also fails, the primary failure is preserved; Data contains
    ///     "SeekableInputSnapshot.InputCleanupFailure" and the retryable owner under
    ///     "SeekableInputSnapshot.InputRetirement".
    /// </remarks>
    public static SeekableInputSnapshot Create(Stream input, long maximumBytes,
        CancellationToken cancellationToken = default) =>
        Create(input, maximumBytes, Path.GetTempPath(), cancellationToken);

    /// <summary>Copies the input into a private file created in the given directory; see the public overload.</summary>
    /// <param name="input">A borrowed readable stream, never disposed or rewound by this operation.</param>
    /// <param name="maximumBytes">The nonnegative maximum accepted byte count.</param>
    /// <param name="temporaryDirectory">The existing directory that holds the private file.</param>
    /// <param name="cancellationToken">Cancellation checked as in the public overload.</param>
    /// <returns>An owning snapshot whose read-only stream is positioned at zero.</returns>
    internal static SeekableInputSnapshot Create(Stream input, long maximumBytes, string temporaryDirectory,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(input);
        ArgumentOutOfRangeException.ThrowIfNegative(maximumBytes);
        if (!input.CanRead)
        {
            throw new ArgumentException("The snapshot input must be readable.", nameof(input));
        }

        cancellationToken.ThrowIfCancellationRequested();

        var temporary = CreateTemporary(temporaryDirectory, cancellationToken);
        try
        {
            var (length, sha256) = Copy(input, temporary, maximumBytes, cancellationToken);
            return new SeekableInputSnapshot(temporary, length, sha256);
        }
        catch (Exception failure)
        {
            RetireFailedTemporary(temporary, failure);
            throw;
        }
    }

    /// <summary>Runs a synchronous producer into a bounded private file and exposes only its completed bytes.</summary>
    /// <param name="write">The producer, given a borrowed forward-write-only cursor and the original cancellation token.</param>
    /// <param name="maximumBytes">The nonnegative maximum output extent; an overflowing write is rejected before it begins.</param>
    /// <param name="cancellationToken">
    ///     Cancellation checked before creation, around writes and flushes, and after the producer
    ///     returns.
    /// </param>
    /// <returns>An owning read-only snapshot at zero with an incremental digest of exactly the written bytes.</returns>
    /// <exception cref="ArgumentNullException">The producer is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The byte limit is negative.</exception>
    /// <exception cref="NotSupportedException">The producer attempts to exceed the limit, read, seek, or resize its cursor.</exception>
    /// <exception cref="OperationCanceledException">Cancellation is observed before publication.</exception>
    /// <exception cref="IOException">Private-file creation, writing, or flushing fails.</exception>
    /// <exception cref="UnauthorizedAccessException">Temporary storage cannot be accessed.</exception>
    /// <remarks>
    ///     The cursor never exposes or owns the FileStream. Disposing it closes only write admission; retained
    ///     writes fail after producer completion, including failure. Producer operations must not overlap and
    ///     asynchronous work must be completed before returning. Producer failures propagate unchanged.
    ///     A write, hash, flush, or post-I/O cancellation failure closes admission and prevents publication even
    ///     if the producer catches it; the original first output failure is rethrown before admitting a snapshot.
    ///     The maximum bounds logical temporary-file bytes, not filesystem allocation overhead or producer
    ///     memory. Independent retirement failure is retained using the same Data keys as Create.
    /// </remarks>
    public static SeekableInputSnapshot CreateGenerated(Action<Stream, CancellationToken> write, long maximumBytes,
        CancellationToken cancellationToken = default) =>
        CreateGenerated(write, maximumBytes, Path.GetTempPath(), cancellationToken);

    /// <summary>Runs the producer into a private file created in the given directory; see the public overload.</summary>
    /// <param name="write">The producer, given a borrowed forward-write-only cursor and the original cancellation token.</param>
    /// <param name="maximumBytes">The nonnegative maximum output extent.</param>
    /// <param name="temporaryDirectory">The existing directory that holds the private file.</param>
    /// <param name="cancellationToken">Cancellation checked as in the public overload.</param>
    /// <returns>An owning read-only snapshot at zero with an incremental digest of exactly the written bytes.</returns>
    internal static SeekableInputSnapshot CreateGenerated(Action<Stream, CancellationToken> write, long maximumBytes,
        string temporaryDirectory, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(write);
        ArgumentOutOfRangeException.ThrowIfNegative(maximumBytes);
        cancellationToken.ThrowIfCancellationRequested();

        var temporary = CreateTemporary(temporaryDirectory, cancellationToken);
        try
        {
            using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            var output = new SnapshotGeneratedWriteStream(temporary, hash, maximumBytes, cancellationToken);
            try
            {
                write(output, cancellationToken);
            }
            finally
            {
                output.Dispose();
            }

            output.ThrowIfFailed();
            cancellationToken.ThrowIfCancellationRequested();
            temporary.Flush();
            cancellationToken.ThrowIfCancellationRequested();
            return new SeekableInputSnapshot(temporary, output.Length,
                Convert.ToHexStringLower(hash.GetHashAndReset()));
        }
        catch (Exception failure)
        {
            RetireFailedTemporary(temporary, failure);
            throw;
        }
    }

    /// <summary>Creates the single delete-on-close owner used by copied and generated snapshots.</summary>
    /// <param name="directory">The existing directory that holds the private file.</param>
    /// <param name="cancellationToken">Cancellation checked after resolving the temporary path and before creating it.</param>
    /// <returns>The private writable temporary-file owner.</returns>
    private static FileStream CreateTemporary(string directory, CancellationToken cancellationToken)
    {
        var path = Path.Combine(directory, TemporaryFilePrefix + Guid.NewGuid().ToString("N") + ".tmp");
        cancellationToken.ThrowIfCancellationRequested();
        return new FileStream(path, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None,
            1, FileOptions.DeleteOnClose | FileOptions.RandomAccess);
    }

    /// <summary>Attempts failed preparation's retirement while preserving its primary exception and any retryable owner.</summary>
    /// <param name="temporary">The original private temporary-file owner; no replacement owner is created.</param>
    /// <param name="failure">The failure to propagate after independently attempting cleanup.</param>
    private static void RetireFailedTemporary(FileStream temporary, Exception failure)
    {
        try
        {
            temporary.Dispose();
        }
        catch (Exception cleanupFailure)
        {
            failure.Data["SeekableInputSnapshot.InputCleanupFailure"] = cleanupFailure;
            failure.Data["SeekableInputSnapshot.InputRetirement"] = temporary;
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
                {
                    throw new IOException("The snapshot input returned an invalid read count.");
                }

                if (read == 0)
                {
                    break;
                }

                if (read > remaining)
                {
                    throw new NotSupportedException("The snapshot input exceeds the allowed byte count.");
                }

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
