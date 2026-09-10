using System.Runtime.InteropServices;
using System.Text.Json.Nodes;
using Slfx77.Multitool.Core.Lifetime;
using Slfx77.Multitool.WinUI.Rendering;
using Vortice.Direct3D;
using Vortice.Direct3D12;
using Vortice.DXGI;
using Vortice.Mathematics;

namespace Slfx77.Multitool.ControlGallery.Rendering;

/// <summary>Minimal real D3D12 fixture device, direct recorder and fence; no game resources or fallback renderer.</summary>
internal sealed class NativeViewportProbeDevice : IDisposable
{
    private readonly NativeViewportProbeTrace _trace;
    private readonly RetiredResourceDisposal _resources = new();
    private readonly AutoResetEvent _fenceEvent = new(false);
    private readonly int _threadId = Environment.CurrentManagedThreadId;
    private readonly Vortice.RawRect[] _marker = new Vortice.RawRect[1];
    private ID3D12CommandAllocator? _allocator;
    private ID3D12GraphicsCommandList? _commands;
    private ID3D12Fence? _fence;
    private ulong _nextFence = 1;
    private bool _submitted;
    private bool _stopping;
    private bool _initialized;
    private bool _retirementProven;
    private bool _removalRequested;

    /// <summary>Publishes the device owner before its fallible native initialization.</summary>
    /// <param name="trace">Borrowed evidence writer retained through device cleanup.</param>
    internal NativeViewportProbeDevice(NativeViewportProbeTrace trace)
    {
        _trace = trace;
        _resources.Add(_fenceEvent, "completion event", 1);
    }

    /// <summary>Gets the initialized native factory retained through all surfaces.</summary>
    internal IDXGIFactory4 Factory { get; private set; } = null!;
    /// <summary>Gets the actual hardware device; the fixture does not silently substitute software.</summary>
    internal ID3D12Device Device { get; private set; } = null!;
    /// <summary>Gets the shared direct queue used by both presentation surfaces.</summary>
    internal ID3D12CommandQueue Queue { get; private set; } = null!;
    /// <summary>Gets whether all native prerequisites were initialized successfully.</summary>
    internal bool IsInitialized => _initialized && !_stopping;
    /// <summary>Gets an identity tied to the actual native device object.</summary>
    internal long Identity => Device?.NativePointer.ToInt64() ?? 0;
    /// <summary>Gets the real adapter label captured at device creation.</summary>
    internal string Adapter { get; private set; } = string.Empty;
    /// <summary>Gets the last fence target accepted by the actual shared direct queue.</summary>
    internal ulong LastSignaledFence { get; private set; }
    /// <summary>Gets the last actual fence completion value which proved the submitted work drained.</summary>
    internal ulong LastCompletedFence { get; private set; }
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
        VerifyAccess();
        if (!IsInitialized || _removalRequested)
            throw new InvalidOperationException("The explicit device-removal command requires one live, not-yet-removed fixture device.");
        using var device5 = Device.QueryInterfaceOrNull<ID3D12Device5>();
        RemovalInterfaceSupported = device5 is not null;
        var reasonBefore = Device.DeviceRemovedReason;
        var fenceBefore = _fence!.CompletedValue;
        _trace.Write("removal-interface", new JsonObject
        {
            ["device"] = Identity, ["supported"] = RemovalInterfaceSupported,
            ["iid"] = typeof(ID3D12Device5).GUID.ToString(),
            ["reasonBefore"] = reasonBefore.Code, ["fenceBefore"] = fenceBefore
        });
        if (device5 is null) return false;
        if (reasonBefore.Failure || fenceBefore == ulong.MaxValue)
            throw new InvalidOperationException("The removal probe requires an initially healthy actual native device.");
        _removalRequested = true;
        RemovalCallCount++;
        _trace.Write("removal-requested", new JsonObject { ["device"] = Identity, ["calls"] = RemovalCallCount });
        device5.RemoveDevice();
        ObserveRemoval();
        _trace.Write("removal-observed", RemovalState());
        return true;
    }

    /// <summary>Reads native evidence from the still-owned device and fence without manufacturing terminal state.</summary>
    private void ObserveRemoval()
    {
        NativeRemovedReason = Device.DeviceRemovedReason.Code;
        NativeRemovalFence = _fence!.CompletedValue;
    }

    /// <summary>Captures the exact device and actual terminal evidence for the separate failure gate.</summary>
    /// <returns>Owned diagnostic fields containing native values.</returns>
    private JsonObject RemovalState() => new()
    {
        ["device"] = Identity, ["reason"] = NativeRemovedReason,
        ["fence"] = NativeRemovalFence, ["calls"] = RemovalCallCount,
        ["terminal"] = IsRemovalProven
    };

    /// <summary>Creates one supported hardware device and registers each allocation before the next fallible operation.</summary>
    internal void Initialize()
    {
        VerifyAccess();
        if (_initialized || _stopping) throw new InvalidOperationException("Device initialization is one-shot.");
        Factory = Vortice.DXGI.DXGI.CreateDXGIFactory2<IDXGIFactory4>(false);
        _resources.Add(Factory, "DXGI factory", 3);
        for (uint index = 0; Factory.EnumAdapters1(index, out var adapter).Success && adapter is not null; index++)
        {
            using (adapter)
            {
                var description = adapter.Description1;
                if ((description.Flags & AdapterFlags.Software) != 0) continue;
                var result = D3D12.D3D12CreateDevice(adapter, FeatureLevel.Level_11_0, out ID3D12Device? device);
                if (result.Failure || device is null) { device?.Dispose(); continue; }
                Device = device;
                _resources.Add(Device, "D3D12 device", 2);
                Adapter = description.Description;
                break;
            }
        }
        if (Device is null) throw new InvalidOperationException("The native fixture requires an actual hardware D3D12 adapter.");
        Queue = Device.CreateCommandQueue<ID3D12CommandQueue>(new CommandQueueDescription(CommandListType.Direct));
        _resources.Add(Queue, "direct queue", 1);
        _fence = Device.CreateFence<ID3D12Fence>();
        _resources.Add(_fence, "direct fence", 1);
        _allocator = Device.CreateCommandAllocator<ID3D12CommandAllocator>(CommandListType.Direct);
        _resources.Add(_allocator, "command allocator");
        _commands = Device.CreateCommandList<ID3D12GraphicsCommandList>(0, CommandListType.Direct, _allocator);
        _resources.Add(_commands, "command list");
        _commands.Close();
        _initialized = true;
        _trace.Write("device-created", new JsonObject { ["device"] = Identity, ["adapter"] = Adapter, ["software"] = false });
    }

    /// <summary>Records actual GPU clear commands, submits them and presents the exact current swap chain.</summary>
    /// <param name="surface">Current exclusively owned presentation surface.</param>
    /// <param name="color">Distinct host background.</param>
    /// <param name="number">Host frame number used to move a visible marker without any game animation policy.</param>
    internal void Present(NativeViewportProbeSurface surface, Color4 color, long number)
    {
        VerifyAccess();
        if (!IsInitialized) throw new InvalidOperationException("The native device is not usable.");
        WaitForCompletion();
        _allocator!.Reset();
        _commands!.Reset(_allocator);
        var (buffer, target) = surface.CurrentTarget();
        _commands.ResourceBarrierTransition(buffer, ResourceStates.Present, ResourceStates.RenderTarget);
        _commands.ClearRenderTargetView(target, color);
        var width = checked((int)surface.PixelWidth);
        var height = checked((int)surface.PixelHeight);
        var markerWidth = Math.Max(1, width / 5);
        var left = (int)(number % Math.Max(1, width - markerWidth));
        _marker[0] = new Vortice.RawRect(left, height / 4, left + markerWidth, Math.Max(height / 4 + 1, height / 2));
        _commands.ClearRenderTargetView(target, new Color4(1f, 0.85f, 0.2f, 1f), 1, _marker);
        _commands.ResourceBarrierTransition(buffer, ResourceStates.RenderTarget, ResourceStates.Present);
        _commands.Close();
        _submitted = true;
        Queue.ExecuteCommandList(_commands);
        surface.Present();
    }

    /// <summary>Returns retirement proof only from a completed native fence or an observed device removal.</summary>
    /// <param name="failure">Actual native wait error, including a wait followed by observed device removal.</param>
    /// <returns>Drained, actually terminal, or explicitly uncertain ownership.</returns>
    internal NativeViewportRetirement EstablishRetirement(out Exception? failure)
    {
        VerifyAccess();
        try
        {
            if (_removalRequested)
            {
                ObserveRemoval();
                if (IsRemovalProven)
                {
                    failure = null;
                    _trace.Write("device-terminal-retirement", RemovalState());
                    return NativeViewportRetirement.DeviceTerminal;
                }
            }
            WaitForCompletion();
            failure = null;
            _trace.Write("retirement-proven", new JsonObject
            {
                ["device"] = Identity, ["target"] = LastSignaledFence,
                ["completed"] = LastCompletedFence, ["submitted"] = _submitted
            });
            return NativeViewportRetirement.Drained;
        }
        catch (Exception exception)
        {
            failure = exception;
            try { if (Device is not null && Device.DeviceRemovedReason.Failure) return NativeViewportRetirement.DeviceTerminal; }
            catch (Exception readFailure) { failure = new AggregateException(exception, readFailure); }
            return NativeViewportRetirement.Uncertain;
        }
    }

    /// <summary>Performs a bounded, non-pumping native fence wait with explicit completion-value verification.</summary>
    private void WaitForCompletion()
    {
        if (!_submitted) return;
        var target = _nextFence++;
        Queue.Signal(_fence!, target).CheckError();
        LastSignaledFence = target;
        if (_fence!.CompletedValue < target)
        {
            var handle = _fenceEvent.SafeWaitHandle;
            var retained = false;
            try
            {
                handle.DangerousAddRef(ref retained);
                var raw = handle.DangerousGetHandle();
                _fence.SetEventOnCompletion(target, raw).CheckError();
                var result = WaitForSingleObject(raw, 5000);
                if (result != 0) throw new InvalidOperationException($"Native fixture fence wait failed: 0x{result:X8}.");
            }
            finally { if (retained) handle.DangerousRelease(); }
        }
        var completed = _fence.CompletedValue;
        if (completed == ulong.MaxValue || completed < target)
            throw new InvalidOperationException("Native fixture fence completion is not proven.");
        LastCompletedFence = completed;
        _submitted = false;
        if (target <= 3 || target % 30 == 0)
            _trace.Write("fence-completed", new JsonObject
            { ["device"] = Identity, ["target"] = target, ["completed"] = completed });
    }

    /// <summary>Retains all native objects if GPU retirement is uncertain, then releases recorder prerequisites by stage.</summary>
    public void Dispose()
    {
        VerifyAccess();
        _stopping = true;
        if (!_retirementProven)
        {
            if (EstablishRetirement(out var failure) == NativeViewportRetirement.Uncertain)
                throw new InvalidOperationException("Native fixture device retirement remains uncertain.", failure);
            _retirementProven = true;
        }
        _resources.Dispose();
    }

    /// <summary>Rejects access outside the single UI thread shared by these fixture hosts.</summary>
    private void VerifyAccess()
    {
        if (Environment.CurrentManagedThreadId != _threadId)
            throw new InvalidOperationException("Native fixture graphics must remain on its owning UI thread.");
    }

    /// <summary>Calls the non-pumping Win32 wait used by the donor's native render loop.</summary>
    /// <param name="handle">Event handle retained by DangerousAddRef for the complete call.</param>
    /// <param name="milliseconds">Bounded wait duration.</param>
    /// <returns>The actual Win32 wait result.</returns>
    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern uint WaitForSingleObject(IntPtr handle, uint milliseconds);

}
