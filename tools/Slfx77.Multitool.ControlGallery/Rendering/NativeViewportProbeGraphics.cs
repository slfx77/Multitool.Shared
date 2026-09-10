using System.Text.Json.Nodes;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.WinUI.Direct3D12;
using Slfx77.Multitool.WinUI.Rendering;
using Vortice.Direct3D12;

namespace Slfx77.Multitool.ControlGallery.Rendering;

/// <summary>Adapts the shared graphics owner to the development-only native removal probe.</summary>
internal sealed class NativeViewportProbeGraphics : IDisposable
{
    private readonly NativeViewportProbeTrace _trace;
    private readonly Direct3D12Graphics _graphics;
    private bool _removalRequested;

    /// <summary>Creates the shared implementation with the existing native evidence sink.</summary>
    /// <param name="trace">Borrowed development trace retained through graphics cleanup.</param>
    internal NativeViewportProbeGraphics(NativeViewportProbeTrace trace)
    {
        _trace = trace;
        _graphics = new Direct3D12Graphics(new Direct3D12Trace(trace.Write));
    }

    /// <summary>Gets the actual shared owner's counted leases.</summary>
    internal int LeaseCount => _graphics.LeaseCount;
    /// <summary>Gets the exact shared hardware device identity.</summary>
    internal long DeviceIdentity => _graphics.Device?.Identity ?? 0;
    /// <summary>Gets the last actual queue fence target.</summary>
    internal ulong LastSignaledFence => _graphics.Device?.LastSignaledFence ?? 0;
    /// <summary>Gets the last actual proven queue completion.</summary>
    internal ulong LastCompletedFence => _graphics.Device?.LastCompletedFence ?? 0;

    /// <summary>Reads current native health from the retained device, including zero-lease intervals.</summary>
    /// <returns>Owned native identity, initialization, removed-reason and fence observations.</returns>
    internal JsonObject ReadCurrentDeviceState()
    {
        var device = _graphics.Device;
        device?.VerifyAccess();
        return new JsonObject
        {
            ["device"] = device?.Identity ?? 0, ["initialized"] = device?.IsInitialized ?? false,
            ["removedReason"] = device?.Device?.DeviceRemovedReason.Code,
            ["completedFence"] = device?.CompletedFenceValue ?? 0
        };
    }

    /// <summary>Creates a borrowed panel provider using the shared native implementation.</summary>
    /// <param name="panel">Exact native presentation panel.</param>
    /// <param name="host">Stable diagnostic host identity.</param>
    /// <returns>The shared implementation's panel provider.</returns>
    internal INativeViewportGraphicsProvider ForPanel(SwapChainPanel panel, string host) => _graphics.ForPanel(panel, host);

    /// <summary>Gets actual Device5 query support, or null before the explicit removal command.</summary>
    internal bool? RemovalInterfaceSupported { get; private set; }
    /// <summary>Gets the number of explicit calls attempted on this device's removal interface.</summary>
    internal int RemovalCallCount { get; private set; }
    /// <summary>Gets the last actual native removed-reason HRESULT observed by the explicit probe.</summary>
    internal int NativeRemovedReason { get; private set; }
    /// <summary>Gets the actual fence value observed after the removal command, including the terminal sentinel.</summary>
    internal ulong NativeRemovalFence { get; private set; }
    /// <summary>Gets whether the real native removed-reason HRESULT proves this device terminal.</summary>
    internal bool IsRemovalProven => _removalRequested && NativeRemovedReason < 0;

    /// <summary>Removes only this owned native device after proving actual interface support and initial health.</summary>
    /// <returns>False if the actual Device5 interface is unavailable; this is an unexecuted gate, not success.</returns>
    internal bool RemoveOwnedDevice()
    {
        if (_graphics.Device is not { IsInitialized: true } || _graphics.LeaseCount != 2 || _removalRequested)
            throw new InvalidOperationException("The explicit device-removal command requires one live, not-yet-removed fixture device.");
        _graphics.Device.VerifyAccess();
        using var device5 = _graphics.Device!.Device.QueryInterfaceOrNull<ID3D12Device5>();
        RemovalInterfaceSupported = device5 is not null;
        var reasonBefore = _graphics.Device!.Device.DeviceRemovedReason;
        var fenceBefore = _graphics.Device!.CompletedFenceValue;
        _trace.Write("removal-interface", new JsonObject
        {
            ["device"] = DeviceIdentity, ["supported"] = RemovalInterfaceSupported,
            ["iid"] = typeof(ID3D12Device5).GUID.ToString(),
            ["reasonBefore"] = reasonBefore.Code, ["fenceBefore"] = fenceBefore
        });
        if (device5 is null) return false;
        if (reasonBefore.Failure || fenceBefore == ulong.MaxValue)
            throw new InvalidOperationException("The removal probe requires an initially healthy actual native device.");
        _removalRequested = true;
        RemovalCallCount++;
        _trace.Write("removal-requested", new JsonObject { ["device"] = DeviceIdentity, ["calls"] = RemovalCallCount });
        device5.RemoveDevice();
        ObserveRemoval();
        _trace.Write("removal-observed", RemovalState());
        return true;
    }

    /// <summary>Reads native evidence from the still-owned device and fence without manufacturing terminal state.</summary>
    private void ObserveRemoval()
    {
        NativeRemovedReason = _graphics.Device!.Device.DeviceRemovedReason.Code;
        NativeRemovalFence = _graphics.Device!.CompletedFenceValue;
    }

    /// <summary>Captures the exact device and actual terminal evidence for the separate failure gate.</summary>
    /// <returns>Owned diagnostic fields containing native values.</returns>
    private JsonObject RemovalState() => new()
    {
        ["device"] = DeviceIdentity, ["reason"] = NativeRemovedReason,
        ["fence"] = NativeRemovalFence, ["calls"] = RemovalCallCount,
        ["terminal"] = IsRemovalProven
    };

    /// <summary>Performs the shared owner's final cleanup after both native hosts retire.</summary>
    public void Dispose() => _graphics.Dispose();
}
