using System.Buffers.Binary;
using System.Diagnostics.CodeAnalysis;
using Slfx77.Multitool.Core.Lifetime;
using Vortice.Direct3D12;
using Vortice.DXGI;
using Range = Vortice.Direct3D12.Range;

namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>Owns a fixed two-by-two integer picking target, matching depth and one bounded reusable readback.</summary>
/// <remarks>
///     Register this owner before preparation. The caller begins and ends one frame on this target using
///     the borrowed device, clears both targets before each node, and records consecutive per-node copies on that
///     same recorder. No queue or submission is owned here. The caller proves retirement before disposal, including
///     failed recordings and uncertain waits. Resource alignment, two descriptor increments and one returned result
///     array share the budget; managed object headers and opaque driver overhead are excluded.
/// </remarks>
/// <param name="device">The exact device whose lifetime encloses this target and every readback operation.</param>
/// <param name="depthFormat">Exact depth storage shared by the bound view and pipeline.</param>
internal sealed class SceneInspectionTargets(
    Direct3D12Device device,
    NativeSceneDepthFormat depthFormat = NativeSceneDepthFormat.D32Float) : IDirect3D12RenderTarget, IDisposable
{
    private const uint Edge = 2;
    private const ulong PixelBytes = 16;
    private readonly Format _depthFormat = NativeSceneDepthPolicy.TargetFormat(depthFormat);
    private readonly RetiredResourceDisposal _readbackCleanup = new();
    private readonly RetiredResourceDisposal _targetsCleanup = new();
    private int _capacitySlots;

    [SuppressMessage("Usage", "CA2213", Justification =
        "InitializeTargets registers the integer color resource in _targetsCleanup immediately after creation. Dispose drains that collection after caller-proven GPU retirement and retains failed releases for retry.")]
    private ID3D12Resource? _color;

    [SuppressMessage("Usage", "CA2213", Justification =
        "InitializeTargets registers the color descriptor heap in _targetsCleanup before creating its view. Dispose drains that collection after caller-proven GPU retirement and retains failed releases for retry.")]
    private ID3D12DescriptorHeap? _colorTargets;

    [SuppressMessage("Usage", "CA2213", Justification =
        "InitializeTargets registers the depth resource in _targetsCleanup immediately after creation. Dispose drains that collection after caller-proven GPU retirement and retains failed releases for retry.")]
    private ID3D12Resource? _depth;

    [SuppressMessage("Usage", "CA2213", Justification =
        "InitializeTargets registers the depth descriptor heap in _targetsCleanup before creating its view. Dispose drains that collection after caller-proven GPU retirement and retains failed releases for retry.")]
    private ID3D12DescriptorHeap? _depthTargets;

    private bool _faulted;
    private PlacedSubresourceFootPrint _footprint;
    private int _mappedLength;
    private bool _readAttempted;

    [SuppressMessage("Usage", "CA2213", Justification =
        "Prepare registers the readback resource in _readbackCleanup immediately after creation and drains previous GPU work before replacement. Dispose retains that collection and the field until its release succeeds.")]
    private ID3D12Resource? _readback;

    private ulong _readbackAllocationBytes;
    private bool _ready;
    private int _recordedSlots;
    private ulong _recordingFence;
    private ulong _slotStride;
    private int _slots;
    private bool _stopping;
    private bool _targetsReady;

    /// <summary>The admitted aligned native allocations, descriptor increments and requested CPU result payload.</summary>
    internal ulong AllocationBytes { get; private set; }

    /// <summary>The borrowed D32 depth descriptor, valid until this owner's retirement.</summary>
    internal CpuDescriptorHandle DepthTarget
    {
        get
        {
            VerifyReady();
            return _depthTargets!.GetCPUDescriptorHandleForHeapStart();
        }
    }

    /// <summary>The exact borrowed graphics owner used by BeginFrame and EndFrame.</summary>
    public Direct3D12Device Device => device;

    /// <summary>The fixed two-pixel physical width preserving a complete raster derivative quad.</summary>
    public uint PixelWidth => Edge;

    /// <summary>The fixed two-pixel physical height preserving a complete raster derivative quad.</summary>
    public uint PixelHeight => Edge;

    /// <summary>The color state restored by the shared device after its single submitted frame.</summary>
    public ResourceStates RestingState => ResourceStates.Common;

    /// <summary>Returns the exact fixed integer color buffer and matching RTV while preparation remains valid.</summary>
    /// <returns>Borrowed resources used by the same device's BeginFrame/EndFrame pair.</returns>
    /// <exception cref="InvalidOperationException">Preparation failed or the owner cannot be reused.</exception>
    public (ID3D12Resource Buffer, CpuDescriptorHandle Target) CurrentTarget()
    {
        VerifyReady();
        return (_color!, _colorTargets!.GetCPUDescriptorHandleForHeapStart());
    }

    /// <summary>Releases only after caller-proven GPU retirement and retains every failed release for explicit retry.</summary>
    /// <exception cref="AggregateException">A resource release failed and remains owned.</exception>
    public void Dispose()
    {
        device.VerifyAccess();
        _stopping = true;
        _ready = false;
        _readbackCleanup.Dispose();
        _readback = null;
        _targetsCleanup.Dispose();
        _color = null;
        _depth = null;
        _colorTargets = null;
        _depthTargets = null;
        AllocationBytes = 0;
    }

    /// <summary>Admits complete picking storage and resets an operation only after all preceding GPU work drains.</summary>
    /// <param name="slots">Positive number of node copies to record consecutively on the next frame.</param>
    /// <param name="maximumBytes">Combined allocation and result-array ceiling, including retained readback capacity.</param>
    /// <exception cref="ArgumentOutOfRangeException">The slot count, budget or native allocation exceeds its supported bounds.</exception>
    /// <exception cref="InvalidOperationException">The adapter, frame state or previous native failure prevents reuse.</exception>
    /// <exception cref="ObjectDisposedException">Retirement has begun.</exception>
    /// <exception cref="OverflowException">Native footprint or managed result arithmetic is unrepresentable.</exception>
    /// <remarks>
    ///     Growing or shrinking readback releases the drained previous buffer before allocating its replacement.
    ///     Successful reuse creates no additional cleanup registrations; failed owners remain retained for retirement.
    /// </remarks>
    internal unsafe void Prepare(int slots, ulong maximumBytes)
    {
        device.VerifyAccess();
        ObjectDisposedException.ThrowIf(_stopping, this);
        if (_faulted)
        {
            throw new InvalidOperationException("Failed inspection storage must retire before replacement.");
        }

        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(slots);
        ArgumentOutOfRangeException.ThrowIfZero(maximumBytes);
        try
        {
            device.PrepareResourceUpdates();
        }
        catch
        {
            _faulted = true;
            throw;
        }

        _ready = false;

        var colorDescription = ResourceDescription.Texture2D(Format.R32G32B32A32_UInt, Edge, Edge,
            1, 1, 1, 0, ResourceFlags.AllowRenderTarget);
        var depthDescription = ResourceDescription.Texture2D(_depthFormat, Edge, Edge,
            1, 1, 1, 0, ResourceFlags.AllowDepthStencil);
        var rtvBytes = device.Device.GetDescriptorHandleIncrementSize(DescriptorHeapType.RenderTargetView);
        var dsvBytes = device.Device.GetDescriptorHandleIncrementSize(DescriptorHeapType.DepthStencilView);
        if (rtvBytes == 0 || dsvBytes == 0)
        {
            throw new InvalidOperationException("The adapter rejected inspection target descriptors.");
        }

        var fixedBytes =
            checked(AllocationSize(colorDescription) + AllocationSize(depthDescription) + rtvBytes + dsvBytes);
        PlacedSubresourceFootPrint footprint = default;
        uint rows = 0;
        ulong rowBytes = 0;
        device.Device.GetCopyableFootprints(colorDescription, 0, 1, 0, &footprint, &rows, &rowBytes,
            out var footprintBytes);
        if (rows != Edge || rowBytes != Edge * PixelBytes || footprint.Offset != 0 ||
            footprint.Footprint.Width != Edge || footprint.Footprint.Height != Edge || footprint.Footprint.Depth != 1 ||
            footprint.Footprint.Format != Format.R32G32B32A32_UInt || footprint.Footprint.RowPitch < rowBytes ||
            footprint.Footprint.RowPitch % 256 != 0 || footprintBytes == 0 || footprintBytes > int.MaxValue ||
            checked((rows - 1UL) * footprint.Footprint.RowPitch + rowBytes) > footprintBytes)
        {
            throw new InvalidOperationException("The adapter returned an invalid inspection copy footprint.");
        }

        var slotStride = checked((footprintBytes + 511UL) & ~511UL);
        var logicalBytes = checked(slotStride * (ulong)slots);
        var resultBytes = checked((ulong)slots * SceneInspectionPixel.ByteLength);
        if (logicalBytes > int.MaxValue || resultBytes > int.MaxValue)
        {
            throw new ArgumentOutOfRangeException(nameof(slots), "Inspection storage exceeds its managed span domain.");
        }

        var readbackDescription = ResourceDescription.Buffer(logicalBytes);
        var requestedAllocation = AllocationSize(readbackDescription);
        if (requestedAllocation < logicalBytes)
        {
            throw new InvalidOperationException("The adapter returned a short inspection readback allocation.");
        }

        var reuse = _readback is not null && _capacitySlots >= slots && _slotStride == slotStride &&
                    checked(fixedBytes + _readbackAllocationBytes + resultBytes) <= maximumBytes;
        var total = checked(fixedBytes + (reuse ? _readbackAllocationBytes : requestedAllocation) + resultBytes);
        if (total > maximumBytes)
        {
            throw new ArgumentOutOfRangeException(nameof(maximumBytes),
                "Inspection targets, readback and results exceed their allocation budget.");
        }

        try
        {
            if (!_targetsReady)
            {
                InitializeTargets(colorDescription, depthDescription);
            }

            if (!reuse)
            {
                _readbackCleanup.Dispose();
                _readback = null;
                _readbackAllocationBytes = 0;
                _capacitySlots = 0;
                _mappedLength = 0;
                _readback = device.Device.CreateCommittedResource<ID3D12Resource>(HeapProperties.ReadbackHeapProperties,
                    HeapFlags.None, readbackDescription, ResourceStates.CopyDest);
                _readbackCleanup.Add(_readback, "inspection target readback");
                _readbackAllocationBytes = requestedAllocation;
                _capacitySlots = slots;
                _mappedLength = checked((int)logicalBytes);
            }

            _footprint = footprint;
            _slotStride = slotStride;
            _slots = slots;
            _recordedSlots = 0;
            _recordingFence = 0;
            _readAttempted = false;
            AllocationBytes = total;
            _ready = true;
        }
        catch
        {
            _faulted = true;
            throw;
        }
    }

    /// <summary>Copies the whole derivative quad into the next aligned node slot and restores RenderTarget state.</summary>
    /// <param name="commands">The shared recorder returned by BeginFrame for this exact target.</param>
    /// <param name="slot">The next consecutive slot, starting with zero and ending before the prepared count.</param>
    /// <exception cref="ArgumentOutOfRangeException">The slot lies outside the prepared storage.</exception>
    /// <exception cref="InvalidOperationException">The recorder, slot order, frame fence or resource state is invalid.</exception>
    /// <remarks>All copies belong to one BeginFrame/EndFrame pair. A failed native call disables reuse until retirement.</remarks>
    internal void Record(ID3D12GraphicsCommandList commands, int slot)
    {
        VerifyReady();
        device.VerifyRecording(commands);
        if ((uint)slot >= (uint)_slots)
        {
            throw new ArgumentOutOfRangeException(nameof(slot));
        }

        if (slot != _recordedSlots || _readAttempted)
        {
            throw new InvalidOperationException(
                "Inspection copies must record each prepared slot once in consecutive order.");
        }

        if (slot == 0)
        {
            _recordingFence = device.LastSignaledFence;
        }
        else if (device.LastSignaledFence != _recordingFence)
        {
            throw new InvalidOperationException("Inspection slots must share one native frame recording.");
        }

        try
        {
            var destination = _footprint;
            destination.Offset = checked(destination.Offset + (ulong)slot * _slotStride);
            commands.ResourceBarrierTransition(_color!, ResourceStates.RenderTarget, ResourceStates.CopySource);
            commands.CopyTextureRegion(new TextureCopyLocation(_readback!, destination), 0, 0, 0,
                new TextureCopyLocation(_color!));
            commands.ResourceBarrierTransition(_color!, ResourceStates.CopySource, ResourceStates.RenderTarget);
            _recordedSlots++;
        }
        catch
        {
            _faulted = true;
            throw;
        }
    }

    /// <summary>Proves fresh healthy GPU completion and reads the requested parity pixel from every node slot.</summary>
    /// <param name="pixelX">Horizontal parity within the preserved derivative quad: zero or one.</param>
    /// <param name="pixelY">Vertical parity within the preserved derivative quad: zero or one.</param>
    /// <param name="cancellationToken">Cancellation observed after mandatory drain and between result copies.</param>
    /// <returns>One owned array in slot order, containing coherent raw identities and finite depth or clear sentinels.</returns>
    /// <exception cref="ArgumentOutOfRangeException">A parity coordinate is outside the two-by-two target.</exception>
    /// <exception cref="InvalidOperationException">The operation lacks every copy or a fresh healthy completed fence.</exception>
    /// <exception cref="InvalidDataException">A copied pixel has inconsistent IDs, reserved bits or invalid depth.</exception>
    /// <exception cref="OperationCanceledException">The caller canceled after the submitted work drained.</exception>
    internal SceneInspectionPixel[] Read(int pixelX, int pixelY, CancellationToken cancellationToken)
    {
        VerifyReady();
        if ((uint)pixelX >= Edge)
        {
            throw new ArgumentOutOfRangeException(nameof(pixelX));
        }

        if ((uint)pixelY >= Edge)
        {
            throw new ArgumentOutOfRangeException(nameof(pixelY));
        }

        if (_recordedSlots != _slots || _readAttempted)
        {
            throw new InvalidOperationException(
                "Inspection readback requires every prepared copy and one read attempt.");
        }

        try
        {
            device.PrepareResourceUpdates();
            if (device.LastSignaledFence <= _recordingFence || device.LastCompletedFence < device.LastSignaledFence ||
                device.LastCompletedFence == ulong.MaxValue || device.Device.DeviceRemovedReason.Failure)
            {
                throw new InvalidOperationException("Inspection copies lack a fresh healthy completed GPU fence.");
            }
        }
        catch
        {
            _faulted = true;
            throw;
        }

        _readAttempted = true;
        cancellationToken.ThrowIfCancellationRequested();
        var pixels = new SceneInspectionPixel[_slots];
        try
        {
            var mapped = _readback!.Map<byte>(0, _mappedLength);
            try
            {
                for (var slot = 0; slot < _slots; slot++)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    var offset = checked((int)(_footprint.Offset + (ulong)slot * _slotStride +
                                               (ulong)pixelY * _footprint.Footprint.RowPitch +
                                               (ulong)pixelX * PixelBytes));
                    var value = mapped.Slice(offset, (int)PixelBytes);
                    pixels[slot] = SceneInspectionPixel.DecodeDepthPair(BinaryPrimitives.ReadUInt32LittleEndian(value),
                        BinaryPrimitives.ReadUInt32LittleEndian(value[4..]),
                        BinaryPrimitives.ReadUInt32LittleEndian(value[8..]),
                        BinaryPrimitives.ReadUInt32LittleEndian(value[12..]));
                }

                cancellationToken.ThrowIfCancellationRequested();
                return pixels;
            }
            finally
            {
                _readback.Unmap(0, new Range(0, 0));
            }
        }
        catch (Exception failure) when (failure is not OperationCanceledException)
        {
            _faulted = true;
            throw;
        }
    }

    /// <summary>Registers fixed color, depth and descriptors before any later native initialization can fail.</summary>
    /// <param name="colorDescription">The preflighted integer render target description.</param>
    /// <param name="depthDescription">The preflighted matching D32 depth description.</param>
    private void InitializeTargets(ResourceDescription colorDescription, ResourceDescription depthDescription)
    {
        _color = device.Device.CreateCommittedResource<ID3D12Resource>(HeapProperties.DefaultHeapProperties,
            HeapFlags.None, colorDescription, RestingState);
        _targetsCleanup.Add(_color, "inspection integer color target");
        _depth = device.Device.CreateCommittedResource<ID3D12Resource>(HeapProperties.DefaultHeapProperties,
            HeapFlags.None, depthDescription, ResourceStates.DepthWrite, new ClearValue(_depthFormat, 1f));
        _targetsCleanup.Add(_depth, "inspection depth target");
        _colorTargets = device.Device.CreateDescriptorHeap<ID3D12DescriptorHeap>(new DescriptorHeapDescription
            { Type = DescriptorHeapType.RenderTargetView, DescriptorCount = 1 });
        _targetsCleanup.Add(_colorTargets, "inspection color descriptor");
        _depthTargets = device.Device.CreateDescriptorHeap<ID3D12DescriptorHeap>(new DescriptorHeapDescription
            { Type = DescriptorHeapType.DepthStencilView, DescriptorCount = 1 });
        _targetsCleanup.Add(_depthTargets, "inspection depth descriptor");
        device.Device.CreateRenderTargetView(_color, null, _colorTargets.GetCPUDescriptorHandleForHeapStart());
        device.Device.CreateDepthStencilView(_depth, new DepthStencilViewDescription
        {
            Format = _depthFormat, ViewDimension = DepthStencilViewDimension.Texture2D,
            Texture2D = new Texture2DDepthStencilView { MipSlice = 0 }
        }, _depthTargets.GetCPUDescriptorHandleForHeapStart());
        _targetsReady = true;
    }

    /// <summary>Checks that the adapter accepts a finite aligned allocation before any resource is created.</summary>
    /// <param name="description">The exact color, depth or readback description to allocate.</param>
    /// <returns>Actual committed allocation bytes including native alignment padding.</returns>
    /// <exception cref="InvalidOperationException">The adapter rejected or misreported the allocation.</exception>
    private ulong AllocationSize(ResourceDescription description)
    {
        var allocation = device.Device.GetResourceAllocationInfo(0, description);
        if (allocation.SizeInBytes is 0 or ulong.MaxValue || allocation.Alignment == 0 ||
            allocation.SizeInBytes % allocation.Alignment != 0)
        {
            throw new InvalidOperationException("The adapter rejected inspection storage allocation.");
        }

        return allocation.SizeInBytes;
    }

    /// <summary>Rejects stale descriptors, failed owners and foreign-thread access before borrowing native resources.</summary>
    /// <exception cref="ObjectDisposedException">The owner is retiring.</exception>
    /// <exception cref="InvalidOperationException">The device or prepared operation is unavailable.</exception>
    private void VerifyReady()
    {
        device.VerifyAccess();
        ObjectDisposedException.ThrowIf(_stopping, this);
        if (!_ready || _faulted || !device.IsInitialized)
        {
            throw new InvalidOperationException("Inspection storage is not prepared for use.");
        }
    }
}
