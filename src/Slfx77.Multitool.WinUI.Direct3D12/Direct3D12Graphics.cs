using System.Text.Json.Nodes;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.WinUI.Rendering;

namespace Slfx77.Multitool.WinUI.Direct3D12;

/// <summary>Owns a hardware device shared by native viewports on one UI thread.</summary>
/// <remarks>
///     The window retains this owner until all viewport leases retire. The device remains available
///     between leases; Dispose performs final retirement. Device recreation after removal is not implicit.
/// </remarks>
public sealed class Direct3D12Graphics : IDisposable
{
    private readonly HashSet<Direct3D12GraphicsLease> _leases = [];
    private readonly int _threadId = Environment.CurrentManagedThreadId;
    private readonly Direct3D12Trace _trace;
    private bool _initializationAttempted;
    private bool _retired;

    /// <summary>Creates a window-owned graphics provider without allocating native resources yet.</summary>
    public Direct3D12Graphics() : this(new Direct3D12Trace(null))
    {
    }

    /// <summary>Creates a provider with an optional borrowed development diagnostic sink.</summary>
    /// <param name="trace">Failure-contained sink retained through final native cleanup.</param>
    internal Direct3D12Graphics(Direct3D12Trace trace)
    {
        _trace = trace;
    }

    /// <summary>Gets the count of live viewport leases; access belongs to the creating UI thread.</summary>
    public int LeaseCount => _leases.Count;

    /// <summary>Gets or sets whether development boundary events are recorded around native reallocation.</summary>
    /// <remarks>
    ///     Off for every ordinary run and every acceptance profile. Enabling it records the fence-wait
    ///     and swap-chain reallocation boundaries that are otherwise untraced, so a native fail-fast during a
    ///     layout-driven resize can be localized. It adds UI-thread sink calls and changes no graphics behavior.
    /// </remarks>
    internal bool VerboseTrace
    {
        get => _trace.Verbose;
        set => _trace.Verbose = value;
    }

    /// <summary>Gets the exact borrowed native device for backend rendering and development inspection.</summary>
    internal Direct3D12Device? Device { get; private set; }

    /// <summary>Retires the device after all viewport leases; failed cleanup remains owned for retry.</summary>
    /// <exception cref="InvalidOperationException">
    ///     Leases remain, the caller is on another thread,
    ///     or native retirement cannot be proved.
    /// </exception>
    public void Dispose()
    {
        VerifyAccess();
        Device?.VerifyNoExternalCallback();
        _retired = true;
        if (_leases.Count != 0)
        {
            throw new InvalidOperationException("Native viewport leases still own this graphics device.");
        }

        if (Device is { } device)
        {
            var identity = device.Identity;
            device.Dispose();
            Device = null;
            _trace.Write("device-disposed", new JsonObject { ["device"] = identity });
        }
    }

    /// <summary>Creates a borrowed provider for one native panel without acquiring a graphics lease.</summary>
    /// <param name="panel">Panel on this owner's UI thread.</param>
    /// <param name="identity">Stable diagnostic identity; it does not determine scene or source identity.</param>
    /// <returns>A panel-specific provider whose leases are counted by this owner.</returns>
    /// <exception cref="InvalidOperationException">The caller or panel belongs to another thread.</exception>
    /// <exception cref="ObjectDisposedException">Final retirement has begun.</exception>
    public INativeViewportGraphicsProvider ForPanel(SwapChainPanel panel, string identity)
    {
        VerifyAccess();
        ObjectDisposedException.ThrowIf(_retired, this);
        ArgumentNullException.ThrowIfNull(panel);
        ArgumentNullException.ThrowIfNull(identity);
        if (!panel.DispatcherQueue.HasThreadAccess)
        {
            throw new InvalidOperationException("The panel must belong to the graphics owner's UI thread.");
        }

        return new Direct3D12GraphicsProvider(this, panel, identity);
    }

    /// <summary>Publishes the device owner before fallible initialization and counts a completed lease.</summary>
    /// <param name="panel">Exact native panel captured by its provider.</param>
    /// <param name="identity">Diagnostic host identity.</param>
    /// <returns>An exclusively owned lease, with native prerequisites retained by this owner.</returns>
    internal Direct3D12GraphicsLease Acquire(SwapChainPanel panel, string identity)
    {
        VerifyAccess();
        Device?.VerifyNoExternalCallback();
        ObjectDisposedException.ThrowIf(_retired, this);
        if (Device is null)
        {
            if (_initializationAttempted)
            {
                throw new InvalidOperationException("Native device initialization has already been attempted.");
            }

            _initializationAttempted = true;
            Device = new Direct3D12Device(_trace);
            Device.Initialize();
        }

        if (!Device.IsInitialized)
        {
            throw new InvalidOperationException("The graphics owner retains an unusable native device.");
        }

        var lease = new Direct3D12GraphicsLease(this, Device, panel, identity, _trace);
        _leases.Add(lease);
        _trace.Write("lease-acquired", new JsonObject
            { ["host"] = identity, ["device"] = Device.Identity, ["leases"] = LeaseCount });
        return lease;
    }

    /// <summary>Releases one exact lease while retaining the common device for subsequent viewports.</summary>
    /// <param name="lease">The successfully retired lease.</param>
    /// <param name="identity">Diagnostic host identity.</param>
    internal void Release(Direct3D12GraphicsLease lease, string identity)
    {
        VerifyAccess();
        if (_leases.Remove(lease))
        {
            _trace.Write("lease-released", new JsonObject
                { ["host"] = identity, ["device"] = Device?.Identity ?? 0, ["leases"] = LeaseCount });
        }
    }

    /// <summary>Rejects graphics ownership changes outside the thread which created this provider.</summary>
    private void VerifyAccess()
    {
        if (Environment.CurrentManagedThreadId != _threadId)
        {
            throw new InvalidOperationException("Native graphics ownership must remain on its creating UI thread.");
        }
    }
}
