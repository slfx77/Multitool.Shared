using Slfx77.Multitool.Core.Lifetime;
using Vortice.Direct3D12;
using Vortice.DXGI;

namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>Owns scene depth and a linear-blending sRGB view of the current borrowed native color target.</summary>
/// <remarks>Register this owner before Prepare. It creates no second swap chain or presentation loop.
/// The native owner retains the borrowed target through rendering and establishes GPU retirement
/// before disposing these resources. Scene geometry and texture budgets remain separate.</remarks>
/// <param name="device">Borrowed device on its owning UI thread.</param>
internal sealed class SceneFrameTargets(Direct3D12Device device) : IDisposable
{
    private readonly RetiredResourceDisposal _descriptors = new();
    private RetiredResourceDisposal _depthCleanup = new();
    private ID3D12DescriptorHeap? _renderTargets;
    private ID3D12DescriptorHeap? _depthTargets;
    private ID3D12Resource? _depth;
    private bool _descriptorInitializationAttempted;
    private bool _descriptorsReady;
    private bool _depthReady;
    private bool _ready;
    private bool _stopping;

    /// <summary>Gets the last successfully prepared physical width.</summary>
    internal uint Width { get; private set; }
    /// <summary>Gets the last successfully prepared physical height.</summary>
    internal uint Height { get; private set; }
    /// <summary>Gets the adapter-reported depth allocation, including its native alignment.</summary>
    internal ulong DepthAllocationBytes { get; private set; }
    /// <summary>Gets the current borrowed color-target descriptor with explicit sRGB conversion and linear blending.</summary>
    internal CpuDescriptorHandle ColorTarget
    {
        get
        {
            VerifyReady();
            return _renderTargets!.GetCPUDescriptorHandleForHeapStart();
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

    /// <summary>Prepares matching depth and the current color-buffer view between native recordings.</summary>
    /// <param name="surface">Borrowed live color target whose owner retains it through this device's queue retirement.</param>
    /// <param name="maximumDepthBytes">Maximum aligned depth-resource bytes; descriptor/driver overhead is separate.</param>
    /// <exception cref="ArgumentException">The surface belongs to a different graphics device.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The depth allocation exceeds its configured budget.</exception>
    /// <exception cref="InvalidOperationException">Descriptor initialization failed or GPU update admission is unavailable.</exception>
    /// <exception cref="ObjectDisposedException">Retirement has begun.</exception>
    internal void Prepare(IDirect3D12RenderTarget surface, ulong maximumDepthBytes)
    {
        device.VerifyAccess();
        ObjectDisposedException.ThrowIf(_stopping, this);
        _ready = false;
        ArgumentNullException.ThrowIfNull(surface);
        if (!ReferenceEquals(surface.Device, device))
            throw new ArgumentException("The scene surface belongs to a different device.", nameof(surface));
        device.PrepareResourceUpdates();
        if (!_descriptorsReady) InitializeDescriptors();
        if (!_depthReady || surface.PixelWidth != Width || surface.PixelHeight != Height)
            ResizeDepth(surface.PixelWidth, surface.PixelHeight, maximumDepthBytes);
        else if (DepthAllocationBytes > maximumDepthBytes)
            throw new ArgumentOutOfRangeException(nameof(maximumDepthBytes), "The current depth target exceeds the supplied budget.");
        var (buffer, _) = surface.CurrentTarget();
        device.Device.CreateRenderTargetView(buffer, new RenderTargetViewDescription
        {
            Format = Format.B8G8R8A8_UNorm_SRgb,
            ViewDimension = RenderTargetViewDimension.Texture2D,
            Texture2D = new Texture2DRenderTargetView { MipSlice = 0, PlaneSlice = 0 }
        }, _renderTargets!.GetCPUDescriptorHandleForHeapStart());
        _ready = true;
    }

    /// <summary>Publishes both descriptor owners before the next fallible native operation.</summary>
    /// <exception cref="InvalidOperationException">A prior descriptor initialization attempt did not complete.</exception>
    private void InitializeDescriptors()
    {
        if (_descriptorInitializationAttempted)
            throw new InvalidOperationException("Scene target descriptor initialization is one-shot.");
        _descriptorInitializationAttempted = true;
        _renderTargets = device.Device.CreateDescriptorHeap<ID3D12DescriptorHeap>(new DescriptorHeapDescription
        { Type = DescriptorHeapType.RenderTargetView, DescriptorCount = 1 });
        _descriptors.Add(_renderTargets, "scene color descriptor");
        _depthTargets = device.Device.CreateDescriptorHeap<ID3D12DescriptorHeap>(new DescriptorHeapDescription
        { Type = DescriptorHeapType.DepthStencilView, DescriptorCount = 1 });
        _descriptors.Add(_depthTargets, "scene depth descriptor");
        _descriptorsReady = true;
    }

    /// <summary>Replaces an already-drained depth target without temporarily exceeding the admitted allocation.</summary>
    /// <param name="width">Positive physical width from the admitted surface.</param>
    /// <param name="height">Positive physical height from the admitted surface.</param>
    /// <param name="maximumDepthBytes">Complete aligned depth allocation limit.</param>
    /// <exception cref="ArgumentOutOfRangeException">Dimensions are zero or the allocation exceeds its budget.</exception>
    /// <exception cref="InvalidOperationException">The adapter rejects the depth description.</exception>
    private void ResizeDepth(uint width, uint height, ulong maximumDepthBytes)
    {
        ArgumentOutOfRangeException.ThrowIfZero(width);
        ArgumentOutOfRangeException.ThrowIfZero(height);
        var description = ResourceDescription.Texture2D(Format.D32_Float, width, height,
            1, 1, 1, 0, ResourceFlags.AllowDepthStencil);
        var allocation = device.Device.GetResourceAllocationInfo(0, description).SizeInBytes;
        if (allocation == 0 || allocation == ulong.MaxValue)
            throw new InvalidOperationException("The adapter rejected the scene depth allocation.");
        if (allocation > maximumDepthBytes)
            throw new ArgumentOutOfRangeException(nameof(maximumDepthBytes), "The scene depth target exceeds its allocation budget.");
        _ready = false;
        _depthReady = false;
        _depthCleanup.Dispose();
        _depth = null;
        DepthAllocationBytes = 0;
        _depthCleanup = new RetiredResourceDisposal();
        _depth = device.Device.CreateCommittedResource<ID3D12Resource>(
            HeapProperties.DefaultHeapProperties, HeapFlags.None, description, ResourceStates.DepthWrite,
            new ClearValue(Format.D32_Float, 1f, 0));
        _depthCleanup.Add(_depth, "scene depth resource");
        DepthAllocationBytes = allocation;
        device.Device.CreateDepthStencilView(_depth, new DepthStencilViewDescription
        {
            Format = Format.D32_Float, ViewDimension = DepthStencilViewDimension.Texture2D,
            Texture2D = new Texture2DDepthStencilView { MipSlice = 0 }
        }, _depthTargets!.GetCPUDescriptorHandleForHeapStart());
        Width = width;
        Height = height;
        _depthReady = true;
    }

    /// <summary>Rejects stale descriptors outside the owner thread or before successful target preparation.</summary>
    /// <exception cref="ObjectDisposedException">Retirement has begun.</exception>
    /// <exception cref="InvalidOperationException">The current target pair is unavailable.</exception>
    private void VerifyReady()
    {
        device.VerifyAccess();
        ObjectDisposedException.ThrowIf(_stopping, this);
        if (!_ready) throw new InvalidOperationException("The scene frame targets are not ready.");
    }

    /// <summary>Releases already-retired targets and retains any failed cleanup for a later retry.</summary>
    /// <exception cref="AggregateException">A release failed; its owner remains reachable.</exception>
    public void Dispose()
    {
        device.VerifyAccess();
        _stopping = true;
        _ready = false;
        _depthReady = false;
        _depthCleanup.Dispose();
        _depth = null;
        _descriptors.Dispose();
        DepthAllocationBytes = 0;
    }
}
