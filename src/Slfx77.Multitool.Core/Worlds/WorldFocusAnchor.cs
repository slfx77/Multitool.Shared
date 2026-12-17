// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Worlds;

/// <summary>Which camera point a 2D/3D focus transfer follows.</summary>
public enum WorldFocusAnchor
{
    /// <summary>The orbit pivot: the point an orbiting camera looks at.</summary>
    Pivot,

    /// <summary>The eye: where a flying or walking camera stands.</summary>
    Eye
}
