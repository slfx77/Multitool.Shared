using Slfx77.Multitool.Core.Media;
using Vortice.Direct3D12;

namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>One checked texture/upload description and its complete, privately prepared mip domain.</summary>
/// <param name="ImageIndex">Original image identity, or -1 for the private white fallback.</param>
/// <param name="Levels">Borrowed RGBA8 levels in subresource order, including original level zero.</param>
/// <param name="Description">The admitted typeless RGBA8 resource with its full level count.</param>
/// <param name="Mips">Checked adapter row placements for every source level.</param>
/// <param name="UploadBytes">Complete copyable footprint size, bounded to the mapped span domain.</param>
/// <param name="AllocationBytes">Combined aligned default and retained upload allocation cost.</param>
internal readonly record struct SceneTextureAllocation(int ImageIndex, IReadOnlyList<DecodedImage> Levels,
    ResourceDescription Description, IReadOnlyList<SceneTextureMipAllocation> Mips, int UploadBytes, ulong AllocationBytes);
