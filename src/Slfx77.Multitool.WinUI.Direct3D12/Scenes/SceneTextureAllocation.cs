using Vortice.Direct3D12;

namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>One checked texture/upload description and its complete, privately prepared mip domain.</summary>
/// <param name="ImageIndex">Original image identity, or -1 for the private white fallback.</param>
/// <param name="Levels">Borrowed typed pixel levels in subresource order, including original level zero.</param>
/// <param name="Description">The admitted RGBA8 or linear float32 resource with its full level count.</param>
/// <param name="Mips">Checked adapter row placements for every source level.</param>
/// <param name="UploadBytes">Complete copyable footprint size, bounded to the mapped span domain.</param>
/// <param name="UploadAllocationBytes">Adapter-aligned staging allocation retired after its copy completes.</param>
/// <param name="AllocationBytes">Combined aligned default and upload allocation cost at peak residency.</param>
internal readonly record struct SceneTextureAllocation(
    int ImageIndex,
    IReadOnlyList<SceneTextureLevel> Levels,
    ResourceDescription Description,
    IReadOnlyList<SceneTextureMipAllocation> Mips,
    int UploadBytes,
    ulong UploadAllocationBytes,
    ulong AllocationBytes);
