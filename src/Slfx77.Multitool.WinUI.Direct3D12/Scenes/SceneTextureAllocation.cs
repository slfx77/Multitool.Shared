using Vortice.Direct3D12;

namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>One checked single-mip texture/upload description before any native resource is allocated.</summary>
/// <param name="ImageIndex">Exact source image index, or -1 for the private white fallback.</param>
/// <param name="Description">The single-mip typeless RGBA8 default-resource description supporting color and data views.</param>
/// <param name="Footprint">The adapter's actual upload placement and padded row layout.</param>
/// <param name="RowCount">The validated source height and native footprint row count.</param>
/// <param name="RowBytes">Unpadded RGBA8 source bytes per row.</param>
/// <param name="UploadBytes">Complete native copyable footprint size, bounded to the mapped upload span domain.</param>
/// <param name="AllocationBytes">Combined aligned default and upload committed-resource bytes.</param>
internal readonly record struct SceneTextureAllocation(int ImageIndex, ResourceDescription Description,
    PlacedSubresourceFootPrint Footprint, uint RowCount, int RowBytes, int UploadBytes, ulong AllocationBytes);
