// SPDX-License-Identifier: 0BSD
namespace Slfx77.Multitool.Core.Lifetime;

/// <summary>Prevents an acquired resource's release without establishing GPU retirement.</summary>
/// <typeparam name="TResource">Borrowed resource retained by the cache entry.</typeparam>
/// <remarks>A pin remains usable after replacement or cache closure until disposed. It does not transfer
/// resource ownership, keep submitted commands alive after disposal, or prove completion. Every access
/// and release belongs to the cache's creating thread, including repeated disposal.</remarks>
public sealed class ResourceResidencyPin<TResource> : IDisposable where TResource : class, IDisposable
{
    private readonly TResource _resource;
    private readonly Action _verifyAccess;
    private readonly Action _release;
    private bool _disposed;

    /// <summary>Creates a borrow before the cache increments its pin counters.</summary>
    /// <param name="resource">Resource whose entry retains ownership.</param>
    /// <param name="verifyAccess">Checks the cache's creating thread.</param>
    /// <param name="release">Returns exactly this borrow's count without releasing the resource.</param>
    internal ResourceResidencyPin(TResource resource, Action verifyAccess, Action release)
    {
        _resource = resource;
        _verifyAccess = verifyAccess;
        _release = release;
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
        if (_disposed) return;
        _release();
        _disposed = true;
    }
}
