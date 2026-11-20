namespace Slfx77.Multitool.Core.Models.Sources;

/// <summary>Owns one model input and fresh cache through reading, consumption and ordered retirement.</summary>
/// <remarks>
///     The operation retains source and companion leases. This helper never acquires or releases a source owner.
///     Call <see cref="RetireAsync" /> in a finally block after reading and all document consumers have stopped.
/// </remarks>
public sealed class ModelReadLifetime
{
    private int _started;

    /// <summary>Creates an empty lifetime for one model read.</summary>
    public ModelReadLifetime()
    {
    }

    /// <summary>The independently classified census after exact occurrence validation, even if structure validation fails.</summary>
    public ModelSourceCoverage? Coverage { get; private set; }

    /// <summary>The opened input until successful retirement; its caller must retain the source lease if retirement fails.</summary>
    public Stream? UnretiredInput { get; private set; }

    /// <summary>The exclusively acquired per-item cache until successful retirement.</summary>
    public IModelReadCacheScope? UnretiredCache { get; private set; }

    /// <summary>Bounded ordinary retirement diagnostics without retained exception graphs.</summary>
    public string? CleanupFailure { get; private set; }

    /// <summary>Opens one exact occurrence, reads full source state and validates identity and structure.</summary>
    /// <param name="item">The exact already-retained source occurrence.</param>
    /// <param name="reader">The selected application adapter.</param>
    /// <param name="createCache">Creates a fresh per-item cache owned by this lifetime.</param>
    /// <param name="tryAcquireCache">Rejects a scope previously used by another item without transferring its ownership.</param>
    /// <param name="nativeDetail">The native raw-byte retention level.</param>
    /// <param name="appOptions">Opaque immutable application read options.</param>
    /// <param name="companionResolver">Borrowed companion resolver; null uses retained-source lookup.</param>
    /// <param name="purpose">Conversion, native preview, or full inspection without image pixel decoding.</param>
    /// <param name="cancellationToken">Cancels opening, reading, companion work and structure validation.</param>
    /// <returns>The owned model and complete source coverage without live parser handles.</returns>
    /// <exception cref="InvalidOperationException">This lifetime has already attempted a read.</exception>
    /// <exception cref="NotSupportedException">The reader has not declared inspection without pixel decoding.</exception>
    /// <exception cref="InvalidDataException">The cache is missing or reused, or the reader returns invalid source state.</exception>
    /// <exception cref="OperationCanceledException">The caller canceled the read.</exception>
    public async Task<ModelReadResult> ReadAsync(ModelSourceItem item, IModelSourceReader reader,
        Func<IModelReadCacheScope> createCache, Func<IModelReadCacheScope, bool> tryAcquireCache,
        ModelNativeDetail nativeDetail, IReadOnlyDictionary<string, string>? appOptions,
        ModelCompanionResolver? companionResolver, ModelReadPurpose purpose, CancellationToken cancellationToken)
    {
        var context = await OpenAsync(item, reader, createCache, tryAcquireCache, nativeDetail, appOptions,
            companionResolver, purpose, cancellationToken).ConfigureAwait(false);
        return ReadPrepared(reader, context, cancellationToken);
    }

    internal async Task<ModelReadContext> OpenAsync(ModelSourceItem item, IModelSourceReader reader,
        Func<IModelReadCacheScope> createCache, Func<IModelReadCacheScope, bool> tryAcquireCache,
        ModelNativeDetail nativeDetail, IReadOnlyDictionary<string, string>? appOptions,
        ModelCompanionResolver? companionResolver, ModelReadPurpose purpose, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(item);
        ArgumentNullException.ThrowIfNull(reader);
        ArgumentNullException.ThrowIfNull(createCache);
        ArgumentNullException.ThrowIfNull(tryAcquireCache);
        if (!Enum.IsDefined(purpose))
        {
            throw new ArgumentOutOfRangeException(nameof(purpose));
        }

        if (Interlocked.CompareExchange(ref _started, 1, 0) != 0)
        {
            throw new InvalidOperationException("This model read lifetime has already attempted a read.");
        }

        cancellationToken.ThrowIfCancellationRequested();
        if (purpose == ModelReadPurpose.Inspection && !reader.SupportsInspectionWithoutPixelDecoding)
        {
            throw new NotSupportedException(
                "The model reader does not support inspection without image pixel decoding.");
        }

        var cache = createCache() ?? throw new InvalidDataException("The adapter returned no per-item cache scope.");
        UnretiredCache = cache;
        if (!tryAcquireCache(cache))
        {
            UnretiredCache = null;
            throw new InvalidDataException("The adapter reused a model cache scope from another item.");
        }

        cancellationToken.ThrowIfCancellationRequested();
        var input = await item.OpenReadAsync(cancellationToken).ConfigureAwait(false);
        UnretiredInput = input;
        return new ModelReadContext(item, input, cache, nativeDetail,
            appOptions, companionResolver, purpose);
    }

    internal ModelReadResult ReadPrepared(IModelSourceReader reader, ModelReadContext context, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var read = reader.Read(context.Item, context, cancellationToken)
                   ?? throw new InvalidDataException("The model reader returned no document.");
        cancellationToken.ThrowIfCancellationRequested();
        if (!read.Coverage.Source.Equals(context.Item.Reference))
        {
            throw new InvalidDataException("The model reader substituted the source coverage occurrence.");
        }

        Coverage = read.Coverage;
        SceneValidation.ValidateStructure(read.Document, cancellationToken);
        return read;
    }

    /// <summary>Closes input before cache, preserving failed handles and bounded diagnostics for the owning operation.</summary>
    /// <returns>Completion after both ordinary retirement attempts; process-corrupting faults propagate.</returns>
    /// <remarks>
    ///     Call only after reading and every consumer has stopped. Successful handles are cleared, so later calls
    ///     do not dispose them again. Failed handles remain available to the caller for explicit retirement recovery.
    /// </remarks>
    public async Task RetireAsync()
    {
        if (UnretiredInput is { } input)
        {
            try
            {
                await input.DisposeAsync().ConfigureAwait(false);
                UnretiredInput = null;
            }
            catch (Exception error) when (IsOrdinaryFailure(error))
            {
                CleanupFailure = Bound(error.Message);
            }
        }

        if (UnretiredCache is { } cache)
        {
            try
            {
                await cache.DisposeAsync().ConfigureAwait(false);
                UnretiredCache = null;
            }
            catch (Exception error) when (IsOrdinaryFailure(error))
            {
                CleanupFailure = Bound(CleanupFailure is null ? error.Message : CleanupFailure + "; " + error.Message);
            }
        }
    }

    /// <summary>Retains an actionable prefix without allowing adapter diagnostics to grow with the source.</summary>
    private static string Bound(string message)
    {
        return message.Length <= 2048 ? message : message[..2048] + " [truncated]";
    }

    /// <summary>Preserves ordinary item failures while propagating memory exhaustion and process-corrupting faults.</summary>
    private static bool IsOrdinaryFailure(Exception error)
    {
        return error is not (OutOfMemoryException or StackOverflowException or AccessViolationException);
    }
}
