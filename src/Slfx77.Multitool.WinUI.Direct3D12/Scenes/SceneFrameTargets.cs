using System.Diagnostics.CodeAnalysis;
using Slfx77.Multitool.Core.Lifetime;
using Vortice.Direct3D12;
using Vortice.DXGI;

namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>Owns matching scene depth and optional multisample color targets in one immutable color domain.</summary>
/// <remarks>
///     Register this owner before Prepare. It creates no second swap chain or presentation loop.
///     The native owner retains the borrowed target through rendering and establishes GPU retirement
///     before disposing these resources. Scene geometry and texture budgets remain separate.
/// </remarks>
/// <param name="device">Borrowed device on its owning UI thread.</param>
/// <param name="sampleCount">One or four samples, already admitted for the color/depth formats by the device owner.</param>
/// <param name="colorDomain">The exact color RTV and resolve interpretation, fixed for this owner's lifetime.</param>
/// <param name="depthFormat">Exact depth storage shared by the bound view and pipeline.</param>
/// <param name="displayBlends">Retains paired immutable typed views for stock display blending.</param>
internal sealed class SceneFrameTargets(
    Direct3D12Device device,
    uint sampleCount = 1,
    NativeSceneColorDomain colorDomain = NativeSceneColorDomain.LinearLightSrgb,
    NativeSceneDepthFormat depthFormat = NativeSceneDepthFormat.D32Float,
    bool displayBlends = false) : IDisposable
{
    private readonly Format _colorFormat = NativeSceneColorPolicy.TargetFormat(colorDomain);
    private readonly Format _depthFormat = NativeSceneDepthPolicy.TargetFormat(depthFormat);
    private readonly RetiredResourceDisposal _descriptors = new();
    private readonly ID3D12Resource?[] _viewSources = new ID3D12Resource?[Direct3D12Device.FrameSlotCount];
    private readonly int _viewsPerTarget = displayBlends ? 2 : 1;
    private ID3D12Resource? _borrowedColor;

    [SuppressMessage("Usage", "CA2213", Justification =
        "ResizeTargets registers the owned multisample color in _targetCleanup immediately after creation. Replacement drains prior GPU work; Dispose drains the retained collection only after caller-proven retirement and preserves failed releases for retry.")]
    private ID3D12Resource? _color;

    private int _colorView;
    private uint _colorViewIncrement;

    [SuppressMessage("Usage", "CA2213", Justification =
        "ResizeTargets registers the depth resource in _targetCleanup immediately after creation. Replacement drains prior GPU work; Dispose drains the retained collection only after caller-proven retirement and preserves failed releases for retry.")]
    private ID3D12Resource? _depth;

    [SuppressMessage("Usage", "CA2213", Justification =
        "InitializeDescriptors registers the depth descriptor heap in _descriptors before later native work. Dispose drains that collection after target retirement; failed descriptor releases remain owned for retry.")]
    private ID3D12DescriptorHeap? _depthTargets;

    private bool _descriptorInitializationAttempted;
    private bool _descriptorsReady;
    private bool _ready;

    [SuppressMessage("Usage", "CA2213", Justification =
        "InitializeDescriptors registers the color descriptor heap in _descriptors before later native work. Dispose drains that collection after target retirement; failed descriptor releases remain owned for retry.")]
    private ID3D12DescriptorHeap? _renderTargets;

    [SuppressMessage("Usage", "CA2213", Justification =
        "ResizeTargets registers the resolve resource in _targetCleanup immediately after creation. Replacement drains prior GPU work; Dispose drains the retained collection only after caller-proven retirement and preserves failed releases for retry.")]
    private ID3D12Resource? _resolved;

    private bool _stopping;
    private RetiredResourceDisposal _targetCleanup = new();
    private bool _targetsReady;

    /// <summary>Gets the last successfully prepared physical width.</summary>
    internal uint Width { get; private set; }

    /// <summary>Gets the last successfully prepared physical height.</summary>
    internal uint Height { get; private set; }

    /// <summary>Gets the current renderable color resource with its original sample count, before resolve.</summary>
    /// <remarks>Borrowed only through the enclosing renderer's GPU retirement; its baseline state is RenderTarget.</remarks>
    internal ID3D12Resource ColorResource
    {
        get
        {
            VerifyReady();
            return _color ?? _borrowedColor!;
        }
    }

    /// <summary>Gets the adapter-reported depth allocation, including its native alignment.</summary>
    internal ulong DepthAllocationBytes { get; private set; }

    /// <summary>Gets both aligned owned color allocations, or zero when rendering directly into the borrowed target.</summary>
    internal ulong ColorAllocationBytes { get; private set; }

    /// <summary>Gets the admitted sample count shared by the scene color and depth targets.</summary>
    internal uint SampleCount { get; } = sampleCount is 1 or 4
        ? sampleCount
        : throw new ArgumentOutOfRangeException(nameof(sampleCount), "Scene targets support one or four samples.");

    /// <summary>Gets the active color-target descriptor with the owner's explicit color arithmetic.</summary>
    internal CpuDescriptorHandle ColorTarget
    {
        get
        {
            VerifyReady();
            return new CpuDescriptorHandle(_renderTargets!.GetCPUDescriptorHandleForHeapStart(), _colorView,
                _colorViewIncrement);
        }
    }

    /// <summary>Gets the paired UNORM view without changing or overwriting an in-flight descriptor.</summary>
    internal CpuDescriptorHandle DisplayBlendColorTarget
    {
        get
        {
            VerifyReady();
            if (!displayBlends)
            {
                throw new InvalidOperationException("This target has no display-blend view.");
            }

            return new CpuDescriptorHandle(_renderTargets!.GetCPUDescriptorHandleForHeapStart(), _colorView + 1,
                _colorViewIncrement);
        }
    }

    /// <summary>Gets the native depth descriptor matching the current physical dimensions.</summary>
    internal CpuDescriptorHandle DepthTarget
    {
        get
        {
            VerifyReady();
            return _depthTargets!.GetCPUDescriptorHandleForHeapStart();
        }
    }

    /// <summary>Releases already-retired targets and retains any failed cleanup for a later retry.</summary>
    /// <exception cref="AggregateException">A release failed; its owner remains reachable.</exception>
    public void Dispose()
    {
        device.VerifyAccess();
        _stopping = true;
        _ready = false;
        _targetsReady = false;
        _targetCleanup.Dispose();
        _depth = null;
        _color = null;
        _resolved = null;
        _borrowedColor = null;
        Array.Clear(_viewSources);
        _descriptors.Dispose();
        DepthAllocationBytes = 0;
        ColorAllocationBytes = 0;
    }

    /// <summary>Prepares matching depth/color resources and the current color-buffer view between native recordings.</summary>
    /// <param name="surface">Borrowed live color target whose owner retains it through this device's queue retirement.</param>
    /// <param name="maximumDepthBytes">Maximum aligned depth-resource bytes; descriptor/driver overhead is separate.</param>
    /// <param name="maximumColorBytes">
    ///     Maximum combined aligned multisample and resolved color bytes; borrowed target bytes
    ///     are separate.
    /// </param>
    /// <exception cref="ArgumentException">The surface belongs to a different graphics device.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The depth or owned color allocations exceed their configured budgets.</exception>
    /// <exception cref="InvalidOperationException">Descriptor initialization failed or GPU update admission is unavailable.</exception>
    /// <exception cref="ObjectDisposedException">Retirement has begun.</exception>
    internal void Prepare(IDirect3D12RenderTarget surface, ulong maximumDepthBytes,
        ulong maximumColorBytes = 320ul * 1024 * 1024)
    {
        device.VerifyAccess();
        ObjectDisposedException.ThrowIf(_stopping, this);
        _ready = false;
        ArgumentNullException.ThrowIfNull(surface);
        if (!ReferenceEquals(surface.Device, device))
        {
            throw new ArgumentException("The scene surface belongs to a different device.", nameof(surface));
        }

        device.VerifyResourceUpdateAccess();
        if (!_descriptorsReady)
        {
            InitializeDescriptors();
        }

        if (!_targetsReady || surface.PixelWidth != Width || surface.PixelHeight != Height)
        {
            device.PrepareResourceUpdates();
            ResizeTargets(surface.PixelWidth, surface.PixelHeight, maximumDepthBytes, maximumColorBytes);
        }
        else
        {
            if (DepthAllocationBytes > maximumDepthBytes)
            {
                throw new ArgumentOutOfRangeException(nameof(maximumDepthBytes),
                    "The current depth target exceeds the supplied budget.");
            }

            if (ColorAllocationBytes > maximumColorBytes)
            {
                throw new ArgumentOutOfRangeException(nameof(maximumColorBytes),
                    "The current color targets exceed the supplied budget.");
            }
        }

        var (buffer, _) = surface.CurrentTarget();
        PrepareColorView(_color ?? buffer);
        _borrowedColor = buffer;
        _ready = true;
    }

    /// <summary>Retains immutable color views for the two usual targets without draining ordered GPU writes.</summary>
    /// <param name="color">Current owned multisample color or borrowed single-sample target.</param>
    /// <remarks>A third distinct target retires prior uses before replacing either descriptor.</remarks>
    private void PrepareColorView(ID3D12Resource color)
    {
        var available = -1;
        for (var index = 0; index < _viewSources.Length; index++)
        {
            if (ReferenceEquals(_viewSources[index], color))
            {
                _colorView = index * _viewsPerTarget;
                return;
            }

            if (_viewSources[index] is null && available < 0)
            {
                available = index;
            }
        }

        if (available < 0)
        {
            device.PrepareResourceUpdates();
            Array.Clear(_viewSources);
            available = 0;
        }

        var view = new RenderTargetViewDescription
        {
            Format = _colorFormat,
            ViewDimension = SampleCount > 1
                ? RenderTargetViewDimension.Texture2DMultisampled
                : RenderTargetViewDimension.Texture2D,
            Texture2D = new Texture2DRenderTargetView { MipSlice = 0, PlaneSlice = 0 }
        };
        var first = available * _viewsPerTarget;
        device.Device.CreateRenderTargetView(color, view,
            new CpuDescriptorHandle(_renderTargets!.GetCPUDescriptorHandleForHeapStart(), first, _colorViewIncrement));
        if (displayBlends)
        {
            view.Format = Format.B8G8R8A8_UNorm;
            device.Device.CreateRenderTargetView(color, view,
                new CpuDescriptorHandle(_renderTargets.GetCPUDescriptorHandleForHeapStart(), first + 1,
                    _colorViewIncrement));
        }

        _viewSources[available] = color;
        _colorView = first;
    }

    /// <summary>Resolves scene coverage in the declared arithmetic domain without another output encoding step.</summary>
    /// <param name="commands">This device's active recorder; no new command list or submission is created.</param>
    /// <param name="destination">The exact borrowed target from the last preparation, currently in RenderTarget state.</param>
    /// <remarks>
    ///     Single-sample rendering requires no commands. Multisample rendering resolves between typeless BGRA
    ///     resources using the declared sRGB or display-UNORM interpretation, then copies their encoded bytes to the borrowed
    ///     target.
    ///     Color and destination return to RenderTarget; the resolve intermediate returns to ResolveDest. The caller
    ///     restores render-target bindings before any further draws. A failed recording must not be replayed.
    /// </remarks>
    /// <exception cref="ArgumentException">The destination is not the prepared borrowed target.</exception>
    /// <exception cref="InvalidOperationException">The targets or recorder are unavailable.</exception>
    /// <exception cref="ObjectDisposedException">Retirement has begun.</exception>
    internal void ResolveTo(ID3D12GraphicsCommandList commands, ID3D12Resource destination)
    {
        VerifyReady();
        device.VerifyRecording(commands);
        ArgumentNullException.ThrowIfNull(destination);
        if (!ReferenceEquals(destination, _borrowedColor))
        {
            throw new ArgumentException("The resolve destination is not the prepared scene target.",
                nameof(destination));
        }

        if (SampleCount == 1)
        {
            return;
        }

        commands.UnsetRenderTargets();
        commands.ResourceBarrierTransition(_color!, ResourceStates.RenderTarget, ResourceStates.ResolveSource);
        commands.ResolveSubresource(_resolved!, 0, _color!, 0, _colorFormat);
        commands.ResourceBarrierTransition(_color!, ResourceStates.ResolveSource, ResourceStates.RenderTarget);
        commands.ResourceBarrierTransition(_resolved!, ResourceStates.ResolveDest, ResourceStates.CopySource);
        commands.ResourceBarrierTransition(destination, ResourceStates.RenderTarget, ResourceStates.CopyDest);
        commands.CopyTextureRegion(new TextureCopyLocation(destination), 0, 0, 0, new TextureCopyLocation(_resolved!));
        commands.ResourceBarrierTransition(destination, ResourceStates.CopyDest, ResourceStates.RenderTarget);
        commands.ResourceBarrierTransition(_resolved!, ResourceStates.CopySource, ResourceStates.ResolveDest);
    }

    /// <summary>Publishes both descriptor owners before the next fallible native operation.</summary>
    /// <exception cref="InvalidOperationException">A prior descriptor initialization attempt did not complete.</exception>
    private void InitializeDescriptors()
    {
        if (_descriptorInitializationAttempted)
        {
            throw new InvalidOperationException("Scene target descriptor initialization is one-shot.");
        }

        _descriptorInitializationAttempted = true;
        _renderTargets = device.Device.CreateDescriptorHeap<ID3D12DescriptorHeap>(new DescriptorHeapDescription
        {
            Type = DescriptorHeapType.RenderTargetView,
            DescriptorCount = checked((uint)(Direct3D12Device.FrameSlotCount * _viewsPerTarget))
        });
        _descriptors.Add(_renderTargets, "scene color descriptor");
        _colorViewIncrement = device.Device.GetDescriptorHandleIncrementSize(DescriptorHeapType.RenderTargetView);
        _depthTargets = device.Device.CreateDescriptorHeap<ID3D12DescriptorHeap>(new DescriptorHeapDescription
            { Type = DescriptorHeapType.DepthStencilView, DescriptorCount = 1 });
        _descriptors.Add(_depthTargets, "scene depth descriptor");
        _descriptorsReady = true;
    }

    /// <summary>Admits every replacement allocation before releasing already-drained targets or allocating new ones.</summary>
    /// <param name="width">Positive physical width from the admitted surface.</param>
    /// <param name="height">Positive physical height from the admitted surface.</param>
    /// <param name="maximumDepthBytes">Complete aligned depth allocation limit.</param>
    /// <param name="maximumColorBytes">Combined aligned multisample and resolved color allocation limit.</param>
    /// <exception cref="ArgumentOutOfRangeException">Dimensions are zero or the allocation exceeds its budget.</exception>
    /// <exception cref="InvalidOperationException">The adapter rejects a target description.</exception>
    private void ResizeTargets(uint width, uint height, ulong maximumDepthBytes, ulong maximumColorBytes)
    {
        ArgumentOutOfRangeException.ThrowIfZero(width);
        ArgumentOutOfRangeException.ThrowIfZero(height);
        var depthDescription = ResourceDescription.Texture2D(_depthFormat, width, height,
            1, 1, SampleCount, 0, ResourceFlags.AllowDepthStencil);
        var depthAllocation = AllocationBytes(depthDescription);
        if (depthAllocation > maximumDepthBytes)
        {
            throw new ArgumentOutOfRangeException(nameof(maximumDepthBytes),
                "The scene depth target exceeds its allocation budget.");
        }

        var colorDescription = ResourceDescription.Texture2D(Format.B8G8R8A8_Typeless, width, height,
            1, 1, SampleCount, 0, ResourceFlags.AllowRenderTarget);
        var resolveDescription = ResourceDescription.Texture2D(Format.B8G8R8A8_Typeless, width, height, 1, 1);
        var colorAllocation = SampleCount > 1 ? AllocationBytes(colorDescription) : 0;
        var resolveAllocation = SampleCount > 1 ? AllocationBytes(resolveDescription) : 0;
        var totalColorAllocation = checked(colorAllocation + resolveAllocation);
        if (totalColorAllocation > maximumColorBytes)
        {
            throw new ArgumentOutOfRangeException(nameof(maximumColorBytes),
                "The scene color targets exceed their combined allocation budget.");
        }

        _ready = false;
        _targetsReady = false;
        _targetCleanup.Dispose();
        Array.Clear(_viewSources);
        _depth = null;
        _color = null;
        _resolved = null;
        _borrowedColor = null;
        DepthAllocationBytes = 0;
        ColorAllocationBytes = 0;
        _targetCleanup = new RetiredResourceDisposal();
        _depth = device.Device.CreateCommittedResource<ID3D12Resource>(
            HeapProperties.DefaultHeapProperties, HeapFlags.None, depthDescription, ResourceStates.DepthWrite,
            new ClearValue(_depthFormat, 1f));
        _targetCleanup.Add(_depth, "scene depth resource");
        DepthAllocationBytes = depthAllocation;
        if (SampleCount > 1)
        {
            _color = device.Device.CreateCommittedResource<ID3D12Resource>(
                HeapProperties.DefaultHeapProperties, HeapFlags.None, colorDescription, ResourceStates.RenderTarget);
            _targetCleanup.Add(_color, "scene multisample color resource");
            ColorAllocationBytes = colorAllocation;
            _resolved = device.Device.CreateCommittedResource<ID3D12Resource>(
                HeapProperties.DefaultHeapProperties, HeapFlags.None, resolveDescription, ResourceStates.ResolveDest);
            _targetCleanup.Add(_resolved, "scene resolved color resource");
            ColorAllocationBytes = totalColorAllocation;
        }

        device.Device.CreateDepthStencilView(_depth, new DepthStencilViewDescription
        {
            Format = _depthFormat,
            ViewDimension = SampleCount > 1
                ? DepthStencilViewDimension.Texture2DMultisampled
                : DepthStencilViewDimension.Texture2D,
            Texture2D = new Texture2DDepthStencilView { MipSlice = 0 }
        }, _depthTargets!.GetCPUDescriptorHandleForHeapStart());
        Width = width;
        Height = height;
        _targetsReady = true;
    }

    /// <summary>Gets the complete adapter-aligned allocation while rejecting unsupported resource descriptions.</summary>
    /// <param name="description">A prospective target; this method allocates no native resource.</param>
    /// <returns>Positive aligned bytes required for one committed resource.</returns>
    /// <exception cref="InvalidOperationException">The adapter rejects the description.</exception>
    private ulong AllocationBytes(ResourceDescription description)
    {
        var allocation = device.Device.GetResourceAllocationInfo(0, description).SizeInBytes;
        if (allocation == 0 || allocation == ulong.MaxValue)
        {
            throw new InvalidOperationException("The adapter rejected a scene target allocation.");
        }

        return allocation;
    }

    /// <summary>Rejects stale descriptors outside the owner thread or before successful target preparation.</summary>
    /// <exception cref="ObjectDisposedException">Retirement has begun.</exception>
    /// <exception cref="InvalidOperationException">The current target pair is unavailable.</exception>
    private void VerifyReady()
    {
        device.VerifyAccess();
        ObjectDisposedException.ThrowIf(_stopping, this);
        if (!_ready)
        {
            throw new InvalidOperationException("The scene frame targets are not ready.");
        }
    }
}
