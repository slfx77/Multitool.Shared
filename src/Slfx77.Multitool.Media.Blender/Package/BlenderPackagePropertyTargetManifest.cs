// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Media.Blender.Package;

/// <summary>Identifies an animated material, texture-layer occurrence or node visibility property without name lookup.</summary>
/// <param name="Kind">The original ScenePropertyKind identifier, determining the addressed document collection.</param>
/// <param name="Index">The material index, or node index for NodeVisibility.</param>
/// <param name="LayerIndex">The material source-layer occurrence ordinal, or minus one for a non-layer property.</param>
public sealed record BlenderPackagePropertyTargetManifest(string Kind, int Index, int LayerIndex);
