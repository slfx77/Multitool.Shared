// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Presentation;

/// <summary>The immutable state a walk collision provider keeps about one walker between samples.</summary>
/// <remarks>
///     A provider derives its own record, creates states in
///     <see cref="ICameraWalkerCollisionProvider.CreateWalkerState" /> and returns a new one for any change.
///     <see cref="CameraMotion" /> carries the state in <see cref="CameraMotionState.Walker" /> and refuses one whose
///     <see cref="Provider" /> is not the provider walking the sample.
/// </remarks>
public abstract record CameraWalkerState
{
    /// <summary>Creates a state owned by one provider.</summary>
    /// <param name="provider">The provider that creates this state and is the only one that may answer with it.</param>
    /// <exception cref="ArgumentNullException">The provider is null.</exception>
    protected CameraWalkerState(ICameraWalkerCollisionProvider provider)
    {
        ArgumentNullException.ThrowIfNull(provider);
        Provider = provider;
    }

    /// <summary>The provider that created this state.</summary>
    public ICameraWalkerCollisionProvider Provider { get; }
}
