// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Lifetime;

/// <summary>Prevents an acquired resource's release without establishing GPU retirement.</summary>
/// <typeparam name="TResource">Borrowed resource retained by the cache entry.</typeparam>
/// <remarks>
///     A pin remains usable after replacement or cache closure until disposed. It does not transfer
///     resource ownership, keep submitted commands alive after disposal, or prove completion. Every access
///     and release belongs to the cache's creating thread, including repeated disposal.
/// </remarks>
public sealed class ResourceResidencyPin<TResource> : IDisposable where TResource : class, IDisposable
{
    private readonly Action _release;
    private readonly TResource _resource;
    private readonly Func<ResourceResidencyPin<TResource>> _retain;
    private readonly Action _verifyAccess;
    private bool _disposed;

    /// <summary>Creates a borrow before the cache increments its pin counters.</summary>
    /// <param name="resource">Resource whose entry retains ownership.</param>
    /// <param name="verifyAccess">Checks the cache's creating thread.</param>
    /// <param name="release">Returns exactly this borrow's count without releasing the resource.</param>
    /// <param name="retain">Acquires another borrow from the same exact entry without key lookup.</param>
    internal ResourceResidencyPin(TResource resource, Action verifyAccess, Action release,
        Func<ResourceResidencyPin<TResource>> retain)
    {
        _resource = resource;
        _verifyAccess = verifyAccess;
        _release = release;
        _retain = retain;
    }

    /// <summary>Gets the borrowed resource until this exact pin is returned.</summary>
    /// <exception cref="ObjectDisposedException">The pin was returned.</exception>
    /// <exception cref="InvalidOperationException">Access is outside the creating thread.</exception>
    public TResource Resource
    {
        get
        {
            _verifyAccess();
            ObjectDisposedException.ThrowIf(_disposed, this);
            return _resource;
        }
    }

    /// <summary>Returns this borrow once without disposing its resource or establishing completion.</summary>
    /// <exception cref="InvalidOperationException">Access is outside the creating thread or an ownership callback is active.</exception>
    public void Dispose()
    {
        _verifyAccess();
        if (_disposed)
        {
            return;
        }

        _release();
        _disposed = true;
    }

    /// <summary>Creates an independent pin on this exact resource, including after replacement, removal or cache closure.</summary>
    /// <returns>A new creating-thread borrow whose lifetime is independent of this pin.</returns>
    /// <exception cref="ObjectDisposedException">This source pin was already returned.</exception>
    /// <exception cref="InvalidOperationException">
    ///     Access is outside the creating thread, an ownership callback is active,
    ///     or pin counts are exhausted.
    /// </exception>
    /// <remarks>
    ///     This preserves an existing retained identity without looking up the current resource for its key.
    ///     It neither makes a retired entry current again nor proves that any GPU use has completed.
    /// </remarks>
    public ResourceResidencyPin<TResource> Retain()
    {
        _verifyAccess();
        ObjectDisposedException.ThrowIf(_disposed, this);
        return _retain();
    }
}
