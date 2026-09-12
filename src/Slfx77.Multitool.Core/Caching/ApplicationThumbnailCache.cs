namespace Slfx77.Multitool.Core.Caching;

/// <summary>Owns one application's optional thumbnail storage without opening it during UI construction.</summary>
/// <remarks>The window passes this owner to applicable image, audio, video and actor producers.
/// Storage methods belong on background workers. Default storage uses one 512 MiB application budget;
/// the shared disk cache coordinates other windows and processes using the same directory.</remarks>
public sealed class ApplicationThumbnailCache
{
    private readonly Lazy<ThumbnailDiskCache> _cache;
    private string? _lastError;

    /// <summary>Retains an application identity and optional location without creating or reading storage.</summary>
    /// <param name="applicationId">A stable ASCII identifier using letters, digits, hyphens and underscores,
    /// beginning with a letter or digit, at most 64 characters, and excluding Windows device names.</param>
    /// <param name="directory">An explicit dedicated directory, or null for the platform's per-user cache location.</param>
    /// <exception cref="ArgumentException">The application identifier or explicit directory is invalid.</exception>
    public ApplicationThumbnailCache(string applicationId, string? directory = null)
    {
        ValidateApplicationId(applicationId);
        if (directory is not null) ArgumentException.ThrowIfNullOrWhiteSpace(directory);
        var explicitDirectory = directory is null ? null : Path.GetFullPath(directory);
        ApplicationId = applicationId;
        _cache = new Lazy<ThumbnailDiskCache>(() => new ThumbnailDiskCache(explicitDirectory ?? DefaultDirectory(applicationId)),
            LazyThreadSafetyMode.ExecutionAndPublication);
    }

    /// <summary>The invariant application identity used for the default storage directory.</summary>
    public string ApplicationId { get; }
    /// <summary>The latest initialization or clearing error without retaining an exception or source data.</summary>
    public string? LastError => Volatile.Read(ref _lastError);

    /// <summary>Opens the common cache once on the requesting worker; unavailable storage leaves decoding usable.</summary>
    /// <returns>The common cache, or null when initialization fails during this owner's lifetime.</returns>
    /// <remarks>Only successful initialization publishes an instance. A recorded initialization failure is
    /// retained by this owner; constructing another window owner permits another attempt.</remarks>
    public ThumbnailDiskCache? TryOpen()
    {
        try { return _cache.Value; }
        catch (Exception error) when (IsStorageFailure(error))
        {
            Volatile.Write(ref _lastError, error.Message);
            return null;
        }
    }

    /// <summary>Clears stored artwork while leaving source, preview and in-memory thumbnail owners intact.</summary>
    /// <param name="cancellationToken">Cancels between shared cache operations.</param>
    /// <returns>Whether clearing completed; concurrent producers may subsequently repopulate entries.</returns>
    /// <exception cref="OperationCanceledException">Clearing was canceled.</exception>
    public bool Clear(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var cache = TryOpen();
        if (cache is null) return false;
        try
        {
            cache.Clear(cancellationToken);
            Volatile.Write(ref _lastError, null);
            return true;
        }
        catch (Exception error) when (IsStorageFailure(error))
        {
            Volatile.Write(ref _lastError, error.Message);
            return false;
        }
    }

    /// <summary>Rejects identifiers that could redirect, alias or prevent creation of a child directory.</summary>
    /// <param name="applicationId">The exact machine identifier, never a localized display name.</param>
    /// <exception cref="ArgumentException">The identifier is empty, unsafe, too long or a reserved device name.</exception>
    private static void ValidateApplicationId(string applicationId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(applicationId);
        const string initial = "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789";
        if (applicationId.Length > 64 || !initial.Contains(applicationId[0], StringComparison.Ordinal) ||
            applicationId.AsSpan().IndexOfAnyExcept((initial + "-_").AsSpan()) >= 0)
            throw new ArgumentException("Application cache identities require 1 to 64 ASCII letters, digits, hyphens or underscores, beginning with a letter or digit.", nameof(applicationId));
        var upper = applicationId.ToUpperInvariant();
        if (upper is "CON" or "PRN" or "AUX" or "NUL" ||
            upper.Length == 4 && (upper.StartsWith("COM", StringComparison.Ordinal) || upper.StartsWith("LPT", StringComparison.Ordinal)) &&
            upper[3] is >= '1' and <= '9')
            throw new ArgumentException("Application cache identities cannot use reserved device names.", nameof(applicationId));
    }

    /// <summary>Distinguishes optional storage failures from cancellation and unrelated programming failures.</summary>
    /// <param name="error">The initialization or clearing failure.</param>
    /// <returns>Whether thumbnail generation can continue without persistence.</returns>
    private static bool IsStorageFailure(Exception error) =>
        error is IOException or UnauthorizedAccessException or InvalidDataException or ArgumentException or NotSupportedException;

    /// <summary>Locates application artwork using the platform's per-user cache convention.</summary>
    /// <param name="applicationId">An already validated application identifier.</param>
    /// <returns>An absolute dedicated path without performing a filesystem operation.</returns>
    /// <exception cref="IOException">The runtime supplies no usable per-user directory.</exception>
    private static string DefaultDirectory(string applicationId)
    {
        string root;
        if (OperatingSystem.IsWindows())
            root = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        else if (OperatingSystem.IsMacOS())
            root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Library", "Caches");
        else
        {
            var configured = Environment.GetEnvironmentVariable("XDG_CACHE_HOME");
            root = !string.IsNullOrWhiteSpace(configured) && Path.IsPathFullyQualified(configured)
                ? configured
                : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".cache");
        }
        if (string.IsNullOrWhiteSpace(root) || !Path.IsPathFullyQualified(root))
            throw new IOException("No per-user thumbnail cache directory is available.");
        return Path.Combine(root, "Slfx77", applicationId, "Thumbnails");
    }
}
