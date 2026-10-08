// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Inspection;

namespace Slfx77.Multitool.WinUI.Maps;

/// <summary>Reports what lies under the pointer when the map queries on hover, raised only when it changes.</summary>
public sealed class MapHoverChangedEventArgs : EventArgs
{
    /// <summary>Retains the new hover state.</summary>
    /// <param name="result">The best hit under the pointer, or null for none.</param>
    /// <param name="text">The hover text shown in the status line, or null for none.</param>
    public MapHoverChangedEventArgs(InspectionResult? result, string? text)
    {
        Result = result;
        Text = text;
    }

    /// <summary>Gets the best hit under the pointer, the one a click would select first; null for none.</summary>
    public InspectionResult? Result { get; }

    /// <summary>Gets the hover text shown in the status line, or null for none.</summary>
    public string? Text { get; }
}
