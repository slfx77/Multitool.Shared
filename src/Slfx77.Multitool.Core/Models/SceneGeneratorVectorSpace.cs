// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Models;

/// <summary>The space in which a texture-coordinate generator's vector attribute is stored.</summary>
public enum SceneGeneratorVectorSpace
{
    /// <summary>
    ///     A vector n in the owning node's local space, carried into the world as a normal and rescaled to its stored
    ///     length: N = |n| normalize(L^-T n), with L the node's world linear part
    ///     (<see cref="SceneTextureCoordinateGenerator.TransportVector" />). N equals L n for every orthogonal L,
    ///     rotations and reflections alike, and no uniform scale changes it, so a similarity of the whole frame, such
    ///     as a writer's unit conversion, leaves the generated coordinates unchanged.
    /// </summary>
    NodeLocalNormal = 0
}
