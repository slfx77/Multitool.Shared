// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Worlds;

/// <summary>Admission limits for world catalogs and materialized world scene content.</summary>
/// <remarks>
///     Limits bound what one immutable object may copy. Streamed content (scene chunks, map tiles, queried markers)
///     is bounded per request instead, so a large world is never forced into one materialized document.
/// </remarks>
public static class WorldLimits
{
    /// <summary>Maximum groups in one catalog.</summary>
    public const int MaximumGroups = 16_384;

    /// <summary>Maximum entries in one catalog, nested entries included.</summary>
    /// <remarks>Daggerfall's 15,251 locations plus their dungeons are the largest known classic census.</remarks>
    public const int MaximumEntries = 262_144;

    /// <summary>Maximum nesting of groups, and separately of entries; a root counts as depth one.</summary>
    public const int MaximumDepth = 32;

    /// <summary>Maximum placed instances in one scene document or one streamed chunk.</summary>
    public const int MaximumInstances = 1_048_576;

    /// <summary>Maximum billboards in one scene document or one streamed chunk.</summary>
    public const int MaximumBillboards = 1_048_576;

    /// <summary>Maximum lights in one scene document or one streamed chunk.</summary>
    public const int MaximumLights = 65_536;

    /// <summary>Maximum water planes in one scene document or one streamed chunk.</summary>
    public const int MaximumWaterPlanes = 65_536;
}
