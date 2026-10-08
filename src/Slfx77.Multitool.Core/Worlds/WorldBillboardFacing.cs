// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Worlds;

/// <summary>How a world billboard turns toward the camera, relative to the scene's explicit world-up axis.</summary>
/// <remarks>
///     This is defined against <see cref="WorldSceneDocument.WorldUp" />, not the +Y-up model convention of the
///     model-scene billboard modes, so a Z-up world needs no basis conversion to state it.
/// </remarks>
public enum WorldBillboardFacing
{
    /// <summary>Stays upright and turns only about world up to face the eye, like classic sprite flats.</summary>
    Axial,

    /// <summary>Stays parallel to the image plane, including camera roll, like particles.</summary>
    CameraPlane
}
