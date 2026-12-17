// SPDX-License-Identifier: 0BSD

using System.Numerics;

namespace Slfx77.Multitool.Core.Presentation;

/// <summary>A walker provider's horizontal answer: the admitted move and the walker's state after it.</summary>
/// <remarks>A default value carries no state, which <see cref="CameraMotion" /> refuses.</remarks>
public readonly record struct CameraWalkerMove
{
    /// <summary>Creates a horizontal answer.</summary>
    /// <param name="displacement">
    ///     The admitted displacement, as <see cref="ICameraCollisionProvider.ResolveHorizontal" /> returns it:
    ///     finite, in the ground plane and no longer than the requested move.
    /// </param>
    /// <param name="state">The walker's state after the move, handed to the same sample's ground query.</param>
    /// <exception cref="ArgumentNullException">The state is null.</exception>
    public CameraWalkerMove(Vector3 displacement, CameraWalkerState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        Displacement = displacement;
        State = state;
    }

    /// <summary>The admitted displacement, which <see cref="CameraMotion" /> validates as a base answer.</summary>
    public Vector3 Displacement { get; }

    /// <summary>The walker's state after the move, handed to the same sample's ground query.</summary>
    public CameraWalkerState State { get; }
}
