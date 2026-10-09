using System.Runtime.ExceptionServices;

namespace Slfx77.Multitool.Media.Processes;

/// <summary>Owns a bounded temporary copy that a child process can reopen and seek by pathname.</summary>
/// <remarks>
///     The caller supplies an already protected source and awaits every child reader before disposing this owner.
///     Copying does not provide an atomic observation of arbitrary concurrent source changes or protect against
///     interference by the same user. Windows retains a read-only FileShare.Read handle; Unix uses a private
///     directory and user-only file permissions. Temporary disk usage is bounded independently from managed memory.
/// </remarks>
public sealed class MediaProcessInputFile : IAsyncDisposable
{
    private const int CopyBufferBytes = 64 * 1024;
    private readonly string _directory;
    private readonly object _disposeGate = new();
    private readonly FileStream _readHandle;
    private Task? _disposeTask;

    /// <summary>Publishes a flushed file whose retained read handle already protects ordinary Windows sharing.</summary>
    /// <param name="path">The exact exclusively created input pathname.</param>
    /// <param name="directory">The exact exclusively created containing directory.</param>
    /// <param name="length">The copied byte count.</param>
    /// <param name="readHandle">The read-only handle transferred to this owner.</param>
    private MediaProcessInputFile(string path, string directory, long length, FileStream readHandle)
    {
        Path = path;
        Length = length;
        _directory = directory;
        _readHandle = readHandle;
    }

    /// <summary>Gets the fixed-basename input pathname, valid until disposal begins.</summary>
    public string Path { get; }

    /// <summary>Gets the number of bytes copied from the caller's original position through end of stream.</summary>
    public long Length { get; }

    /// <summary>Closes the retained read handle and removes only this owner's exact file and empty directory.</summary>
    /// <returns>The same cleanup completion for repeated or concurrent disposal calls, including its failure.</returns>
    /// <exception cref="IOException">A child still holds incompatible access or temporary storage cannot be removed.</exception>
    /// <remarks>
    ///     No child is terminated here. Await owned processes before disposal; unexpected directory entries remain
    ///     intact.
    /// </remarks>
    public ValueTask DisposeAsync()
    {
        lock (_disposeGate)
        {
            _disposeTask ??= CleanupAsync(null, _readHandle, Path, _directory);
            return new ValueTask(_disposeTask);
        }
    }

    /// <summary>Copies a borrowed readable source from its current position without buffering the entire payload.</summary>
    /// <param name="borrowedInput">Readable, already protected input; may be forward-only and remains open after copying.</param>
    /// <param name="maximumBytes">Inclusive nonnegative temporary-file byte limit; zero admits only an empty remainder.</param>
    /// <param name="cancellationToken">Cancels copying and prevents publication after observed cancellation.</param>
    /// <returns>An owner whose flushed input can be reopened for reading and seeking by an owned child process.</returns>
    /// <exception cref="ArgumentException">The borrowed stream cannot be read, or an argument is invalid.</exception>
    /// <exception cref="InvalidDataException">The remaining input exceeds the requested byte limit.</exception>
    /// <exception cref="IOException">Temporary storage, copying, flushing or publication fails.</exception>
    /// <exception cref="OperationCanceledException">Cancellation is observed, using the caller's token.</exception>
    /// <remarks>
    ///     Uses one 64 KiB copy buffer plus fixed stream buffers. Reads at most maximumBytes + 1 bytes to distinguish
    ///     an exact boundary from overflow, and never writes the extra byte. Copying advances the borrowed source;
    ///     it never queries Length or Position, seeks, or restores consumed bytes after failure. Unknown lengths are valid.
    ///     Filesystem calls and stream implementations retain their own cancellation and blocking behavior.
    ///     Failed creation attempts exact-file and empty-directory cleanup; an additional cleanup error is attached
    ///     to the original exception's Data under MediaProcessInputFile.CleanupFailure.
    /// </remarks>
    public static ValueTask<MediaProcessInputFile> CreateAsync(Stream borrowedInput, long maximumBytes,
        CancellationToken cancellationToken = default)
    {
        return CreateAsync(borrowedInput, maximumBytes, null, cancellationToken);
    }

    /// <summary>Allows portable tests to identify exact failed-copy leftovers inside their own temporary parent.</summary>
    /// <param name="borrowedInput">Borrowed readable, protected source; seeking and a known length are not required.</param>
    /// <param name="maximumBytes">Inclusive nonnegative copied-byte ceiling.</param>
    /// <param name="temporaryParent">
    ///     Existing caller-owned directory on the system temporary filesystem, or null for
    ///     production.
    /// </param>
    /// <param name="cancellationToken">The request lifetime.</param>
    /// <returns>A flushed child-readable input owner; the supplied parent is never deleted.</returns>
    /// <remarks>The exclusive private directory is moved beneath the parent before copying; a cross-volume move may fail.</remarks>
    internal static async ValueTask<MediaProcessInputFile> CreateAsync(Stream borrowedInput, long maximumBytes,
        string? temporaryParent, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(borrowedInput);
        ArgumentOutOfRangeException.ThrowIfNegative(maximumBytes);
        if (!borrowedInput.CanRead)
        {
            throw new ArgumentException("A process input must be readable.", nameof(borrowedInput));
        }

        string? directory = null;
        string? path = null;
        FileStream? copyHandle = null;
        FileStream? readHandle = null;
        var ownsFile = false;
        try
        {
            // On Unix the runtime uses mkdtemp, creating the directory with user-only permissions.
            directory = Directory.CreateTempSubdirectory("multitool-media-input-").FullName;
            if (temporaryParent is not null)
            {
                var destination = System.IO.Path.Combine(System.IO.Path.GetFullPath(temporaryParent),
                    System.IO.Path.GetFileName(directory));
                Directory.Move(directory, destination);
                directory = destination;
            }

            cancellationToken.ThrowIfCancellationRequested();
            path = System.IO.Path.Combine(directory, "input.bin");
            var options = new FileStreamOptions
            {
                Mode = FileMode.CreateNew,
                Access = FileAccess.Write,
                Share = FileShare.None,
                BufferSize = CopyBufferBytes,
                Options = FileOptions.Asynchronous | FileOptions.SequentialScan
            };
            if (!OperatingSystem.IsWindows())
                options.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;
            copyHandle = new FileStream(path, options);
            ownsFile = true;
            var length = await CopyAsync(borrowedInput, copyHandle, maximumBytes, cancellationToken)
                .ConfigureAwait(false);
            await copyHandle.FlushAsync(cancellationToken).ConfigureAwait(false);
            await copyHandle.DisposeAsync().ConfigureAwait(false);
            copyHandle = null;
            cancellationToken.ThrowIfCancellationRequested();
            // Retaining a writer would reject child readers that request FileShare.Read themselves.
            readHandle = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read,
                CopyBufferBytes, FileOptions.Asynchronous | FileOptions.RandomAccess);
            cancellationToken.ThrowIfCancellationRequested();
            return new MediaProcessInputFile(path, directory, length, readHandle);
        }
        catch (Exception failure)
        {
            try
            {
                await CleanupAsync(copyHandle, readHandle, ownsFile ? path : null, directory).ConfigureAwait(false);
            }
            catch (Exception cleanupFailure)
            {
                failure.Data["MediaProcessInputFile.CleanupFailure"] = cleanupFailure;
            }

            if (cancellationToken.IsCancellationRequested)
                throw new OperationCanceledException("Process input copying was canceled.", failure, cancellationToken);
            throw;
        }
    }

    /// <summary>Copies to the inclusive disk cap and consumes one extra byte only when needed to reject overflow.</summary>
    /// <param name="input">Borrowed readable source; only sequential reads advance its current position.</param>
    /// <param name="output">Exclusively owned empty destination.</param>
    /// <param name="maximumBytes">Inclusive byte ceiling, including zero and long.MaxValue.</param>
    /// <param name="cancellationToken">The request lifetime.</param>
    /// <returns>The actual copied length, excluding an overflow byte that is never written.</returns>
    private static async ValueTask<long> CopyAsync(Stream input, Stream output, long maximumBytes,
        CancellationToken cancellationToken)
    {
        var buffer = new byte[CopyBufferBytes];
        long total = 0;
        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var remaining = maximumBytes - total;
            var requested = remaining >= buffer.Length ? buffer.Length : (int)remaining + 1;
            var read = await input.ReadAsync(buffer.AsMemory(0, requested), cancellationToken).ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
            if (read == 0) return total;
            if (read > remaining)
                throw new InvalidDataException("The process input exceeded its configured byte limit.");
            await output.WriteAsync(buffer.AsMemory(0, read), cancellationToken).ConfigureAwait(false);
            total += read;
        }
    }

    /// <summary>Attempts every owned cleanup step and rethrows the first cleanup error after the remaining attempts.</summary>
    /// <param name="copyHandle">A partially completed writer, when creation failed.</param>
    /// <param name="readHandle">An acquired child-readable handle, when present.</param>
    /// <param name="path">The exact file only when exclusive creation succeeded.</param>
    /// <param name="directory">The exclusively created directory, deleted only if empty.</param>
    /// <returns>Completion of handle release and exact-path deletion.</returns>
    private static async Task CleanupAsync(FileStream? copyHandle, FileStream? readHandle, string? path,
        string? directory)
    {
        Exception? failure = null;
        try
        {
            if (copyHandle is not null) await copyHandle.DisposeAsync().ConfigureAwait(false);
        }
        catch (Exception error)
        {
            failure = error;
        }

        try
        {
            if (readHandle is not null) await readHandle.DisposeAsync().ConfigureAwait(false);
        }
        catch (Exception error)
        {
            failure ??= error;
        }

        try
        {
            if (path is not null) File.Delete(path);
        }
        catch (Exception error)
        {
            failure ??= error;
        }

        try
        {
            if (directory is not null) Directory.Delete(directory, false);
        }
        catch (Exception error)
        {
            failure ??= error;
        }

        if (failure is not null) ExceptionDispatchInfo.Capture(failure).Throw();
    }
}
