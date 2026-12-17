// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Models;

/// <summary>Declares which normal lights the back-facing raster side of a drawn triangle.</summary>
/// <remarks>
///     Leaving <see cref="SceneRenderState.BackFaceLighting" /> null keeps each consumer's ordinary rule, which reverses
///     the normal on a back face. The declaration changes no winding, culling or normal smoothing, and it matters only
///     where a lit surface draws its back faces.
/// </remarks>
public enum SceneBackFaceLighting
{
    /// <summary>Lighting follows triangle classification: a back-facing fragment is lit with the reversed normal.</summary>
    /// <remarks>This is glTF's double-sided rule and the native renderer's rule when nothing is declared.</remarks>
    ReversedNormal = 0,

    /// <summary>
    ///     Both raster sides are lit with the authored normal, as a source that lights its vertices before it classifies
    ///     triangles.
    /// </summary>
    /// <remarks>It needs authored normals: a normal derived from each posed triangle has no authored direction.</remarks>
    AuthoredNormal = 1
}
