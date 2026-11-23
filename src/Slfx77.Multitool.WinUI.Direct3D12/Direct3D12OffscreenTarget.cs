using Slfx77.Multitool.Core.Lifetime;
using Slfx77.Multitool.WinUI.Direct3D12.Scenes;
using Vortice.Direct3D12;
using Vortice.DXGI;

namespace Slfx77.Multitool.WinUI.Direct3D12;

/// <summary>Owns one bounded fixed-size BGRA8 render target in an explicit color domain, without a window or swap chain.</summary>
/// <remarks>
///     The caller registers this owner before initialization and proves queue retirement before
///     disposal. SceneFrameTargets continues to own depth. Ordinary captures use the admitted typed
///     format; display-blend captures use typeless backing with explicit sRGB and UNORM views. A plain
///     UNORM texture does not guarantee the swap-chain-only sRGB cast. Failed COM releases remain reachable for retry.
/// </remarks>
/// <param name="device">Borrowed graphics owner retained through all target users and cleanup.</param>
internal sealed class Direct3D12OffscreenTarget(Direct3D12Device device) : IDirect3D12RenderTarget, IDisposable
{
    private readonly RetiredResourceDisposal _cleanup = new();
    private ID3D12Resource? _buffer;
    private bool _initializationAttempted;
    private bool _ready;
    private bool _stopping;
    private ID3D12DescriptorHeap? _targets;

    /// <summary>Aligned native color allocation plus one RTV descriptor increment, excluding opaque driver overhead.</summary>
    internal ulong AllocationBytes { get; private set; }

    /// <summary>The exact borrowed device owning this target.</summary>
    public Direct3D12Device Device => device;

    /// <summary>The successfully allocated physical width.</summary>
    public uint PixelWidth { get; private set; }

    /// <summary>The successfully allocated physical height.</summary>
    public uint PixelHeight { get; private set; }

    /// <summary>The state restored after each submitted frame, with no presentation operation.</summary>
    public ResourceStates RestingState => ResourceStates.Common;

    /// <summary>Returns this target's exact borrowed buffer and matching descriptor while the owner is ready.</summary>
    /// <returns>Stable color resource and RTV until retirement; no buffer rotation occurs.</returns>
    /// <exception cref="ObjectDisposedException">Retirement has begun.</exception>
    /// <exception cref="InvalidOperationException">The target or device is not initialized.</exception>
    public (ID3D12Resource Buffer, CpuDescriptorHandle Target) CurrentTarget()
    {
        device.VerifyAccess();
        ObjectDisposedException.ThrowIf(_stopping, this);
        if (!_ready || !device.IsInitialized || _buffer is null || _targets is null)
        {
            throw new InvalidOperationException("The offscreen render target is not ready.");
        }

        return (_buffer, _targets.GetCPUDescriptorHandleForHeapStart());
    }

    /// <summary>Releases after caller-proven queue retirement, retaining failed releases for an explicit retry.</summary>
    /// <exception cref="AggregateException">A COM release failed and remains owned.</exception>
    public void Dispose()
    {
        device.VerifyNoExternalCallback();
        _stopping = true;
        _ready = false;
        _cleanup.Dispose();
        _buffer = null;
        _targets = null;
        AllocationBytes = 0;
    }

    /// <summary>Preflights native allocation and descriptor storage before creating either owned resource.</summary>
    /// <param name="width">Positive physical width, at most the D3D12 2D texture limit.</param>
    /// <param name="height">Positive physical height, at most the D3D12 2D texture limit.</param>
    /// <param name="maximumTargetBytes">Positive limit for aligned color bytes plus the RTV descriptor increment.</param>
    /// <param name="colorDomain">The immutable scene view format; the default preserves the original sRGB resource.</param>
    /// <param name="allowDisplayBlends">Creates typeless backing for paired sRGB and UNORM views in a linear-light scene.</param>
    /// <exception cref="ArgumentOutOfRangeException">Dimensions or budget are invalid or the allocation exceeds its budget.</exception>
    /// <exception cref="InvalidOperationException">
    ///     Initialization was attempted, the device is unavailable or the adapter
    ///     rejects the allocation.
    /// </exception>
    /// <exception cref="ObjectDisposedException">Target retirement has begun.</exception>
    /// <exception cref="OverflowException">The reported native allocation size cannot be represented.</exception>
    internal void Initialize(uint width, uint height, long maximumTargetBytes,
        NativeSceneColorDomain colorDomain = NativeSceneColorDomain.LinearLightSrgb, bool allowDisplayBlends = false)
    {
        device.VerifyNoExternalCallback();
        ObjectDisposedException.ThrowIf(_stopping, this);
        if (_initializationAttempted)
        {
            throw new InvalidOperationException("Offscreen target initialization is one-shot.");
        }

        if (width is 0 or > 16384)
        {
            throw new ArgumentOutOfRangeException(nameof(width));
        }

        if (height is 0 or > 16384)
        {
            throw new ArgumentOutOfRangeException(nameof(height));
        }

        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maximumTargetBytes);
        var colorFormat = NativeSceneColorPolicy.TargetFormat(colorDomain);
        if (allowDisplayBlends && colorDomain != NativeSceneColorDomain.LinearLightSrgb)
        {
            throw new NotSupportedException("Paired display-blend views require a linear-light scene.");
        }

        device.PrepareResourceUpdates();
        _initializationAttempted = true;
        var description = ResourceDescription.Texture2D(allowDisplayBlends ? Format.B8G8R8A8_Typeless : colorFormat,
            width, height,
            1, 1, 1, 0, ResourceFlags.AllowRenderTarget);
        var allocation = device.Device.GetResourceAllocationInfo(0, description);
        var descriptorBytes = device.Device.GetDescriptorHandleIncrementSize(DescriptorHeapType.RenderTargetView);
        if (allocation.SizeInBytes == 0 || allocation.SizeInBytes == ulong.MaxValue ||
            allocation.Alignment == 0 || allocation.SizeInBytes % allocation.Alignment != 0 || descriptorBytes == 0)
        {
            throw new InvalidOperationException("The adapter rejected the offscreen target allocation.");
        }

        var total = checked(allocation.SizeInBytes + descriptorBytes);
        if (total > (ulong)maximumTargetBytes)
        {
            throw new ArgumentOutOfRangeException(nameof(maximumTargetBytes),
                "The offscreen target exceeds its allocation budget.");
        }

        _buffer = device.Device.CreateCommittedResource<ID3D12Resource>(HeapProperties.DefaultHeapProperties,
            HeapFlags.None, description, RestingState);
        _cleanup.Add(_buffer, "offscreen color target");
        _targets = device.Device.CreateDescriptorHeap<ID3D12DescriptorHeap>(new DescriptorHeapDescription
            { Type = DescriptorHeapType.RenderTargetView, DescriptorCount = 1 });
        _cleanup.Add(_targets, "offscreen render-target descriptor");
        device.Device.CreateRenderTargetView(_buffer, new RenderTargetViewDescription
        {
            Format = colorFormat,
            ViewDimension = RenderTargetViewDimension.Texture2D,
            Texture2D = new Texture2DRenderTargetView { MipSlice = 0, PlaneSlice = 0 }
        }, _targets.GetCPUDescriptorHandleForHeapStart());
        PixelWidth = width;
        PixelHeight = height;
        AllocationBytes = total;
        _ready = true;
    }
}
