namespace Slfx77.Multitool.Core.Caching;

/// <summary>Owns one application's optional thumbnail storage without opening it during UI construction.</summary>
/// <remarks>
///     The window passes this owner to applicable image, audio, video and actor producers.
///     Storage methods belong on background workers. The folder records its limit (512 MiB by default, 0 to 16 GiB in
///     16 MiB steps, set through <see cref="ApplyLimit" />); the shared disk cache coordinates other windows and
///     processes using the same directory, and owners of one folder in one process share one opened cache.
///     While the limit is Off, <see cref="TryOpen()" /> returns null, so every producer draws without storage.
/// </remarks>
public sealed class ApplicationThumbnailCache
{
    private readonly List<IThumbnailCacheCompanion> _companions = [];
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
        if (directory is not null)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(directory);
        }

        _explicitDirectory = directory is null ? null : Path.GetFullPath(directory);
        ApplicationId = applicationId;
    }

    /// <summary>The invariant application identity used for the default storage directory.</summary>
    public string ApplicationId { get; }

    /// <summary>The latest initialization or clearing error without retaining an exception or source data.</summary>
    public string? LastError => Volatile.Read(ref _lastError);

    /// <summary>Returns the cache folder without any filesystem access.</summary>
    /// <returns>The folder, or null when the platform supplies no per-user cache directory.</returns>
    public string? TryGetStoragePath()
    {
        if (_explicitDirectory is not null)
        {
            return _explicitDirectory;
        }

        try
        {
            return ApplicationCacheLocation.GetDirectory(ApplicationId, "Thumbnails");
        }
        catch (IOException)
        {
            return null;
        }
    }

    /// <summary>Registers an application-owned store that is cleared, and turned off, together with the thumbnails.</summary>
    /// <param name="companion">For example, records written only after their pixels were saved.</param>
    /// <exception cref="ArgumentNullException">The companion is null.</exception>
    /// <remarks>Register companions while composing the window, before storage actions run.</remarks>
    public void AddCompanion(IThumbnailCacheCompanion companion)
    {
        ArgumentNullException.ThrowIfNull(companion);
        lock (_companions)
        {
            if (!_companions.Contains(companion))
            {
                _companions.Add(companion);
            }
        }
    }

    /// <summary>Opens the common cache once on the requesting worker; unavailable storage leaves decoding usable.</summary>
    /// <returns>The common cache, or null while the limit is Off or after a retained initialization failure.</returns>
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
    /// <returns>The shared instance, or null while the limit is Off or after a retained storage initialization failure.</returns>
    /// <exception cref="OperationCanceledException">This caller canceled; the owner remains available for another attempt.</exception>
    /// <remarks>
    ///     One producer initializes outside the admission gate. Cancellation never publishes a partial instance or
    ///     retains a failed initialization. Storage failures remain retained until a user action
    ///     (<see cref="ApplyLimit" /> or <see cref="Clear(IProgress{ThumbnailCacheProgress}, CancellationToken)" />)
    ///     retries. A canceled waiter does not cancel the active initializer. Synchronous filesystem calls cannot be
    ///     interrupted. Each published-cache lookup re-reads the 28-byte record so a limit set by another owner or
    ///     process takes effect in either direction. An existing record needs no lease or shard access.
    /// </remarks>
    public ThumbnailDiskCache? TryOpen(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var published = Volatile.Read(ref _cache);
        if (published is not null)
        {
            return Current(published, cancellationToken);
        }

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
            if (_cache is not null)
            {
                return Current(_cache, cancellationToken);
            }

            if (_initializationFailed)
            {
                return null;
            }

            _initializing = true;
        }

        try
        {
            var path = _explicitDirectory ?? ApplicationCacheLocation.GetDirectory(ApplicationId, "Thumbnails");
            if (ThumbnailDiskCache.ReadRecordedLimit(path) is { Bytes: 0, Entries: 0 })
            {
                return null;
            }

            var created = ThumbnailDiskCacheRegistry.Open(path, cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();
            if (created is null)
            {
                return null;
            }

            Volatile.Write(ref _cache, created);
            return Current(created, cancellationToken);
        }
        catch (Exception error) when (IsStorageFailure(error))
        {
            cancellationToken.ThrowIfCancellationRequested();
            Volatile.Write(ref _lastError, error.Message);
            lock (_initializationGate)
            {
                _initializationFailed = true;
            }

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
    /// <returns>Whether clearing the saved thumbnails completed; concurrent producers may subsequently repopulate entries.</returns>
    /// <exception cref="OperationCanceledException">Clearing was canceled.</exception>
    public bool Clear(CancellationToken cancellationToken = default)
    {
        return Clear(null, cancellationToken).Succeeded;
    }

    /// <summary>Clears saved thumbnails and every registered companion; the limit is kept.</summary>
    /// <param name="progress">Receives progress after each removed thumbnail; may be null.</param>
    /// <param name="cancellationToken">Cancels between files; removed entries stay removed.</param>
    /// <returns>The thumbnail result and, separately, the first companion failure.</returns>
    /// <exception cref="OperationCanceledException">Clearing was canceled; companions are not cleared.</exception>
    /// <remarks>
    ///     Pictures on screen, previews and per-source memory stores stay. A retained open failure is retried. While
    ///     the limit is Off this removes any files an interrupted removal left. An unreadable record is replaced at the
    ///     default limit after the entries are removed, so the user can recover without deleting the folder.
    /// </remarks>
    public ThumbnailCacheOperationResult Clear(IProgress<ThumbnailCacheProgress>? progress,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ResetRetainedFailure();
        string? error = null;
        try
        {
            var path = _explicitDirectory ?? ApplicationCacheLocation.GetDirectory(ApplicationId, "Thumbnails");
            (long Bytes, int Entries)? recorded = null;
            var unreadable = false;
            try
            {
                recorded = ThumbnailDiskCache.ReadRecordedLimit(path);
            }
            catch (InvalidDataException)
            {
                unreadable = true;
            }

            if (unreadable)
            {
                ThumbnailDiskCache.ClearDirectory(path, progress, cancellationToken);
                ThumbnailDiskCache.RepairConfiguration(path, cancellationToken);
            }
            else if (recorded is { Bytes: 0, Entries: 0 })
            {
                ThumbnailDiskCache.ClearDirectory(path, progress, cancellationToken);
            }
            else if (TryOpen(cancellationToken) is { } cache)
            {
                cache.Clear(progress, cancellationToken);
            }
            else if (ThumbnailDiskCache.ReadRecordedLimit(path) is { Bytes: 0, Entries: 0 })
            {
                ThumbnailDiskCache.ClearDirectory(path, progress, cancellationToken);
            }
            else
            {
                error = LastError ?? "The thumbnail cache could not be opened.";
            }
        }
        catch (Exception failure) when (IsStorageFailure(failure))
        {
            error = failure.Message;
        }

        var companionError = ClearCompanions(cancellationToken);
        Volatile.Write(ref _lastError, error);
        return new ThumbnailCacheOperationResult(error is null, error, companionError);
    }

    /// <summary>Records a new limit for this application's folder and removes thumbnails until it fits.</summary>
    /// <param name="limit">The new limit; Off removes saved thumbnails and clears every companion.</param>
    /// <param name="progress">Receives progress after each removed thumbnail; may be null.</param>
    /// <param name="cancellationToken">Observed between files; completed removals stay removed.</param>
    /// <returns>The thumbnail result and, separately, the first companion failure.</returns>
    /// <exception cref="OperationCanceledException">
    ///     The change was canceled. A recorded Off stays in force (nothing is served) and its removal resumes on the next
    ///     Off or Clear; a lowered limit's remaining trim is finished by the next request that reaches each part.
    /// </exception>
    /// <remarks>Retries a retained open failure. The new limit applies to every window and process at once.</remarks>
    public ThumbnailCacheOperationResult ApplyLimit(ThumbnailCacheLimit limit,
        IProgress<ThumbnailCacheProgress>? progress = null, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ResetRetainedFailure();
        string? error = null;
        try
        {
            var path = _explicitDirectory ?? ApplicationCacheLocation.GetDirectory(ApplicationId, "Thumbnails");
            ThumbnailDiskCache.ApplyLimit(path, limit, progress, cancellationToken);
            Volatile.Read(ref _cache)?.RefreshIsOff(cancellationToken);
        }
        catch (Exception failure) when (IsStorageFailure(failure))
        {
            error = failure.Message;
        }

        var companionError = limit.IsOff ? ClearCompanions(cancellationToken) : null;
        Volatile.Write(ref _lastError, error);
        return new ThumbnailCacheOperationResult(error is null, error, companionError);
    }

    /// <summary>Measures the saved thumbnails for the settings page without creating a folder that does not exist.</summary>
    /// <param name="cancellationToken">Cancels between parts.</param>
    /// <returns>The usage; failures are reported as Unavailable with their reason.</returns>
    /// <exception cref="OperationCanceledException">Measuring was canceled.</exception>
    public ThumbnailCacheUsage MeasureUsage(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var path = TryGetStoragePath();
        if (path is null)
        {
            return new ThumbnailCacheUsage(null, ThumbnailDiskCache.DefaultMaximumBytes,
                ThumbnailDiskCache.DefaultMaximumEntries, 0, 0, 0, ThumbnailCacheState.Unavailable,
                "No per-user application cache directory is available.");
        }

        try
        {
            var recorded = ThumbnailDiskCache.ReadRecordedLimit(path);
            if (recorded is null)
            {
                return new ThumbnailCacheUsage(path, ThumbnailDiskCache.DefaultMaximumBytes,
                    ThumbnailDiskCache.DefaultMaximumEntries, 0, 0, 0, ThumbnailCacheState.Ready, null);
            }

            if (recorded is { Bytes: 0, Entries: 0 })
            {
                return OffUsage(path);
            }

            if (TryOpen(cancellationToken) is { } cache)
            {
                return cache.MeasureUsage(cancellationToken);
            }

            if (ThumbnailDiskCache.ReadRecordedLimit(path) is { Bytes: 0, Entries: 0 })
            {
                return OffUsage(path);
            }

            return Unavailable(path, recorded.Value.Bytes, recorded.Value.Entries,
                LastError ?? "The thumbnail cache could not be opened.");
        }
        catch (Exception error) when (IsStorageFailure(error))
        {
            return Unavailable(path, ThumbnailDiskCache.DefaultMaximumBytes, ThumbnailDiskCache.DefaultMaximumEntries,
                error.Message);
        }
    }

    /// <summary>Re-reads the record before returning a published cache, so another owner can turn it on or off.</summary>
    /// <param name="cache">The published cache.</param>
    /// <param name="cancellationToken">Cancels a record restore after the folder was removed by hand.</param>
    /// <returns>The cache when on, otherwise null.</returns>
    private ThumbnailDiskCache? Current(ThumbnailDiskCache cache, CancellationToken cancellationToken)
    {
        try
        {
            return cache.RefreshIsOff(cancellationToken) ? null : cache;
        }
        catch (Exception error) when (IsStorageFailure(error))
        {
            Volatile.Write(ref _lastError, error.Message);
            return null;
        }
    }

    /// <summary>Lets a user action retry storage after a retained initialization failure.</summary>
    private void ResetRetainedFailure()
    {
        lock (_initializationGate)
        {
            _initializationFailed = false;
        }
    }

    /// <summary>Clears every registered companion, reporting the first failure without stopping the others.</summary>
    /// <param name="cancellationToken">Cancels between companions.</param>
    /// <returns>The first failure, or null.</returns>
    private string? ClearCompanions(CancellationToken cancellationToken)
    {
        IThumbnailCacheCompanion[] companions;
        lock (_companions)
        {
            companions = _companions.ToArray();
        }

        string? first = null;
        foreach (var companion in companions)
        {
            try
            {
                if (!companion.Clear(cancellationToken))
                {
                    first ??= "A thumbnail companion store could not be cleared.";
                }
            }
            catch (Exception error) when (error is not OperationCanceledException)
            {
                first ??= error.Message;
            }
        }

        return first;
    }

    /// <summary>Describes a folder that records Off, counting any files an interrupted removal left.</summary>
    private static ThumbnailCacheUsage OffUsage(string path)
    {
        var listed = ThumbnailDiskCache.ListEntries(path);
        return new ThumbnailCacheUsage(path, 0, 0, listed.Bytes, listed.Count, 0, ThumbnailCacheState.Off, null);
    }

    /// <summary>Describes a folder that cannot be used.</summary>
    private static ThumbnailCacheUsage Unavailable(string path, long bytes, int entries, string error)
    {
        (long Bytes, long Count) listed;
        try
        {
            listed = ThumbnailDiskCache.ListEntries(path);
        }
        catch (Exception failure) when (IsStorageFailure(failure))
        {
            listed = (0, 0);
        }

        return new ThumbnailCacheUsage(path, bytes, entries, listed.Bytes, listed.Count, 0,
            ThumbnailCacheState.Unavailable, error);
    }

    /// <summary>Wakes admission waiters so each can observe its own cancellation without stopping another initializer.</summary>
    /// <param name="gate">The owner's short-lived initialization state lock.</param>
    private static void WakeInitializationWaiters(object gate)
    {
        lock (gate)
        {
            Monitor.PulseAll(gate);
        }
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
