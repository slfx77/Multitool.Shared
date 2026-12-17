using Vortice.Direct3D12;

namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>One validated mip placement within an admitted upload allocation.</summary>
/// <param name="Footprint">The adapter's offset and padded row layout.</param>
/// <param name="RowCount">The exact source level height.</param>
/// <param name="RowBytes">Unpadded source bytes per row for the declared pixel format.</param>
internal readonly record struct SceneTextureMipAllocation(
    PlacedSubresourceFootPrint Footprint,
    uint RowCount,
    int RowBytes);
