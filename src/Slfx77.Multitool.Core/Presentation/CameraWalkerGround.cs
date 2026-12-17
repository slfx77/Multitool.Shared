// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Presentation;

/// <summary>
///     A walker provider's ground answer: the support for the sample, whether a held jump may launch, and the
///     walker's state after the sample.
/// </summary>
/// <remarks>A default value carries no state, which <see cref="CameraMotion" /> refuses.</remarks>
public readonly record struct CameraWalkerGround
{
    /// <summary>Creates a ground answer.</summary>
    /// <param name="height">
    ///     The support as <see cref="ICameraCollisionProvider.SampleGround" /> reports it: a finite signed height, or
    ///     null for unknown or absent ground.
    /// </param>
    /// <param name="jumpAdmitted">Whether a held jump may launch in this sample.</param>
    /// <param name="state">The walker's state after this sample.</param>
    /// <exception cref="ArgumentNullException">The state is null.</exception>
    public CameraWalkerGround(float? height, bool jumpAdmitted, CameraWalkerState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        Height = height;
        JumpAdmitted = jumpAdmitted;
        State = state;
    }

    /// <summary>The support for this sample, or null, which <see cref="CameraMotion" /> validates.</summary>
    public float? Height { get; }

    /// <summary>
    ///     Whether the provider admits a held jump in this sample; false refuses it for this sample only and sets no
    ///     release latch, so a jump still held may launch in a later sample that admits it when
    ///     <see cref="CameraMotion" />'s own launch conditions also hold (not airborne, nonzero elapsed time, no
    ///     release latch, and a known ground or last grounded position to anchor the jump).
    /// </summary>
    public bool JumpAdmitted { get; }

    /// <summary>The walker's state after this sample, published with the camera.</summary>
    public CameraWalkerState State { get; }
}
