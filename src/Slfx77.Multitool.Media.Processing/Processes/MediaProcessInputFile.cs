using System.Buffers;
using System.Text;
using Slfx77.Multitool.Core.Media;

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

    /// <summary>Identifies the exact exclusively created input file retained after failed preparation cleanup.</summary>
    public const string PreparedInputPathDataKey = "MediaProcessInputFile.PreparedInputPath";

    private static readonly string[] WindowsDeviceNames = ["CON", "PRN", "AUX", "NUL", "CLOCK$", "CONIN$", "CONOUT$"];
    private readonly MediaInputOwner _retirement;

    /// <summary>Publishes a flushed file whose retained read handle already protects ordinary Windows sharing.</summary>
    /// <param name="path">The exact exclusively created input pathname.</param>
    /// <param name="length">The copied byte count.</param>
    /// <param name="retirement">The read-only handle followed by its exact file and empty directory.</param>
    private MediaProcessInputFile(string path, long length, MediaInputOwner retirement)
    {
        Path = path;
        Length = length;
        _retirement = retirement;
    }

    /// <summary>Gets the exact prepared input pathname, valid until disposal begins.</summary>
    public string Path { get; }

    /// <summary>Gets the number of bytes copied from the caller's original position through end of stream.</summary>
    public long Length { get; }

    /// <summary>Closes the retained read handle and removes only this owner's exact file and empty directory.</summary>
    /// <returns>The same active or successful cleanup completion; a completed failure admits an explicit new retry.</returns>
    /// <exception cref="IOException">A child still holds incompatible access or temporary storage cannot be removed.</exception>
    /// <remarks>
    ///     No child is terminated here. Await owned processes before disposal; unexpected directory entries remain
    ///     intact.
    /// </remarks>
    public ValueTask DisposeAsync()
    {
        return _retirement.DisposeAsync();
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
    internal static ValueTask<MediaProcessInputFile> CreateAsync(Stream borrowedInput, long maximumBytes,
        string? temporaryParent, CancellationToken cancellationToken = default)
    {
        return CreateCoreAsync(borrowedInput, maximumBytes, ".bin", temporaryParent, false, cancellationToken);
    }

    /// <summary>Copies bounded input into a typed private file beneath the caller's output area or the system temporary area.</summary>
    /// <param name="borrowedInput">The readable protected source, left open and advanced only by bounded reads.</param>
    /// <param name="maximumBytes">The inclusive nonnegative copied-byte limit.</param>
    /// <param name="extension">
    ///     A period followed by one to sixteen ASCII letters or digits, used only as a decoder filename
    ///     hint.
    /// </param>
    /// <param name="parentDirectory">An existing caller-owned parent on any volume, or null for the default temporary area.</param>
    /// <param name="cancellationToken">Cancels preparation and prevents publication after observed cancellation.</param>
    /// <returns>An owner retaining ordinary Windows read-only sharing protection and private Unix storage permissions.</returns>
    /// <exception cref="ArgumentException">The source, extension or copied-byte declaration is invalid.</exception>
    /// <exception cref="InvalidDataException">The remaining input exceeds the inclusive copied-byte limit.</exception>
    /// <exception cref="IOException">Preparation or owned-input cleanup fails.</exception>
    /// <exception cref="OperationCanceledException">The original caller token is canceled.</exception>
    /// <remarks>
    ///     The supplied parent is never deleted. A new private child is created directly on its volume.
    ///     Failed cleanup retains ordered prerequisites under StreamingMediaProcess.RetirementDataKey, with an independent
    ///     cleanup diagnostic and the exact adopted file under PreparedInputPathDataKey. The borrowed input remains
    ///     caller-owned.
    /// </remarks>
    public static ValueTask<MediaProcessInputFile> CreateWithExtensionAsync(Stream borrowedInput, long maximumBytes,
        string extension, string? parentDirectory = null, CancellationToken cancellationToken = default)
    {
        return CreateCoreAsync(borrowedInput, maximumBytes, extension, parentDirectory, true, cancellationToken);
    }

    /// <summary>Copies bounded input into a private file preserving its exact original leaf name.</summary>
    /// <param name="borrowedInput">The readable protected source, left open and advanced only by bounded reads.</param>
    /// <param name="maximumBytes">The inclusive nonnegative copied-byte limit.</param>
    /// <param name="fileName">A safe portable leaf name, preserved without normalization, truncation or renaming.</param>
    /// <param name="parentDirectory">An existing caller-owned parent on any volume, or null for the default temporary area.</param>
    /// <param name="cancellationToken">Cancels preparation and prevents publication after observed cancellation.</param>
    /// <returns>The existing owner retaining the exact name, read protection and ordered retryable storage cleanup.</returns>
    /// <exception cref="ArgumentException">The source, byte limit or portable leaf declaration is invalid.</exception>
    /// <exception cref="InvalidDataException">The remaining input exceeds the inclusive copied-byte limit.</exception>
    /// <exception cref="IOException">Preparation or owned-input cleanup fails.</exception>
    /// <exception cref="OperationCanceledException">The original caller token is canceled.</exception>
    /// <remarks>
    ///     Names may contain well-formed Unicode, spaces and multiple dots, or have no extension. Preflight rejects
    ///     malformed UTF-16, path separators, control characters, Windows-invalid characters, trailing spaces or dots,
    ///     and reserved Windows device stems.
    ///     The caller extracts an archive leaf before this call; unsafe names are rejected rather than rewritten.
    ///     Cancellation, source capability and limit checks retain the extension overload's ordering. Failed preparation
    ///     uses the same retirement marker and exact-file cleanup; the borrowed source and caller parent are never owned.
    /// </remarks>
    public static ValueTask<MediaProcessInputFile> CreateWithFileNameAsync(Stream borrowedInput, long maximumBytes,
        string fileName, string? parentDirectory = null, CancellationToken cancellationToken = default)
    {
        return CreateCoreAsync(borrowedInput, maximumBytes, fileName, parentDirectory, true, cancellationToken,
            true);
    }

    /// <summary>Uses the existing bounded copier while retaining exact partial storage and failed handle releases.</summary>
    /// <param name="borrowedInput">The protected source whose ownership remains with its caller.</param>
    /// <param name="maximumBytes">The existing inclusive copy cap.</param>
    /// <param name="name">The extension hint or exact original leaf, validated after source and byte-limit checks.</param>
    /// <param name="parentDirectory">An optional existing caller-owned parent.</param>
    /// <param name="createInParent">
    ///     Whether to create directly in that parent instead of retaining the legacy test-parent
    ///     move.
    /// </param>
    /// <param name="cancellationToken">The original preparation lifetime.</param>
    /// <param name="preserveFileName">Whether the name is an exact portable leaf instead of an extension hint.</param>
    /// <returns>The flushed read-protected file owner.</returns>
    private static async ValueTask<MediaProcessInputFile> CreateCoreAsync(Stream borrowedInput, long maximumBytes,
        string name, string? parentDirectory, bool createInParent, CancellationToken cancellationToken,
        bool preserveFileName = false)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(borrowedInput);
        ArgumentOutOfRangeException.ThrowIfNegative(maximumBytes);
        if (!borrowedInput.CanRead)
        {
            throw new ArgumentException("A process input must be readable.", nameof(borrowedInput));
        }

        string fileName;
        if (preserveFileName)
        {
            ValidateFileName(name);
            fileName = name;
        }
        else
        {
            ValidateExtension(name);
            fileName = "input" + name;
        }

        string? directory = null;
        string? path = null;
        FileStream? copyHandle = null;
        FileStream? readHandle = null;
        MediaProcessInputFileStorage? storage = null;
        var ownsFile = false;
        var copyCloseAttempted = false;
        try
        {
            if (createInParent && parentDirectory is not null)
            {
                var parent = System.IO.Path.GetFullPath(parentDirectory);
                if (!Directory.Exists(parent))
                {
                    throw new DirectoryNotFoundException("The process input parent directory does not exist.");
                }

                var candidate = System.IO.Path.Combine(parent, $"multitool-media-input-{Guid.NewGuid():N}");
                if (Directory.Exists(candidate))
                {
                    throw new IOException("The private process input directory already exists.");
                }

                if (OperatingSystem.IsWindows())
                {
                    Directory.CreateDirectory(candidate);
                }
                else
                {
                    Directory.CreateDirectory(candidate,
                        UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
                }

                directory = candidate;
                storage = new MediaProcessInputFileStorage(directory);
            }
            else
            {
                // The default retains the runtime's private mkdtemp directory and the original input.bin contract.
                directory = Directory.CreateTempSubdirectory("multitool-media-input-").FullName;
                storage = new MediaProcessInputFileStorage(directory);
            }

            if (!createInParent && parentDirectory is not null)
            {
                var destination = System.IO.Path.Combine(System.IO.Path.GetFullPath(parentDirectory),
                    System.IO.Path.GetFileName(directory));
                Directory.Move(directory, destination);
                directory = destination;
                storage = new MediaProcessInputFileStorage(directory);
            }

            cancellationToken.ThrowIfCancellationRequested();
            path = System.IO.Path.Combine(directory, fileName);
            var options = new FileStreamOptions
            {
                Mode = FileMode.CreateNew,
                Access = FileAccess.Write,
                Share = FileShare.None,
                BufferSize = CopyBufferBytes,
                Options = FileOptions.Asynchronous | FileOptions.SequentialScan
            };
            if (!OperatingSystem.IsWindows())
            {
                options.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;
            }

            copyHandle = new FileStream(path, options);
            ownsFile = true;
            storage.AdoptFile(path);
            var length = await CopyAsync(borrowedInput, copyHandle, maximumBytes, cancellationToken)
                .ConfigureAwait(false);
            await copyHandle.FlushAsync(cancellationToken).ConfigureAwait(false);
            copyCloseAttempted = true;
            await copyHandle.DisposeAsync().ConfigureAwait(false);
            copyHandle = null;
            cancellationToken.ThrowIfCancellationRequested();
            // Retaining a writer would reject child readers that request FileShare.Read themselves.
            readHandle = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read,
                CopyBufferBytes, FileOptions.Asynchronous | FileOptions.RandomAccess);
            cancellationToken.ThrowIfCancellationRequested();
            return new MediaProcessInputFile(path, length, new MediaInputOwner(readHandle, storage));
        }
        catch (Exception failure)
        {
            var prerequisites = new List<IAsyncDisposable>(3);
            if (copyHandle is not null)
            {
                prerequisites.Add(copyHandle);
            }

            if (readHandle is not null)
            {
                prerequisites.Add(readHandle);
            }

            if (storage is not null)
            {
                prerequisites.Add(storage);
            }

            var retirement = new MediaInputOwner([.. prerequisites]);
            var retained = (copyHandle is not null && copyCloseAttempted)
                           || failure.Data[StreamingMediaProcess.RetirementDataKey] is IAsyncDisposable;
            if (!retained)
            {
                try
                {
                    await retirement.DisposeAsync().ConfigureAwait(false);
                }
                catch (Exception cleanupFailure)
                {
                    failure.Data["MediaProcessInputFile.CleanupFailure"] = cleanupFailure;
                    retained = true;
                }
            }

            if (retained)
            {
                RetainFailedInput(failure, retirement, ownsFile ? path : null);
            }

            if (cancellationToken.IsCancellationRequested)
            {
                var canceled = new OperationCanceledException("Process input copying was canceled.", failure,
                    cancellationToken);
                foreach (var key in failure.Data.Keys)
                {
                    canceled.Data[key] = failure.Data[key];
                }

                throw canceled;
            }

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
            if (read == 0)
            {
                return total;
            }

            if (read > remaining)
            {
                throw new InvalidDataException("The process input exceeded its configured byte limit.");
            }

            await output.WriteAsync(buffer.AsMemory(0, read), cancellationToken).ConfigureAwait(false);
            total += read;
        }
    }

    /// <summary>Rejects filename hints that could create a different directory entry or unsafe extension.</summary>
    /// <param name="extension">The requested period and one to sixteen ASCII letters or digits.</param>
    /// <exception cref="ArgumentException">The hint is empty or contains other characters.</exception>
    private static void ValidateExtension(string extension)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(extension);
        if (extension.Length is < 2 or > 17 || extension[0] != '.')
        {
            throw new ArgumentException("A period followed by one to sixteen ASCII letters or digits is required.",
                nameof(extension));
        }

        foreach (var character in extension.AsSpan(1))
        {
            if (!char.IsAsciiLetterOrDigit(character))
            {
                throw new ArgumentException("The process input extension contains an unsupported character.",
                    nameof(extension));
            }
        }
    }

    /// <summary>Rejects unsafe portable leaves without changing their original spelling or allocating storage.</summary>
    /// <param name="fileName">The caller's exact leaf, including any original extension.</param>
    /// <exception cref="ArgumentException">The name is blank, a path, Windows-invalid or a reserved device alias.</exception>
    private static void ValidateFileName(string fileName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(fileName);
        if (fileName.EndsWith(' ') || fileName.EndsWith('.'))
        {
            throw new ArgumentException("The process input filename cannot end with a space or dot.", nameof(fileName));
        }

        var remaining = fileName.AsSpan();
        while (!remaining.IsEmpty)
        {
            if (Rune.DecodeFromUtf16(remaining, out var character, out var consumed) != OperationStatus.Done)
            {
                throw new ArgumentException("The process input filename must contain well-formed Unicode.",
                    nameof(fileName));
            }

            if (Rune.IsControl(character) || (character.IsAscii && "<>:\"/\\|?*".Contains((char)character.Value)))
            {
                throw new ArgumentException("The process input filename must be a safe single file name.",
                    nameof(fileName));
            }

            remaining = remaining[consumed..];
        }

        var dot = fileName.IndexOf('.');
        var stem = (dot < 0 ? fileName.AsSpan() : fileName.AsSpan(0, dot)).TrimEnd(' ');
        foreach (var deviceName in WindowsDeviceNames)
        {
            if (stem.Equals(deviceName, StringComparison.OrdinalIgnoreCase))
            {
                throw new ArgumentException("The process input filename cannot use a Windows device name.",
                    nameof(fileName));
            }
        }

        if (stem.Length == 4 && (stem[..3].Equals("COM", StringComparison.OrdinalIgnoreCase)
                                 || stem[..3].Equals("LPT", StringComparison.OrdinalIgnoreCase))
                             && stem[3] is >= '1' and <= '9' or '\u00B9' or '\u00B2' or '\u00B3')
        {
            throw new ArgumentException("The process input filename cannot use a Windows device name.",
                nameof(fileName));
        }
    }

    /// <summary>Appends exact failed preparation prerequisites without replacing an existing upstream owner.</summary>
    /// <param name="failure">The original failure, whose identity remains unchanged.</param>
    /// <param name="retirement">Handles followed by the exact owned file and private directory.</param>
    /// <param name="path">The input path only when exclusive file creation succeeded.</param>
    private static void RetainFailedInput(Exception failure, IAsyncDisposable retirement, string? path)
    {
        if (failure.Data[StreamingMediaProcess.RetirementDataKey] is IAsyncDisposable upstream
            && !ReferenceEquals(upstream, retirement))
        {
            failure.Data[StreamingMediaProcess.RetirementDataKey] = new MediaInputOwner(upstream, retirement);
        }
        else
        {
            failure.Data[StreamingMediaProcess.RetirementDataKey] = retirement;
        }

        if (path is not null)
        {
            failure.Data[PreparedInputPathDataKey] = path;
        }
    }
}
