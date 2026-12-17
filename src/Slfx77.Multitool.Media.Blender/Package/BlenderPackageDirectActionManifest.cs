// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Media.Blender.Package;

/// <summary>An ordinary native pose-bone action retaining its exact original clip identity and timeline.</summary>
/// <param name="SourceIndex">Original clip index, independent of its potentially repeated name.</param>
/// <param name="Name">Original clip label.</param>
/// <param name="DurationSeconds">Original finite playback duration in seconds.</param>
/// <param name="Channels">Sparse native pose channels; omitted properties reset to the rig's true-rest defaults.</param>
public sealed record BlenderPackageDirectActionManifest(int SourceIndex, string Name, float DurationSeconds,
    IReadOnlyList<BlenderPackageDirectChannelManifest> Channels);
