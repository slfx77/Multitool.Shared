// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>A primitive a corner source touches and the channels it replaces there.</summary>
/// <param name="MeshIndex">The mesh's ordinal in the document.</param>
/// <param name="PrimitiveIndex">The primitive's ordinal in the mesh.</param>
/// <param name="Channels">The replaced channels; at least one.</param>
public readonly record struct ScenePs1CornerTarget(int MeshIndex, int PrimitiveIndex, ScenePs1CornerChannels Channels);
