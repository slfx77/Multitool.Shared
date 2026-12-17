// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Maps;

/// <summary>The pointer buttons that pan a map view when dragged.</summary>
/// <remarks>A left click that does not drag still inspects, whether or not the left button pans.</remarks>
[Flags]
public enum MapPanButtons
{
    /// <summary>No pointer button pans; keyboard panning still works.</summary>
    None = 0,

    /// <summary>The primary button.</summary>
    Left = 1,

    /// <summary>The middle button or wheel press.</summary>
    Middle = 2,

    /// <summary>The secondary button.</summary>
    Right = 4,

    /// <summary>Every button, as in Bethesda Multitool's World tab.</summary>
    Any = Left | Middle | Right
}
