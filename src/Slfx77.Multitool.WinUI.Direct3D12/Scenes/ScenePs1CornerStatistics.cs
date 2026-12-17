// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>What a PS1 GPU route's corner streams have restaged since it was created.</summary>
/// <param name="Frames">The recordings in which a touched primitive was drawn.</param>
/// <param name="Placements">The placements of touched primitives the source wrote; untouched primitives never count.</param>
/// <param name="Corners">The corners those placements wrote.</param>
/// <param name="Reused">
///     The draws that reused a placement already written in the same recording for the same view (an inspection pass
///     after the colour pass).
/// </param>
/// <param name="Omitted">The placements the source left out of the picture.</param>
public readonly record struct ScenePs1CornerStatistics(long Frames, long Placements, long Corners, long Reused,
    long Omitted);
