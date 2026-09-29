// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Media.Blender.Package;

/// <summary>
///     The conversion's layer policy, stored by the script as <c>mt_layer_selection</c> and applied to collection
///     visibility.
/// </summary>
/// <param name="Mode">The <c>ModelLayerSelectionMode</c> member name: <c>Default</c>, <c>All</c> or <c>Explicit</c>.</param>
/// <param name="Ids">The exact ordinal layer-set identities selected; empty unless the mode is <c>Explicit</c>.</param>
public sealed record BlenderPackageLayerSelectionManifest(string Mode, IReadOnlyList<string> Ids);
