// SPDX-License-Identifier: 0BSD

using System.Diagnostics.CodeAnalysis;
using Vortice.Direct3D12;

namespace Slfx77.Multitool.WinUI.Direct3D12.Shaders;

/// <summary>Creates caller-keyed native pipelines on demand, retaining each independent family's release ownership.</summary>
/// <typeparam name="TKey">The caller's immutable permutation identity, compared by the supplied comparer.</typeparam>
/// <remarks>
///     All access belongs to the creating thread. The device and direct root owner are borrowed; callers keep both alive
///     through successful cache disposal. The constructor allocates no native objects or root dependencies. Each miss
///     retains an entry before constructing a capacity-one dependent family. Returned pipelines are borrowed and must
///     never be released separately. Factories must not submit work, retain or dispose their family, or reenter this
///     cache.
///     No capacity limit, eviction, GPU submission, fence or retirement policy is imposed. Before Clear or Dispose,
///     callers
///     must retire every recorded/submitted user or establish device removal. Native creation cannot be interrupted.
///     Failed creation releases only its unused family. If that release fails, existing hits remain available but new
///     misses are rejected until Clear or Dispose retries cleanup, preventing repeated failures from accumulating owners.
/// </remarks>
public sealed class ShaderPipelineCache<TKey> : IDisposable where TKey : notnull
{
    private readonly ID3D12Device _device;
    private readonly Dictionary<TKey, ShaderPipelineCacheEntry> _published;
    private readonly List<ShaderPipelineCacheEntry> _retained = [];
    private readonly ShaderPipelineResources _rootOwner;
    private readonly int _threadId = Environment.CurrentManagedThreadId;
    private bool _busy;
    private bool _clearPending;
    private bool _creationCleanupPending;
    private bool _disposed;

    /// <summary>Creates an empty managed cache without validating or acquiring a native root dependency.</summary>
    /// <param name="device">Borrowed device matching the exact device object used by the direct root owner.</param>
    /// <param name="rootOwner">Borrowed direct signature owner, which must be initialized before the first miss.</param>
    /// <param name="comparer">Optional stable key comparison; null uses the default comparer.</param>
    /// <exception cref="ArgumentNullException">The device or root owner is null.</exception>
    public ShaderPipelineCache(ID3D12Device device, ShaderPipelineResources rootOwner,
        IEqualityComparer<TKey>? comparer = null)
    {
        ArgumentNullException.ThrowIfNull(device);
        ArgumentNullException.ThrowIfNull(rootOwner);
        _device = device;
        _rootOwner = rootOwner;
        _published = new Dictionary<TKey, ShaderPipelineCacheEntry>(comparer);
    }

    /// <summary>The number of published keys; zero once Clear or Dispose begins, including failed release attempts.</summary>
    /// <exception cref="InvalidOperationException">Access is on another thread.</exception>
    public int Count
    {
        get
        {
            VerifyAccess();
            return _published.Count;
        }
    }

    /// <summary>The number of retained families, including unfinished creation or failed cleanup entries.</summary>
    /// <exception cref="InvalidOperationException">Access is on another thread.</exception>
    public int RetainedEntryCount
    {
        get
        {
            VerifyAccess();
            return _retained.Count;
        }
    }

    /// <summary>Permanently closes lookup and creation, then releases caller-retired ownership with idempotent retries.</summary>
    /// <remarks>
    ///     The caller proves GPU retirement first and retains this cache if release fails. Repeated calls retry
    ///     only retained families; successful disposal leaves the borrowed device and root owner untouched.
    /// </remarks>
    /// <exception cref="InvalidOperationException">Disposal is on another thread or reentrant.</exception>
    /// <exception cref="AggregateException">Native release failed and retained entries require another disposal attempt.</exception>
    public void Dispose()
    {
        VerifyAccess();
        VerifyIdle();
        _disposed = true;
        ReleaseEntries();
    }

    /// <summary>Looks up an existing borrowed pipeline without invoking a factory or acquiring native ownership.</summary>
    /// <param name="key">The exact caller-defined permutation identity.</param>
    /// <param name="pipeline">The published borrowed handle, or null for a missing key.</param>
    /// <returns>True when the key has a live published pipeline.</returns>
    /// <exception cref="ArgumentNullException">The key is null.</exception>
    /// <exception cref="InvalidOperationException">
    ///     Access is on another thread, reentrant, pending Clear, or a borrowed handle
    ///     was released externally.
    /// </exception>
    /// <exception cref="ObjectDisposedException">Dispose has begun.</exception>
    public bool TryGet(TKey key, [NotNullWhen(true)] out ID3D12PipelineState? pipeline)
    {
        VerifyAvailable();
        ArgumentNullException.ThrowIfNull(key);
        _busy = true;
        try
        {
            if (_published.TryGetValue(key, out var entry))
            {
                pipeline = RequireLivePipeline(entry);
                return true;
            }

            pipeline = null;
            return false;
        }
        finally
        {
            _busy = false;
        }
    }

    /// <summary>Returns an existing pipeline or synchronously creates and publishes one independently owned entry.</summary>
    /// <typeparam name="TState">The caller's factory state, passed directly without requiring a captured delegate.</typeparam>
    /// <param name="key">A stable permutation identity.</param>
    /// <param name="state">Borrowed synchronous factory state; the cache does not retain it.</param>
    /// <param name="create">
    ///     On a miss, creates slot zero through the supplied family and returns that exact handle.
    ///     The callback must not submit work or dispose/retain the supplied family or its borrowed root.
    /// </param>
    /// <param name="cancellationToken">Checked before lookup and after the callback; native work cannot be interrupted.</param>
    /// <returns>The same borrowed native wrapper on every successful lookup of a key.</returns>
    /// <exception cref="ArgumentNullException">The key or callback is null.</exception>
    /// <exception cref="InvalidOperationException">
    ///     Access is unavailable, a creation cleanup blocks a miss, or the callback
    ///     returns a foreign/unpublished handle.
    /// </exception>
    /// <exception cref="ObjectDisposedException">Dispose has begun or the callback disposed its family.</exception>
    /// <exception cref="OperationCanceledException">Cancellation prevents lookup or publication; unused ownership is released.</exception>
    /// <exception cref="AggregateException">
    ///     Creation and its cleanup failed; this cache retains the failed owner for Clear or
    ///     Dispose.
    /// </exception>
    /// <remarks>Callbacks and native driver work can fail. Existing published entries remain unchanged by a failed miss.</remarks>
    public ID3D12PipelineState GetOrCreate<TState>(TKey key, TState state,
        Func<TState, ShaderPipelineResources, ID3D12PipelineState> create,
        CancellationToken cancellationToken = default)
    {
        VerifyAvailable();
        ArgumentNullException.ThrowIfNull(key);
        ArgumentNullException.ThrowIfNull(create);
        cancellationToken.ThrowIfCancellationRequested();
        _busy = true;
        try
        {
            if (_published.TryGetValue(key, out var cached))
            {
                return RequireLivePipeline(cached);
            }

            if (_creationCleanupPending)
            {
                throw new InvalidOperationException(
                    "An unused pipeline family requires cleanup; retire cached users and retry Clear before creating another pipeline.");
            }

            var entry = new ShaderPipelineCacheEntry();
            _retained.Add(entry);
            try
            {
                entry.Family = new ShaderPipelineResources(_device, 1);
                entry.Family.InitializeSharedRoot(_rootOwner, cancellationToken);
                var pipeline = create(state, entry.Family);
                cancellationToken.ThrowIfCancellationRequested();
                if (!entry.Family.TryGetPipeline(0, out var owned) || !ReferenceEquals(pipeline, owned) ||
                    owned.NativePointer == IntPtr.Zero)
                {
                    throw new InvalidOperationException(
                        "The pipeline callback must return the exact live handle published in its family's slot zero.");
                }

                entry.Pipeline = owned;
                _published.Add(key, entry);
                return owned;
            }
            catch (Exception failure)
            {
                entry.Pipeline = null;
                try
                {
                    entry.Release();
                    _retained.Remove(entry);
                }
                catch (Exception cleanupFailure)
                {
                    _creationCleanupPending = true;
                    throw new AggregateException(
                        "Pipeline creation failed and unused native ownership remains retained for cleanup.", failure,
                        cleanupFailure);
                }

                throw;
            }
        }
        finally
        {
            _busy = false;
        }
    }

    /// <summary>Unpublishes every key, then releases independent caller-retired families; success permits later creation.</summary>
    /// <remarks>
    ///     The caller proves GPU retirement first. Failed families remain retained and all lookups stay unavailable
    ///     until a later Clear succeeds. Each retained sibling is attempted even when another sibling fails.
    /// </remarks>
    /// <exception cref="InvalidOperationException">Access is on another thread or reentrant.</exception>
    /// <exception cref="ObjectDisposedException">Dispose has begun.</exception>
    /// <exception cref="AggregateException">One or more releases failed and remain owned for retry.</exception>
    public void Clear()
    {
        VerifyAccess();
        ObjectDisposedException.ThrowIf(_disposed, this);
        VerifyIdle();
        ReleaseEntries();
    }

    /// <summary>Marks all results unavailable before attempting independent releases and retaining every failed family.</summary>
    private void ReleaseEntries()
    {
        _busy = true;
        _clearPending = true;
        _published.Clear();
        foreach (var entry in _retained)
        {
            entry.Pipeline = null;
        }

        List<Exception>? failures = null;
        try
        {
            for (var index = _retained.Count - 1; index >= 0; index--)
            {
                try
                {
                    _retained[index].Release();
                    _retained.RemoveAt(index);
                }
                catch (Exception failure)
                {
                    (failures ??= []).Add(failure);
                }
            }

            if (_retained.Count == 0)
            {
                _clearPending = false;
                _creationCleanupPending = false;
            }
        }
        finally
        {
            _busy = false;
        }

        if (failures is not null)
        {
            throw new AggregateException("Pipeline cache releases remain pending; retain the cache and retry cleanup.",
                failures);
        }
    }

    /// <summary>Rejects a borrowed wrapper disposed outside its retained family.</summary>
    /// <param name="entry">An entry already present in the published-key dictionary.</param>
    /// <returns>The unchanged live native wrapper.</returns>
    private static ID3D12PipelineState RequireLivePipeline(ShaderPipelineCacheEntry entry)
    {
        var pipeline = entry.Pipeline;
        if (pipeline is null || pipeline.NativePointer == IntPtr.Zero)
        {
            throw new InvalidOperationException("A borrowed cached pipeline was released outside its owning family.");
        }

        return pipeline;
    }

    /// <summary>Rejects unavailable access before a lookup, callback or native ownership change.</summary>
    private void VerifyAvailable()
    {
        VerifyAccess();
        ObjectDisposedException.ThrowIf(_disposed, this);
        VerifyIdle();
        if (_clearPending)
        {
            throw new InvalidOperationException(
                "Pipeline cache cleanup remains pending; retry Clear before accessing pipelines.");
        }
    }

    /// <summary>Prevents callbacks or key comparers from recursively mutating an unfinished cache operation.</summary>
    private void VerifyIdle()
    {
        if (_busy)
        {
            throw new InvalidOperationException("Shader pipeline cache operations cannot be reentered.");
        }
    }

    /// <summary>Enforces the serialized creating-thread ownership contract before observing or mutating state.</summary>
    private void VerifyAccess()
    {
        if (Environment.CurrentManagedThreadId != _threadId)
        {
            throw new InvalidOperationException("Shader pipeline caches belong to their creating thread.");
        }
    }
}
