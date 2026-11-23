// SPDX-License-Identifier: 0BSD

using System.Numerics;

namespace Slfx77.Multitool.Core.Presentation;

/// <summary>What a walker collision query receives about its walker, besides the eye and the move.</summary>
/// <remarks>
///     <see cref="CameraMotion" /> builds the step for each <see cref="ICameraWalkerCollisionProvider" /> query of a
///     walk sample. A default value carries no state and is never passed to a provider.
/// </remarks>
public readonly record struct CameraWalkerStep
{
    /// <summary>Validates one walker query's step.</summary>
    /// <param name="state">The walker's state before this query.</param>
    /// <param name="facing">The camera's ground-plane forward after the sample's look.</param>
    /// <param name="elapsedSeconds">The sample's bounded elapsed seconds; zero for seating and look samples.</param>
    /// <exception cref="ArgumentNullException">The state is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">
    ///     The facing is non-finite or zero, or the elapsed time is negative or non-finite.
    /// </exception>
    public CameraWalkerStep(CameraWalkerState state, Vector3 facing, float elapsedSeconds)
    {
        ArgumentNullException.ThrowIfNull(state);
        CameraMath.RequireFinite(facing, nameof(facing));
        if (facing == Vector3.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(facing), "A walker facing must be nonzero.");
        }

        if (!float.IsFinite(elapsedSeconds) || elapsedSeconds < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(elapsedSeconds));
        }

        State = state;
        Facing = facing;
        ElapsedSeconds = elapsedSeconds;
    }

    /// <summary>The walker's state before this query.</summary>
    public CameraWalkerState State { get; }

    /// <summary>
    ///     The camera's ground-plane forward after the sample's look, the basis its move was built in: the view
    ///     heading, whatever the requested move's direction. <see cref="CameraMotion" /> passes a unit vector.
    /// </summary>
    public Vector3 Facing { get; }

    /// <summary>
    ///     The sample's elapsed seconds, already bounded by <see cref="CameraMotionOptions.MaximumDeltaSeconds" />;
    ///     zero for seating and look samples.
    /// </summary>
    public float ElapsedSeconds { get; }
}
