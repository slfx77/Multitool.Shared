namespace Slfx77.Multitool.Core.Media;

/// <summary>Projects caller-declared failure markers into existing ordered, retryable input ownership.</summary>
public static class MediaInputRetirement
{
    private static readonly Lock RetirementGate = new();

    /// <summary>Retains marked prerequisites without disposing them or replacing their original failure.</summary>
    /// <param name="error">The completed failure whose declared markers identify resources requiring retirement.</param>
    /// <param name="cacheKey">The caller's Data key for one cached projected owner.</param>
    /// <param name="ownerStages">Marker groups visited in stage order, then failure order, then key order.</param>
    /// <param name="preparationKeys">Caller-declared Data keys linking retained preparation failures.</param>
    /// <param name="adaptSynchronous">
    ///     Creates a nonnull asynchronous adapter for each unique synchronous resource
    ///     without disposing it. The caller retains its existing synchronous disposal behavior.
    /// </param>
    /// <returns>The cached owner, or null when no declared marker contains a recognized disposable resource.</returns>
    /// <exception cref="ArgumentNullException">
    ///     A failure, adapter, marker collection, stage or marker key is null,
    ///     or the adapter returns a null owner.
    /// </exception>
    /// <exception cref="ArgumentException">The cache key is empty or whitespace.</exception>
    /// <exception cref="Exception">The caller's adapter fails; no projected owner is cached and no resource is disposed.</exception>
    /// <remarks>
    ///     Declared preparation links and aggregate children are visited once by reference identity. Synchronous and
    ///     asynchronous markers and lists preserve their declared order; repeated resources are retained once.
    ///     Resources implementing both interfaces use the caller's synchronous adapter. Adapter creation occurs during
    ///     an uncached lookup; resource retirement remains deferred to the returned <see cref="MediaInputOwner" />.
    ///     Lookup does not dispose resources or alter existing markers. Retain the returned owner before the original
    ///     borrowed source lease and retry retirement explicitly after readers have drained. Call only after the failure's
    ///     declared markers are fully published. One owner is cached per original exception and cache key; later marker
    ///     additions are not incorporated, and distinct exceptions do not share the cache. An empty projection is not cached.
    /// </remarks>
    public static IAsyncDisposable? GetRetirement(Exception error, string cacheKey,
        IReadOnlyList<IReadOnlyList<string>> ownerStages, IReadOnlyList<string> preparationKeys,
        Func<IDisposable, IAsyncDisposable> adaptSynchronous)
    {
        ArgumentNullException.ThrowIfNull(error);
        ArgumentException.ThrowIfNullOrWhiteSpace(cacheKey);
        ArgumentNullException.ThrowIfNull(ownerStages);
        ArgumentNullException.ThrowIfNull(preparationKeys);
        ArgumentNullException.ThrowIfNull(adaptSynchronous);
        lock (RetirementGate)
        {
            if (error.Data[cacheKey] is IAsyncDisposable cached)
            {
                return cached;
            }

            var owner = CreateRetirement(error, ownerStages, preparationKeys, adaptSynchronous);
            if (owner is null)
            {
                return null;
            }

            error.Data[cacheKey] = owner;
            return owner;
        }
    }

    /// <summary>Projects declared owners while an enclosing operation is still publishing its failure markers.</summary>
    /// <param name="error">The current failure, including marked aggregate children and declared preparation links.</param>
    /// <param name="ownerStages">Marker groups in required retirement order.</param>
    /// <param name="preparationKeys">Declared links to earlier preparation failures.</param>
    /// <param name="adaptSynchronous">The existing caller policy for synchronous resource adapters.</param>
    /// <returns>A new ordered owner or null; no result is cached, disposed or installed on the failure.</returns>
    /// <remarks>
    ///     The publishing caller retains the returned owner within its completed superset. Public completed-failure
    ///     lookups still use GetRetirement, so subsequent retries share one cached owner.
    /// </remarks>
    /// <exception cref="ArgumentNullException">A failure, collection, stage, marker key or adapter is null.</exception>
    /// <exception cref="Exception">The adapter fails; no owner has been disposed or cached.</exception>
    internal static IAsyncDisposable? CreateRetirement(Exception error,
        IReadOnlyList<IReadOnlyList<string>> ownerStages, IReadOnlyList<string> preparationKeys,
        Func<IDisposable, IAsyncDisposable> adaptSynchronous)
    {
        ArgumentNullException.ThrowIfNull(error);
        ArgumentNullException.ThrowIfNull(ownerStages);
        ArgumentNullException.ThrowIfNull(preparationKeys);
        ArgumentNullException.ThrowIfNull(adaptSynchronous);
        var failures = CollectFailures(error, preparationKeys);
        var resources = new HashSet<object>(ReferenceEqualityComparer.Instance);
        var owners = new List<IAsyncDisposable>();
        foreach (var stage in ownerStages)
        {
            ArgumentNullException.ThrowIfNull(stage);
            foreach (var failure in failures)
            {
                foreach (var key in stage)
                {
                    ArgumentNullException.ThrowIfNull(key);
                    AddMarker(failure.Data[key], resources, owners, adaptSynchronous);
                }
            }
        }

        return owners.Count == 0 ? null : new MediaInputOwner([.. owners]);
    }

    /// <summary>Collects the original failure, declared preparation links and aggregate children without revisiting cycles.</summary>
    /// <param name="error">The original failure retained first.</param>
    /// <param name="preparationKeys">Declared Data links visited in their order before aggregate children.</param>
    /// <returns>Failures in deterministic discovery order, including aggregate objects and their own markers.</returns>
    /// <exception cref="ArgumentNullException">A preparation marker key is null.</exception>
    private static List<Exception> CollectFailures(Exception error, IReadOnlyList<string> preparationKeys)
    {
        var failures = new List<Exception> { error };
        var visited = new HashSet<Exception>(ReferenceEqualityComparer.Instance) { error };
        for (var index = 0; index < failures.Count; index++)
        {
            var failure = failures[index];
            foreach (var key in preparationKeys)
            {
                ArgumentNullException.ThrowIfNull(key);
                if (failure.Data[key] is Exception preparation && visited.Add(preparation))
                {
                    failures.Add(preparation);
                }
            }

            if (failure is AggregateException aggregate)
            {
                foreach (var child in aggregate.InnerExceptions.Where(visited.Add))
                {
                    failures.Add(child);
                }
            }
        }

        return failures;
    }

    /// <summary>Admits a declared synchronous or asynchronous resource or list, preserving order and reference identity.</summary>
    /// <param name="marker">The unchanged marker value; incompatible diagnostic values are ignored.</param>
    /// <param name="resources">Resource references already retained by an earlier marker.</param>
    /// <param name="owners">Owners and synchronous adapters in their required retirement order.</param>
    /// <param name="adaptSynchronous">The caller's existing synchronous disposal adapter factory.</param>
    /// <exception cref="Exception">The adapter fails; resource retirement has not begun.</exception>
    private static void AddMarker(object? marker, HashSet<object> resources, List<IAsyncDisposable> owners,
        Func<IDisposable, IAsyncDisposable> adaptSynchronous)
    {
        if (marker is IDisposable or IAsyncDisposable)
        {
            AddResource(marker, resources, owners, adaptSynchronous);
        }
        else if (marker is IReadOnlyList<IDisposable> listed)
        {
            foreach (var item in listed)
            {
                AddResource(item, resources, owners, adaptSynchronous);
            }
        }
        else if (marker is IReadOnlyList<IAsyncDisposable> asynchronous)
        {
            foreach (var item in asynchronous)
            {
                AddResource(item, resources, owners, adaptSynchronous);
            }
        }
    }

    /// <summary>Retains one unseen asynchronous owner or adapts its synchronous disposal without starting retirement.</summary>
    /// <param name="resource">The failed resource, or null for an absent list element.</param>
    /// <param name="resources">Resource references already admitted.</param>
    /// <param name="owners">Existing ordered adapters receiving this resource exactly once.</param>
    /// <param name="adaptSynchronous">Called once per unique synchronous resource during this projection attempt.</param>
    /// <exception cref="Exception">The adapter fails; no resource is disposed by this projection.</exception>
    private static void AddResource(object? resource, HashSet<object> resources, List<IAsyncDisposable> owners,
        Func<IDisposable, IAsyncDisposable> adaptSynchronous)
    {
        if (resource is IDisposable synchronous && resources.Add(resource))
        {
            owners.Add(adaptSynchronous(synchronous));
        }
        else if (resource is IAsyncDisposable asynchronous && resources.Add(resource))
        {
            owners.Add(asynchronous);
        }
    }
}
