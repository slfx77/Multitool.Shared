// SPDX-License-Identifier: 0BSD

using System.Numerics;

namespace Slfx77.Multitool.Core.Presentation;

/// <summary>
///     A walk collision provider whose answers depend on what the walker did before, such as a classic engine's held
///     eye target or hover timer: its walk queries also receive the walker's own state and return the next one.
/// </summary>
/// <remarks>
///     <para>
///         <see cref="CameraMotion" /> asks these members instead of
///         <see cref="ICameraCollisionProvider.ResolveHorizontal" /> and
///         <see cref="ICameraCollisionProvider.SampleGround" /> whenever it walks with this provider, on the caller's
///         thread: <see cref="ResolveWalkerHorizontal" /> once when a move is requested and
///         <see cref="ICameraCollisionProvider.CanResolveHorizontal" /> holds, then <see cref="SampleWalkerGround" />
///         once per walk sample, zero-time seating and look samples included.
///         <see cref="ICameraCollisionProvider.SampleCeiling" /> stays the base member: without walker state,
///         <see cref="CameraMotion" /> asks it at the eye before each rising sample of a jump (every airborne
///         sample whose vertical velocity after gravity is above 0) and before a grounded rise of more than
///         <see cref="CameraMotionOptions.StepRiseThreshold" /> (a walker ground answer's included), and caps the
///         rise at its answer less <see cref="CameraMotionOptions.CeilingHeadroom" />, so a provider whose engine
///         tests no ceiling for a rise (a classic climb) reports none that would cap it. Each query receives
///         a <see cref="CameraWalkerStep" />: the walker's state, the camera's ground-plane facing after the
///         sample's look and the bounded elapsed seconds.
///     </para>
///     <para>
///         States are immutable values the provider creates and owns (<see cref="CameraWalkerState.Provider" />);
///         a provider returns a new state for any change. <see cref="CameraMotionState.Walker" /> carries the state
///         between samples, so it is published with the camera or not at all, and <see cref="CameraMotion" /> asks
///         <see cref="CreateWalkerState" /> for a fresh one when the motion state holds none of this provider's:
///         after <see cref="CameraMotion.Create" />, every mode change, and a walk sample with another provider. It
///         refuses a state that another provider created.
///     </para>
///     <para>
///         The base members keep answering for callers that hold no walker (start poses, a composite ground
///         collision, direct tests); each provider documents how its two sets of answers relate.
///         <see cref="CompositeCameraCollisionProvider" /> asks only its sources' base members, so a walker provider
///         composed as a ground source is walked without walker state. Otherwise the contract is
///         <see cref="ICameraCollisionProvider" />'s: queries observe cancellation, and heights are signed along
///         world up.
///     </para>
/// </remarks>
public interface ICameraWalkerCollisionProvider : ICameraCollisionProvider
{
    /// <summary>Creates the state of a walker that has done nothing yet.</summary>
    /// <returns>A new state whose <see cref="CameraWalkerState.Provider" /> is this provider.</returns>
    CameraWalkerState CreateWalkerState();

    /// <summary>
    ///     Constrains one walker's horizontal move, as <see cref="ICameraCollisionProvider.ResolveHorizontal" /> does
    ///     for a walker without state.
    /// </summary>
    /// <param name="eye">Finite world-space eye before movement.</param>
    /// <param name="requestedDisplacement">Requested ground-plane displacement in world units.</param>
    /// <param name="worldUp">Normalized world-up direction.</param>
    /// <param name="walkerStep">
    ///     The walker's state before the move, the camera's facing and the sample's elapsed seconds.
    /// </param>
    /// <param name="cancellationToken">Cancellation for the current motion step.</param>
    /// <returns>
    ///     The admitted displacement (finite, in the ground plane and no longer than requested) and the walker's state
    ///     for the same sample's ground query.
    /// </returns>
    CameraWalkerMove ResolveWalkerHorizontal(Vector3 eye, Vector3 requestedDisplacement, Vector3 worldUp,
        CameraWalkerStep walkerStep, CancellationToken cancellationToken);

    /// <summary>
    ///     Samples the support under one walker's eye column, as <see cref="ICameraCollisionProvider.SampleGround" />
    ///     does for a walker without state, and says whether a held jump may launch.
    /// </summary>
    /// <param name="eye">Finite world-space eye position after the sample's move.</param>
    /// <param name="worldUp">Normalized world-up direction.</param>
    /// <param name="walkerStep">
    ///     The walker's state from the sample's move query, or from before the sample when it made none; the camera's
    ///     facing; and the sample's elapsed seconds.
    /// </param>
    /// <param name="cancellationToken">Cancellation for the current motion step.</param>
    /// <returns>
    ///     The finite signed support or null, whether a held jump may launch in this sample, and the walker's state
    ///     after the sample, which <see cref="CameraMotion" /> publishes with the camera.
    /// </returns>
    CameraWalkerGround SampleWalkerGround(Vector3 eye, Vector3 worldUp, CameraWalkerStep walkerStep,
        CancellationToken cancellationToken);
}
