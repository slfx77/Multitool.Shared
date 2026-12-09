// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Models;

/// <summary>Which corner depths of a face decide its ordering-table entry.</summary>
/// <remarks>
///     A member is added only when a build is shown to use it. The builds on hand (Apocalypse, THPS1, THPS2, Spider-Man)
///     take the largest corner in ProcessPolys; none averages.
/// </remarks>
public enum ScenePs1OrderingCornerDepth
{
    /// <summary>
    ///     The largest of the face's four corner depths (IR3, truncated and saturated to a signed halfword); a triangle
    ///     repeats its third corner as the fourth, as the console's loader copies the index.
    /// </summary>
    FarthestCorner = 0
}
