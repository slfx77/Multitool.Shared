// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Presentation;

namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>One draw of a touched primitive's placement: identity, pose, clock and view, as the route records it.</summary>
/// <param name="InstanceIndex">The pose instance's ordinal.</param>
/// <param name="NodeIndex">The placing node.</param>
/// <param name="MeshIndex">The primitive's mesh.</param>
/// <param name="PrimitiveIndex">The primitive's ordinal in its mesh.</param>
/// <param name="Pose">The host's published pose, borrowed for the draw.</param>
/// <param name="PresentationTimeSeconds">The presentation clock, which keeps running across clip loops.</param>
/// <param name="World">The placing node's posed world matrix.</param>
/// <param name="ViewProjection">The draw's world-to-clip matrix.</param>
/// <param name="IsPerspective">Whether the frame camera uses a perspective lens.</param>
/// <param name="ViewDirection">The corrected eye (W one) or direction toward it (W zero).</param>
/// <param name="Framing">The content rectangle.</param>
internal readonly record struct ScenePs1CornerPlacement(int InstanceIndex, int NodeIndex, int MeshIndex,
    int PrimitiveIndex, ScenePoseWorkspace Pose, double PresentationTimeSeconds, Matrix4x4 World,
    Matrix4x4 ViewProjection, bool IsPerspective, Vector4 ViewDirection, SceneViewportFraming Framing);
