using Vortice.Direct3D12;

namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>One default-heap texture whose wrapper is retained before fallible native creation.</summary>
/// <param name="device">Borrowed device whose lifetime encloses this owner.</param>
/// <param name="allocation">Already admitted exact source identity and native footprint.</param>
/// <param name="upload">
///     Borrowed staging retained by the texture graph, then its device submission, until the initial copy
///     retires.
/// </param>
internal sealed class SceneTextureResource(
    Direct3D12Device device,
    SceneTextureAllocation allocation,
    SceneUploadBuffer upload) : IDisposable
{
    private bool _initializationAttempted;
    private ID3D12Resource? _resource;
    private bool _stopping;

    /// <summary>Gets the exact original image identity, or the private white fallback sentinel.</summary>
    internal int ImageIndex => allocation.ImageIndex;

    /// <summary>Gets the borrowed initialized resource shared by its exact source color and data SRVs.</summary>
    /// <exception cref="ObjectDisposedException">Retirement has begun.</exception>
    /// <exception cref="InvalidOperationException">Native creation has not completed.</exception>
    internal ID3D12Resource Resource
    {
        get
        {
            device.VerifyAccess();
            ObjectDisposedException.ThrowIf(_stopping, this);
            return _resource ?? throw new InvalidOperationException("The scene texture is not initialized.");
        }
    }

    /// <summary>Releases only after the containing session proves GPU retirement; failed release retains the native owner.</summary>
    public void Dispose()
    {
        device.VerifyAccess();
        _stopping = true;
        _resource?.Dispose();
        _resource = null;
    }

    /// <summary>Creates the default resource in CopyDest; the wrapper retains it before any later setup.</summary>
    /// <exception cref="InvalidOperationException">Initialization was already attempted or device updates are unavailable.</exception>
    /// <exception cref="ObjectDisposedException">Retirement has begun.</exception>
    internal void Initialize()
    {
        device.VerifyAccess();
        ObjectDisposedException.ThrowIf(_stopping, this);
        if (_initializationAttempted)
        {
            throw new InvalidOperationException("Scene texture initialization is one-shot.");
        }

        _initializationAttempted = true;
        device.PrepareResourceUpdates();
        _resource = device.Device.CreateCommittedResource<ID3D12Resource>(HeapProperties.DefaultHeapProperties,
            HeapFlags.None, allocation.Description, ResourceStates.CopyDest);
    }

    /// <summary>Records every admitted mip upload and one transition on the containing graph's current recorder.</summary>
    /// <param name="commands">The exact shared recorder verified by the containing texture graph.</param>
    /// <remarks>
    ///     The containing owner transfers staging before recording and prevents retries after partial recording.
    ///     Successful later frames use the default texture without touching staging; no queue or submission is created here.
    /// </remarks>
    internal void RecordUpload(ID3D12GraphicsCommandList commands)
    {
        for (var mip = 0; mip < allocation.Mips.Count; mip++)
        {
            commands.CopyTextureRegion(new TextureCopyLocation(Resource, checked((uint)mip)), 0, 0, 0,
                new TextureCopyLocation(upload.Resource, allocation.Mips[mip].Footprint));
        }

        commands.ResourceBarrierTransition(Resource, ResourceStates.CopyDest, ResourceStates.PixelShaderResource);
    }
}
