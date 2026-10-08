// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Maps;

/// <summary>What a map view draws behind its layers.</summary>
public enum MapBackgroundMode
{
    /// <summary>A screen-sized gray checkerboard that shows transparency; the shared preview's original background.</summary>
    Checkerboard,

    /// <summary>One solid color, as world maps clear their canvas.</summary>
    Solid
}
