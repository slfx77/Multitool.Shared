// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Media.Models;

/// <summary>Retains a node's exact child order and whether its original mesh binding survives static selection.</summary>
/// <param name="NodeIndex">The unchanged original node index.</param>
/// <param name="KeepMesh">Whether the original mesh, skin binding, and instance morph weights remain attached.</param>
/// <param name="Children">The retained original child indices, without flattening or reparenting.</param>
internal sealed record ModelGltfLayerNode(int NodeIndex, bool KeepMesh, IReadOnlyList<int> Children);
