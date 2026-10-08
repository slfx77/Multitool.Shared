// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Maps;

/// <summary>Source state flags carried by a map marker; views decide how to present each one.</summary>
[Flags]
public enum MapMarkerStates
{
    /// <summary>No flag is set.</summary>
    None = 0,

    /// <summary>The object starts disabled; views hide it unless asked to show disabled objects, then dim it.</summary>
    Disabled = 1,

    /// <summary>The footprint was reduced or approximated from the source extent; views may mark it.</summary>
    ApproximateFootprint = 2
}
