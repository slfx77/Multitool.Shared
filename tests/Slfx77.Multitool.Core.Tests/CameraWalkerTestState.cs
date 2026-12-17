// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Presentation;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>The scripted walker's state: a serial that each walker answer advances by one.</summary>
internal sealed record CameraWalkerTestState : CameraWalkerState
{
    /// <summary>Creates a state owned by a provider.</summary>
    /// <param name="provider">The provider that owns the state.</param>
    /// <param name="serial">The number of walker answers that led to this state.</param>
    internal CameraWalkerTestState(ICameraWalkerCollisionProvider provider, int serial) : base(provider)
    {
        Serial = serial;
    }

    /// <summary>The number of walker answers that led to this state, 0 for a created one.</summary>
    internal int Serial { get; }
}
