// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Lifetime;

/// <summary>Retains one resource for serialized keyed access and owns its final asynchronous retirement.</summary>
/// <typeparam name="TKey">The caller's source identity, compared using its supplied equality policy.</typeparam>
/// <typeparam name="TResource">An owned resource whose synchronous disposal retires it before a source switch.</typeparam>
/// <remarks>
///     Calls and factory/disposal callbacks must be serialized and non-reentrant. Returned resources are borrowed;
///     callers must close admitted cursors before switching keys. Previous resources are not retained for later
///     draining: their synchronous disposal owns that release. This owner creates no worker or automatic retry.
///     Adapted from the owned AWE AudioExportReadSession and TextureSourceCache at be7e534 under scoped 0BSD terms.
/// </remarks>
public sealed class SequentialResourceOwner<TKey, TResource> : IDisposable, IAsyncDisposable
    where TKey : notnull
    where TResource : class, IDisposable, IAsyncDisposable
{
    private readonly IEqualityComparer<TKey> _comparer;
    private readonly Func<TKey, TResource> _open;
    private bool _hasKey;
    private TKey? _key;
    private TResource? _resource;
    private Task? _retirement;

    /// <summary>Creates an empty owner without opening a resource or choosing the application's key semantics.</summary>
    /// <param name="open">Synchronous factory transferring one nonnull resource on successful return.</param>
    /// <param name="comparer">The caller's key comparison, or the default comparer when omitted.</param>
    /// <exception cref="ArgumentNullException">The factory is null.</exception>
    public SequentialResourceOwner(Func<TKey, TResource> open, IEqualityComparer<TKey>? comparer = null)
    {
        ArgumentNullException.ThrowIfNull(open);
        _open = open;
        _comparer = comparer ?? EqualityComparer<TKey>.Default;
    }

    /// <summary>Whether final retirement has begun and further resource requests are rejected.</summary>
    public bool IsDisposed { get; private set; }

    /// <summary>Rejects new requests and returns the cached final retirement, including after synchronous disposal.</summary>
    /// <returns>The same resource-release task on every successful call, preserving asynchronous failures.</returns>
    /// <remarks>
    ///     If resource disposal throws before returning its awaitable, that initial call throws and later
    ///     calls return the cached faulted task. The failed resource remains retained without another release attempt.
    /// </remarks>
    public ValueTask DisposeAsync()
    {
        return new ValueTask(Retire());
    }

    /// <summary>Rejects new requests and starts final asynchronous retirement without waiting for admitted work.</summary>
    /// <remarks>
    ///     A synchronous retirement-initiation failure propagates immediately. Later completion or failure
    ///     is observed through <see cref="DisposeAsync" />; repeated calls never initiate another release.
    /// </remarks>
    public void Dispose()
    {
        _ = Retire();
    }

    /// <summary>Borrows the current resource for an equal key, or retires it before opening the requested key.</summary>
    /// <param name="key">The application's next nonnull source identity.</param>
    /// <returns>The same borrowed resource for equal keys, or the newly owned resource after a successful switch.</returns>
    /// <exception cref="ObjectDisposedException">Final retirement has begun.</exception>
    /// <exception cref="ArgumentNullException">The key is null.</exception>
    /// <exception cref="InvalidOperationException">The factory returned null.</exception>
    /// <remarks>
    ///     Factory and disposal failures propagate unchanged. A failed factory leaves the owner empty so another
    ///     request retries opening. A failed synchronous disposal retains the resource without a reusable key;
    ///     the next request retries disposal before invoking any factory.
    /// </remarks>
    public TResource GetOrOpen(TKey key)
    {
        ObjectDisposedException.ThrowIf(IsDisposed, this);
        ArgumentNullException.ThrowIfNull(key);
        if (_hasKey && _comparer.Equals(_key!, key))
        {
            return _resource!;
        }

        _hasKey = false;
        _key = default;
        _resource?.Dispose();
        _resource = null;
        var resource = _open(key) ?? throw new InvalidOperationException("The resource factory returned null.");
        _resource = resource;
        _key = key;
        _hasKey = true;
        return resource;
    }

    /// <summary>Initiates the sole final release and preserves synchronous initiation failure for later observation.</summary>
    /// <returns>The cached completion, or an already completed task when no resource was opened.</returns>
    private Task Retire()
    {
        if (_retirement is not null)
        {
            return _retirement;
        }

        IsDisposed = true;
        _hasKey = false;
        _key = default;
        try
        {
            _retirement = _resource?.DisposeAsync().AsTask() ?? Task.CompletedTask;
            _resource = null;
            return _retirement;
        }
        catch (Exception error)
        {
            _retirement = Task.FromException(error);
            throw;
        }
    }
}
