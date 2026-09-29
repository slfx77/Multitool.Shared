namespace Slfx77.Multitool.Core.Caching;

/// <summary>Owns one application's optional thumbnail storage without opening it during UI construction.</summary>
/// <remarks>
///     The window passes this owner to applicable image, audio, video and actor producers.
///     Storage methods belong on background workers. Default storage uses one 512 MiB application budget;
///     the shared disk cache coordinates other windows and processes using the same directory.
/// </remarks>
public sealed class ApplicationThumbnailCache
{
    private readonly string? _explicitDirectory;
    private readonly object _initializationGate = new();
    private ThumbnailDiskCache? _cache;
    private bool _initializationFailed;
    private bool _initializing;
    private string? _lastError;

    /// <summary>Retains an application identity and optional location without creating or reading storage.</summary>
    /// <param name="applicationId">
    ///     A stable ASCII identifier using letters, digits, hyphens and underscores,
    ///     beginning with a letter or digit, at most 64 characters, and excluding Windows device names.
    /// </param>
    /// <param name="directory">An explicit dedicated directory, or null for the platform's per-user cache location.</param>
    /// <exception cref="ArgumentException">The application identifier or explicit directory is invalid.</exception>
    public ApplicationThumbnailCache(string applicationId, string? directory = null)
    {
        ApplicationCacheLocation.ValidateApplicationId(applicationId);
        if (directory is not null) ArgumentException.ThrowIfNullOrWhiteSpace(directory);
        _explicitDirectory = directory is null ? null : Path.GetFullPath(directory);
        ApplicationId = applicationId;
    }

    /// <summary>The invariant application identity used for the default storage directory.</summary>
    public string ApplicationId { get; }

    /// <summary>The latest initialization or clearing error without retaining an exception or source data.</summary>
    public string? LastError => Volatile.Read(ref _lastError);

    /// <summary>Opens the common cache once on the requesting worker; unavailable storage leaves decoding usable.</summary>
    /// <returns>The common cache, or null when initialization fails during this owner's lifetime.</returns>
    /// <remarks>Preserves the parameterless entry point used by existing method-group callers.</remarks>
    public ThumbnailDiskCache? TryOpen()
    {
        return TryOpen(CancellationToken.None);
    }

    /// <summary>
    ///     Opens the common cache while allowing this caller to cancel initialization or admission behind another
    ///     producer.
    /// </summary>
    /// <param name="cancellationToken">Cancels waiting and initialization between filesystem operations.</param>
    /// <returns>The shared instance, or null after a retained storage initialization failure.</returns>
    /// <exception cref="OperationCanceledException">This caller canceled; the owner remains available for another attempt.</exception>
    /// <remarks>
    ///     One producer initializes outside the admission gate. Cancellation never publishes a partial instance or
    ///     retains a failed initialization. Storage failures remain retained for this owner's lifetime. A canceled
    ///     waiter does not cancel the active initializer. Synchronous filesystem calls cannot be interrupted.
    ///     Admission uses constant auxiliary state per caller; elapsed time includes the active initializer's
    ///     filesystem costs or this caller's cancellation. A published-cache lookup takes constant time.
    /// </remarks>
    public ThumbnailDiskCache? TryOpen(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var published = Volatile.Read(ref _cache);
        if (published is not null) return published;

        using var cancellation = cancellationToken.UnsafeRegister(
            static state => WakeInitializationWaiters(state!), _initializationGate);
        lock (_initializationGate)
        {
            while (_initializing)
            {
                cancellationToken.ThrowIfCancellationRequested();
                Monitor.Wait(_initializationGate);
            }

            cancellationToken.ThrowIfCancellationRequested();
            if (_cache is not null) return _cache;
            if (_initializationFailed) return null;
            _initializing = true;
        }

        try
        {
            var created = new ThumbnailDiskCache(
                _explicitDirectory ?? ApplicationCacheLocation.GetDirectory(ApplicationId, "Thumbnails"),
                cancellationToken: cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();
            Volatile.Write(ref _cache, created);
            return created;
        }
        catch (Exception error) when (IsStorageFailure(error))
        {
            cancellationToken.ThrowIfCancellationRequested();
            Volatile.Write(ref _lastError, error.Message);
            lock (_initializationGate) _initializationFailed = true;
            return null;
        }
        finally
        {
            lock (_initializationGate)
            {
                _initializing = false;
                Monitor.PulseAll(_initializationGate);
            }
        }
    }

    /// <summary>Clears stored artwork while leaving source, preview and in-memory thumbnail owners intact.</summary>
    /// <param name="cancellationToken">Cancels between shared cache operations.</param>
    /// <returns>Whether clearing completed; concurrent producers may subsequently repopulate entries.</returns>
    /// <exception cref="OperationCanceledException">Clearing was canceled.</exception>
    public bool Clear(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var cache = TryOpen(cancellationToken);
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

    /// <summary>Wakes admission waiters so each can observe its own cancellation without stopping another initializer.</summary>
    /// <param name="gate">The owner's short-lived initialization state lock.</param>
    private static void WakeInitializationWaiters(object gate)
    {
        lock (gate) Monitor.PulseAll(gate);
    }

    /// <summary>Distinguishes optional storage failures from cancellation and unrelated programming failures.</summary>
    /// <param name="error">The initialization or clearing failure.</param>
    /// <returns>Whether thumbnail generation can continue without persistence.</returns>
    private static bool IsStorageFailure(Exception error)
    {
        return error is IOException or UnauthorizedAccessException or InvalidDataException or ArgumentException
            or NotSupportedException;
    }
}
