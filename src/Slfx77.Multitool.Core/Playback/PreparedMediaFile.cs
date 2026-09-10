using System.Buffers;

namespace Slfx77.Multitool.Core.Playback;

/// <summary>Owns one immutable temporary media file written with a bounded auxiliary buffer.</summary>
/// <remarks>The caller's encoded bytes must remain unchanged until creation completes. This does not bound decoding.</remarks>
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
        ArgumentException.ThrowIfNullOrWhiteSpace(extension);
        if (extension.Length is < 2 or > 17 || extension[0] != '.' ||
            extension.AsSpan(1).ContainsAnyExcept(ExtensionCharacters))
            throw new ArgumentException("Use a filename extension containing only ASCII letters or digits.", nameof(extension));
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
            try
            {
                if (created) File.Delete(path);
                Directory.Delete(directory);
            }
            catch (Exception cleanupFailure) { throw new AggregateException(failure, cleanupFailure); }
            throw;
        }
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
