namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>Independent GPU and renderer-owned normal payload allowances for a shared native scene.</summary>
/// <remarks>
///     Geometry includes both upload banks and exact source index resources. Textures include
///     the shared upload pages their staging is packed into until the copies retire; depth covers the current
///     physical surface. Inspection includes its own targets,
///     readback, descriptors and copied pixel results. These limits exclude other CPU samples, other
///     descriptors, swap-chain buffers, pipeline/driver storage and managed object headers.
/// </remarks>
public sealed class NativeSceneLimits
{
    /// <summary>Retains explicit independent native allocation limits.</summary>
    /// <param name="geometryBytes">Maximum aligned geometry and index bytes; zero permits no geometry allocation.</param>
    /// <param name="textureBytes">Maximum aligned texture and retained staging-page bytes.</param>
    /// <param name="depthBytes">Maximum aligned current depth-buffer bytes.</param>
    /// <param name="inspectionBytes">
    ///     Combined picking target, readback, descriptor and result allowance; zero disables
    ///     allocation.
    /// </param>
    /// <param name="presentedNormalBytes">
    ///     Total numeric CPU allowance for two normal workspaces shared by camera-affected joints and
    ///     application source-normal requests; unused when neither is present.
    /// </param>
    /// <param name="transmissionBytes">
    ///     Combined aligned opaque samples and resolved mip-chain allowance, unused without
    ///     transmission.
    /// </param>
    /// <param name="multisampleColorBytes">
    ///     Combined aligned multisample color and resolve allowance; zero refuses multisample
    ///     allocation.
    /// </param>
    /// <exception cref="ArgumentOutOfRangeException">The presented-normal allowance is negative.</exception>
    public NativeSceneLimits(ulong geometryBytes, ulong textureBytes, ulong depthBytes,
        ulong inspectionBytes = 8UL * 1024 * 1024, long presentedNormalBytes = 512L * 1024 * 1024,
        ulong transmissionBytes = 256UL * 1024 * 1024, ulong multisampleColorBytes = 320UL * 1024 * 1024)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(presentedNormalBytes);
        PresentedNormalBytes = presentedNormalBytes;
        GeometryBytes = geometryBytes;
        TextureBytes = textureBytes;
        DepthBytes = depthBytes;
        InspectionBytes = inspectionBytes;
        TransmissionBytes = transmissionBytes;
        MultisampleColorBytes = multisampleColorBytes;
    }

    /// <summary>Gets the aligned geometry payload allowance.</summary>
    public ulong GeometryBytes { get; }

    /// <summary>Gets the aligned texture and staging allowance.</summary>
    public ulong TextureBytes { get; }

    /// <summary>Gets the aligned current depth-buffer allowance.</summary>
    public ulong DepthBytes { get; }

    /// <summary>Gets the independent bounded raster-inspection allowance.</summary>
    public ulong InspectionBytes { get; }

    /// <summary>Gets the total numeric CPU allowance for renderer-owned presented or application-requested normals.</summary>
    public long PresentedNormalBytes { get; }

    /// <summary>Gets the combined aligned opaque-sample and roughness-mip allowance; zero disables transmission allocation.</summary>
    public ulong TransmissionBytes { get; }

    /// <summary>Gets the combined aligned multisample color and resolve allowance; depth is budgeted separately.</summary>
    public ulong MultisampleColorBytes { get; }

    /// <summary>Gets the complete native renderer allocation profile.</summary>
    internal SceneRenderBudget Budget => new(GeometryBytes, TextureBytes, DepthBytes, InspectionBytes,
        PresentedNormalBytes,
        TransmissionBytes: TransmissionBytes, MultisampleColorBytes: MultisampleColorBytes);
}
