// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Media.Blender.Package;

/// <summary>One declared source mip level's dimensions and aggregate presence; no pixels are created for it.</summary>
/// <param name="Level">The exact global mip index; gaps are preserved.</param>
/// <param name="Presence">
///     The <c>SceneTextureMipPresence</c> member name: <c>Unknown</c>, <c>Authored</c> or
///     <c>Missing</c>.
/// </param>
/// <param name="Width">The declared width, or null when unknown.</param>
/// <param name="Height">The declared height, or null when unknown.</param>
/// <param name="Depth">The declared depth, or null when unknown.</param>
public sealed record BlenderPackageTextureMipManifest(int Level, string Presence, int? Width, int? Height, int? Depth);
