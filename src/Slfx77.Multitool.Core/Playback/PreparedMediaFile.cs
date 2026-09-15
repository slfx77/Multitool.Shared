using System.Buffers;
using Slfx77.Multitool.Core.Operations;

namespace Slfx77.Multitool.Core.Playback;

/// <summary>Owns one immutable temporary media file written with a bounded auxiliary buffer.</summary>
/// <remarks>The caller's encoded bytes or stream remain borrowed until creation completes. This does not bound decoding.</remarks>
public sealed class PreparedMediaFile : IAsyncDisposable
{
    private const int WriteChunkSize = 65536;
    private static readonly SearchValues<char> ExtensionCharacters = SearchValues.Create("ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789");
    private readonly string _directory;
    private bool _disposed;

    /// <summary>Captures only the file and directory created by this operation.</summary>
    private PreparedMediaFile(string directory, string filePath)
    {
        _directory = directory;
        FilePath = filePath;
    }

    /// <summary>The exact independent file path, valid until disposal.</summary>
    public string FilePath { get; }

    /// <summary>Writes encoded bytes to a unique file without retaining the input memory afterward.</summary>
    /// <param name="bytes">The already encoded media bytes, borrowed unchanged for this operation.</param>
    /// <param name="extension">A period followed by one to sixteen ASCII letters or digits.</param>
    /// <param name="cancellationToken">Cancels writing and removes incomplete output.</param>
    /// <returns>An independent file owner whose disposal removes only its own file and directory.</returns>
    /// <exception cref="ArgumentException">The extension is unsafe or malformed.</exception>
    /// <exception cref="OperationCanceledException">Cancellation was requested.</exception>
    /// <exception cref="IOException">File preparation or cleanup fails.</exception>
    public static async Task<PreparedMediaFile> CreateAsync(ReadOnlyMemory<byte> bytes, string extension,
        CancellationToken cancellationToken = default)
    {
        ValidateExtension(extension);
        cancellationToken.ThrowIfCancellationRequested();
        var directory = Path.Combine(Path.GetTempPath(), "Multitool.Shared", "media-preview", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        var path = Path.Combine(directory, "source" + extension);
        var created = false;
        try
        {
            await using (var output = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None,
                             WriteChunkSize, FileOptions.Asynchronous | FileOptions.SequentialScan))
            {
                created = true;
                for (var offset = 0; offset < bytes.Length;)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    var count = Math.Min(WriteChunkSize, bytes.Length - offset);
                    await output.WriteAsync(bytes.Slice(offset, count), cancellationToken).ConfigureAwait(false);
                    offset += count;
                }
            }
            cancellationToken.ThrowIfCancellationRequested();
            return new PreparedMediaFile(directory, path);
        }
        catch (Exception failure)
        {
            CleanupFailedPreparation(directory, path, created, failure);
            throw;
        }
    }

    /// <summary>Copies a borrowed encoded stream to an independent temporary file using the shared bounded exporter.</summary>
    /// <param name="borrowedSource">A readable stream positioned at the payload; creation never rewinds or disposes it.</param>
    /// <param name="extension">A period followed by one to sixteen ASCII letters or digits.</param>
    /// <param name="expectedLength">The exact nonnegative payload length required before EOF.</param>
    /// <param name="expectedSha256">Optional expected SHA-256, expressed as exactly 64 ASCII hexadecimal digits.</param>
    /// <param name="cancellationToken">Cancels copying and removes any owned incomplete or unadopted output.</param>
    /// <returns>An independent file owner whose disposal removes only its own file and directory.</returns>
    /// <exception cref="ArgumentException">The extension, expected digest, length or stream is invalid.</exception>
    /// <exception cref="EndOfStreamException">The source ends before its expected length.</exception>
    /// <exception cref="InvalidDataException">The source exceeds its expected length or fails digest verification.</exception>
    /// <exception cref="OperationCanceledException">Cancellation was requested before ownership is returned.</exception>
    /// <exception cref="IOException">File preparation or cleanup fails.</exception>
    /// <exception cref="AggregateException">Both preparation and owned-output cleanup fail.</exception>
    public static async Task<PreparedMediaFile> CreateAsync(Stream borrowedSource, string extension,
        long expectedLength, string? expectedSha256 = null, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(borrowedSource);
        ValidateExtension(extension);
        ArgumentOutOfRangeException.ThrowIfNegative(expectedLength);
        if (!borrowedSource.CanRead) throw new ArgumentException("The source must be readable.", nameof(borrowedSource));
        if (expectedSha256 is not null) StagedStreamExport.ValidateExpectedSha256(expectedSha256);
        cancellationToken.ThrowIfCancellationRequested();
        var directory = Path.Combine(Path.GetTempPath(), "Multitool.Shared", "media-preview", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        var path = Path.Combine(directory, "source" + extension);
        var created = false;
        try
        {
            if (expectedSha256 is null)
                await StagedStreamExport.WriteAsync(borrowedSource, path, expectedLength,
                    cancellationToken: cancellationToken).ConfigureAwait(false);
            else
                await StagedStreamExport.WriteVerifiedAsync(borrowedSource, path, expectedLength, expectedSha256,
                    cancellationToken: cancellationToken).ConfigureAwait(false);
            created = true;
            cancellationToken.ThrowIfCancellationRequested();
            return new PreparedMediaFile(directory, path);
        }
        catch (Exception failure)
        {
            CleanupFailedPreparation(directory, path, created, failure);
            throw;
        }
    }

    /// <summary>Rejects path syntax before either preparation path creates storage.</summary>
    /// <param name="extension">A period followed by one to sixteen ASCII letters or digits.</param>
    /// <exception cref="ArgumentException">The extension is null, blank, unsafe or malformed.</exception>
    private static void ValidateExtension(string extension)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(extension);
        if (extension.Length is < 2 or > 17 || extension[0] != '.' ||
            extension.AsSpan(1).ContainsAnyExcept(ExtensionCharacters))
            throw new ArgumentException("Use a filename extension containing only ASCII letters or digits.", nameof(extension));
    }

    /// <summary>Removes only successfully created output and the operation's empty directory, retaining cleanup failures.</summary>
    /// <param name="directory">The unique directory created by this preparation.</param>
    /// <param name="path">The intended media file inside that directory.</param>
    /// <param name="created">Whether this operation successfully created or published the media file.</param>
    /// <param name="failure">The original preparation failure to retain if cleanup also fails.</param>
    /// <exception cref="AggregateException">Preparation and cleanup both failed.</exception>
    private static void CleanupFailedPreparation(string directory, string path, bool created, Exception failure)
    {
        try
        {
            if (created) File.Delete(path);
            Directory.Delete(directory);
        }
        catch (Exception cleanupFailure) { throw new AggregateException(failure, cleanupFailure); }
    }

    /// <summary>Deletes only this prepared file and its now-empty directory.</summary>
    public ValueTask DisposeAsync()
    {
        if (_disposed) return ValueTask.CompletedTask;
        File.Delete(FilePath);
        Directory.Delete(_directory);
        _disposed = true;
        return ValueTask.CompletedTask;
    }
}
