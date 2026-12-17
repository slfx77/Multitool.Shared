// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Worlds;

/// <summary>Declares which views an adapter can actually produce for a world catalog entry.</summary>
/// <remarks>
///     An entry advertises a view only when its source data is decoded, never because the game is three-dimensional.
///     An entry with no capability is a listing only, such as a location whose map is not yet linked.
/// </remarks>
[Flags]
public enum WorldCapabilities
{
    /// <summary>The entry is listed but has no viewable document.</summary>
    None = 0,

    /// <summary>A two-dimensional map document can be produced.</summary>
    Map2D = 1,

    /// <summary>A three-dimensional world scene document can be produced.</summary>
    Scene3D = 2
}
