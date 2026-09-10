using System.Text.Json.Nodes;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.Core.Lifetime;
using Slfx77.Multitool.WinUI.Rendering;

namespace Slfx77.Multitool.ControlGallery.Rendering;

/// <summary>Shares one explicitly owned hardware device between two panel-specific providers.</summary>
internal sealed class NativeViewportProbeGraphics(NativeViewportProbeTrace trace) : IDisposable
{
    private readonly HashSet<Lease> _leases = [];
    private NativeViewportProbeDevice? _device;
    private bool _retired;
    private bool _initializationAttempted;

    /// <summary>Gets the exact number of live counted leases, independently of surface mounts.</summary>
    internal int LeaseCount => _leases.Count;
    /// <summary>Gets the actual common device identity, or zero after successful final retirement.</summary>
    internal long DeviceIdentity => _device?.Identity ?? 0;
    /// <summary>Gets the last real target signaled on the retained common queue.</summary>
    internal ulong LastSignaledFence => _device?.LastSignaledFence ?? 0;
    /// <summary>Gets the last real completion observed on the retained common queue.</summary>
    internal ulong LastCompletedFence => _device?.LastCompletedFence ?? 0;
    /// <summary>Gets actual removal-interface support from the retained device, or null before the explicit query.</summary>
    internal bool? RemovalInterfaceSupported => _device?.RemovalInterfaceSupported;
    /// <summary>Gets the actual explicit API call count while the device remains owned.</summary>
    internal int RemovalCallCount => _device?.RemovalCallCount ?? 0;
    /// <summary>Gets the actual observed removed-reason HRESULT while the device remains owned.</summary>
    internal int NativeRemovedReason => _device?.NativeRemovedReason ?? 0;
    /// <summary>Gets the actual observed post-removal fence value while the device remains owned.</summary>
    internal ulong NativeRemovalFence => _device?.NativeRemovalFence ?? 0;
    /// <summary>Gets whether an observed native failure HRESULT proves the retained device terminal.</summary>
    internal bool IsRemovalProven => _device?.IsRemovalProven == true;

    /// <summary>Runs the separately admitted explicit removal command against this pool's one owned device.</summary>
    /// <returns>Actual interface availability; false leaves an explicit test gap.</returns>
    internal bool RemoveOwnedDevice()
    {
        ObjectDisposedException.ThrowIf(_retired, this);
        if (_device is null || _leases.Count != 2)
            throw new InvalidOperationException("The removal probe requires both counted native host leases.");
        return _device.RemoveOwnedDevice();
    }

    /// <summary>Creates a borrowed provider bound to one native panel; it does not acquire graphics yet.</summary>
    /// <param name="panel">Actual NativeViewport panel.</param>
    /// <param name="host">Stable fixture host label.</param>
    /// <returns>The panel-specific provider with no independent native ownership.</returns>
    internal INativeViewportGraphicsProvider ForPanel(SwapChainPanel panel, string host) => new Provider(this, panel, host);

    /// <summary>Initializes the shared device once and counts one successfully constructed lease.</summary>
    /// <param name="panel">Panel captured by the provider.</param>
    /// <param name="host">Stable host identity.</param>
    /// <returns>A counted lease which retains failed constructed surfaces.</returns>
    private Lease Acquire(SwapChainPanel panel, string host)
    {
        ObjectDisposedException.ThrowIf(_retired, this);
        if (_device is null)
        {
            if (_initializationAttempted) throw new InvalidOperationException("The fixture device is already retired.");
            _initializationAttempted = true;
            _device = new NativeViewportProbeDevice(trace);
            _device.Initialize();
        }
        if (!_device.IsInitialized) throw new InvalidOperationException("The fixture retains an unusable native device.");
        var lease = new Lease(this, _device, panel, host, trace);
        _leases.Add(lease);
        trace.Write("lease-acquired", new JsonObject { ["host"] = host, ["device"] = DeviceIdentity, ["leases"] = LeaseCount });
        return lease;
    }

    /// <summary>Removes a lease only once and keeps the final device reachable through any disposal failure.</summary>
    /// <param name="lease">Exact counted lease being retired.</param>
    /// <param name="host">Diagnostic host identity.</param>
    private void Release(Lease lease, string host)
    {
        var removed = _leases.Remove(lease);
        if (_leases.Count == 0 && _device is { } device)
        {
            var identity = device.Identity;
            device.Dispose();
            _device = null;
            trace.Write("device-disposed", new JsonObject { ["device"] = identity });
        }
        if (removed) trace.Write("lease-released", new JsonObject { ["host"] = host, ["device"] = DeviceIdentity, ["leases"] = LeaseCount });
    }

    /// <summary>Retires the provider only after both viewport-owned leases have completed cleanup.</summary>
    public void Dispose()
    {
        _retired = true;
        if (_leases.Count != 0) throw new InvalidOperationException("Native viewport leases still own this device.");
        if (_device is { } device) { device.Dispose(); _device = null; }
    }

    /// <summary>Borrowed panel-specific factory; all actual graphics lifetime belongs to the shared pool and its leases.</summary>
    /// <param name="owner">Common device owner.</param>
    /// <param name="panel">Exact native binding target.</param>
    /// <param name="host">Stable host label.</param>
    private sealed class Provider(NativeViewportProbeGraphics owner, SwapChainPanel panel, string host) : INativeViewportGraphicsProvider
    {
        /// <summary>Acquires one counted lease for this exact panel.</summary>
        /// <returns>The exclusively owned lease.</returns>
        public INativeViewportGraphicsLease Acquire() => owner.Acquire(panel, host);
    }

    /// <summary>Retains constructed-surface failures ahead of releasing its counted shared-device lease.</summary>
    /// <param name="owner">Pool whose device outlives every host surface.</param>
    /// <param name="device">Actual borrowed native device.</param>
    /// <param name="panel">Panel whose swap chain this lease creates.</param>
    /// <param name="host">Stable host label.</param>
    /// <param name="trace">Borrowed native evidence writer.</param>
    internal sealed class Lease(NativeViewportProbeGraphics owner, NativeViewportProbeDevice device,
        SwapChainPanel panel, string host, NativeViewportProbeTrace trace) : INativeViewportGraphicsLease
    {
        private NativeViewportProbeSurface? _construction;
        private RetiredResourceDisposal? _retirement;

        /// <summary>Gets the exact borrowed device used by the renderer.</summary>
        internal NativeViewportProbeDevice Device => device;

        /// <summary>Registers construction before any fallible binding, then transfers the completed surface.</summary>
        /// <param name="width">Positive native pixel width.</param>
        /// <param name="height">Positive native pixel height.</param>
        /// <returns>The actual panel-bound surface.</returns>
        public INativeViewportSurface CreateSurface(uint width, uint height)
        {
            if (_retirement is not null || _construction is not null)
                throw new InvalidOperationException("The fixture lease retains unfinished surface construction.");
            _construction = new NativeViewportProbeSurface(device, panel, host, trace);
            _construction.Initialize(width, height);
            var result = _construction;
            _construction = null;
            return result;
        }

        /// <summary>Uses only actual fence completion or native device-removal evidence.</summary>
        /// <param name="failure">Native failure retained when retirement cannot be proved.</param>
        /// <returns>The current graphics retirement proof.</returns>
        public NativeViewportRetirement EstablishRetirement(out Exception? failure) => device.EstablishRetirement(out failure);

        /// <summary>Retries constructed-surface cleanup before once-only release of the shared-device count.</summary>
        public void Dispose()
        {
            if (_retirement is null)
            {
                var cleanup = new RetiredResourceDisposal();
                cleanup.Add(_construction, "incomplete surface");
                cleanup.Add(() => owner.Release(this, host), "device lease", 1);
                _retirement = cleanup;
                _construction = null;
            }
            _retirement.Dispose();
        }
    }
}
