namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>Independent aligned GPU payload allowances for a shared native scene.</summary>
/// <remarks>Geometry includes both upload banks and exact source index resources. Textures include
/// retained staging; depth covers the current physical surface. These limits exclude CPU samples,
/// descriptors, swap-chain buffers, pipeline/driver storage and managed object headers.</remarks>
public sealed class NativeSceneLimits
{
    /// <summary>Retains explicit independent native allocation limits.</summary>
    /// <param name="geometryBytes">Maximum aligned geometry and index bytes; zero permits no geometry allocation.</param>
    /// <param name="textureBytes">Maximum aligned texture and retained staging bytes.</param>
    /// <param name="depthBytes">Maximum aligned current depth-buffer bytes.</param>
    public NativeSceneLimits(ulong geometryBytes, ulong textureBytes, ulong depthBytes)
    {
        GeometryBytes = geometryBytes;
        TextureBytes = textureBytes;
        DepthBytes = depthBytes;
    }

    /// <summary>Gets the aligned geometry payload allowance.</summary>
    public ulong GeometryBytes { get; }
    /// <summary>Gets the aligned texture and staging allowance.</summary>
    public ulong TextureBytes { get; }
    /// <summary>Gets the aligned current depth-buffer allowance.</summary>
    public ulong DepthBytes { get; }
    /// <summary>Gets the unchanged native renderer allocation profile.</summary>
    internal SceneRenderBudget Budget => new(GeometryBytes, TextureBytes, DepthBytes);
}
