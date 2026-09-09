using System.Runtime.CompilerServices;

namespace Slfx77.Multitool.Core.Assets;

/// <summary>Streams loose assets without traversing filesystem links outside the source.</summary>
public sealed class FolderAssetSource : IAssetSource
{
    private readonly string _root;
    private bool _disposed;

    /// <summary>Opens an existing folder as an asset source.</summary>
    /// <param name="directory">The source folder.</param>
    public FolderAssetSource(string directory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(directory);
        _root = System.IO.Path.GetFullPath(directory);
        if (!Directory.Exists(_root))
        {
            throw new DirectoryNotFoundException(_root);
        }

        Id = new Uri(System.IO.Path.TrimEndingDirectorySeparator(_root) + System.IO.Path.DirectorySeparatorChar).AbsoluteUri;
        DisplayName = System.IO.Path.GetFileName(System.IO.Path.TrimEndingDirectorySeparator(_root));
        if (DisplayName.Length == 0)
        {
            DisplayName = _root;
        }
    }

    /// <summary>Gets the absolute directory URI used to distinguish this folder from other sources.</summary>
    public string Id { get; }

    /// <summary>Gets the folder name, or its full path when the folder is a filesystem root.</summary>
    public string DisplayName { get; }

    /// <summary>Compares paths without case on Windows and with ordinal case sensitivity elsewhere.</summary>
    public StringComparer PathComparer => OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;

    /// <summary>Enumerates files beneath a relative directory, skipping reparse points and preserving physical-path provenance.</summary>
    /// <param name="prefix">A source-relative directory, or null to enumerate the entire source.</param>
    /// <param name="cancellationToken">Stops enumeration before the next file is yielded.</param>
    /// <returns>File identities and lengths; a missing directory produces no entries.</returns>
    /// <exception cref="ObjectDisposedException">The source has been retired.</exception>
    /// <exception cref="ArgumentException">The prefix is absolute, traverses upward, or is invalid on this platform.</exception>
    /// <exception cref="IOException">The prefix follows a linked descendant, or the filesystem cannot be enumerated.</exception>
    /// <exception cref="OperationCanceledException">Cancellation was requested.</exception>
    public async IAsyncEnumerable<AssetEntry> EnumerateAsync(string? prefix = null,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        cancellationToken.ThrowIfCancellationRequested();
        var relative = AssetPath.Normalize(prefix ?? string.Empty);
        var directory = Resolve(relative);
        if (!Directory.Exists(directory))
        {
            yield break;
        }

        var options = new EnumerationOptions
        {
            RecurseSubdirectories = true,
            IgnoreInaccessible = false,
            AttributesToSkip = FileAttributes.ReparsePoint
        };
        foreach (var file in Directory.EnumerateFiles(directory, "*", options))
        {
            cancellationToken.ThrowIfCancellationRequested();
            ObjectDisposedException.ThrowIf(_disposed, this);
            var path = System.IO.Path.GetRelativePath(_root, file);
            yield return new AssetEntry(new AssetReference(Id, path), new FileInfo(file).Length, Provenance: file);
        }

        await Task.CompletedTask.ConfigureAwait(false);
    }

    /// <summary>Opens a sequential asynchronous file stream after validating source identity and rejecting linked descendants.</summary>
    /// <param name="reference">The file identity belonging to this folder source.</param>
    /// <param name="cancellationToken">Cancels the open before a stream is created.</param>
    /// <returns>A read-only stream owned by the caller.</returns>
    /// <exception cref="ObjectDisposedException">The source has been retired.</exception>
    /// <exception cref="ArgumentException">The reference belongs to another source or has an invalid platform path.</exception>
    /// <exception cref="IOException">The file is missing, follows a linked descendant, or cannot be opened.</exception>
    /// <exception cref="OperationCanceledException">Cancellation was requested.</exception>
    public ValueTask<Stream> OpenReadAsync(AssetReference reference, CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentNullException.ThrowIfNull(reference);
        cancellationToken.ThrowIfCancellationRequested();
        if (!StringComparer.Ordinal.Equals(reference.SourceId, Id))
        {
            throw new ArgumentException("The asset belongs to another source.", nameof(reference));
        }

        Stream stream = new FileStream(Resolve(reference.Path), FileMode.Open, FileAccess.Read,
            FileShare.Read, 65536, FileOptions.Asynchronous | FileOptions.SequentialScan);
        return ValueTask.FromResult(stream);
    }

    /// <summary>Rejects subsequent enumeration and opens while leaving previously returned streams under caller ownership.</summary>
    /// <returns>An already-completed disposal operation; repeated calls are harmless.</returns>
    public ValueTask DisposeAsync()
    {
        _disposed = true;
        return ValueTask.CompletedTask;
    }

    /// <summary>Resolves a validated virtual path and rejects linked descendants.</summary>
    private string Resolve(string relative)
    {
        var current = _root;
        foreach (var segment in relative.Split('/', StringSplitOptions.RemoveEmptyEntries))
        {
            if (segment.Contains(':') || segment.IndexOfAny(System.IO.Path.GetInvalidFileNameChars()) >= 0)
            {
                throw new ArgumentException("The asset path is invalid on this platform.", nameof(relative));
            }

            current = System.IO.Path.Combine(current, segment);
            if ((File.Exists(current) || Directory.Exists(current)) &&
                (File.GetAttributes(current) & FileAttributes.ReparsePoint) != 0)
            {
                throw new IOException("Linked entries are not followed by a folder source.");
            }
        }

        return current;
    }
}
