// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Models;

/// <summary>Distinguishes an authored curve, a held value and an explicitly undriven component.</summary>
public enum SceneAnimationChannelState
{
    /// <summary>The declared keys or source curve drive this component; an optional static fallback is retained separately.</summary>
    Keyed = 0,

    /// <summary>The controller does not drive this component or contribute layer weight.</summary>
    NotDriven = 1,

    /// <summary>The exact static value drives the component at every input time without invented source keys.</summary>
    Constant = 2
}
