// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Media.Blender;

/// <summary>
///     One admitted clip's reach into a constrained camera-facing node's inherited basis, reported per clip as a
///     Degraded fidelity row because the source's composition of a pre-facing basis with its facing is not established.
/// </summary>
/// <param name="Node">The camera-facing node whose presentation child carries (or may carry) a facing constraint.</param>
/// <param name="RotatedNode">
///     The nearest node on the chain from <paramref name="Node" /> to its root (itself included) whose
///     rotation, Euler rotation, basis-changing matrix or non-translation post-transform the clip animates, or -1.
/// </param>
/// <param name="ScaledAncestor">The nearest strict ancestor whose scale the clip animates non-uniformly, or -1.</param>
internal sealed record BlendCameraFacingAnimationEffect(int Node, int RotatedNode, int ScaledAncestor);
