// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Inspection;

namespace Slfx77.Multitool.WinUI.Maps;

/// <summary>Reports a map selection change: the selected occurrence, the hit evidence when a click chose it, and why.</summary>
public sealed class MapSelectionChangedEventArgs : EventArgs
{
    /// <summary>Retains the new selection.</summary>
    /// <param name="target">The selected occurrence, or null when nothing is selected.</param>
    /// <param name="result">The current hit evidence, or null when the selection did not come from a hit.</param>
    /// <param name="origin">What changed the selection.</param>
    public MapSelectionChangedEventArgs(InspectionTarget? target, InspectionResult? result, MapSelectionOrigin origin)
    {
        Target = target;
        Result = result;
        Origin = origin;
    }

    /// <summary>Gets the selected occurrence, or null when nothing is selected.</summary>
    public InspectionTarget? Target { get; }

    /// <summary>Gets the hit evidence of a click, including its kind (marker or cell); null for other origins.</summary>
    public InspectionResult? Result { get; }

    /// <summary>Gets what changed the selection.</summary>
    public MapSelectionOrigin Origin { get; }
}
