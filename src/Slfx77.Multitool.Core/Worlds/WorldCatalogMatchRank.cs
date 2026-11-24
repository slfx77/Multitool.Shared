// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Worlds;

/// <summary>How closely a matching catalog entry's own name answers a search, best first.</summary>
/// <remarks>
///     The ranks of <see cref="WorldCatalogSearchOrder" />: a lower value lists first. Every comparison is the
///     filter's own (<see cref="WorldCatalogFilter.IsMatch" />): ordinal, ignoring case, culture-invariant. The query
///     is compared as its terms joined by single spaces, so white space in the typed query never decides a rank.
/// </remarks>
internal enum WorldCatalogMatchRank : byte
{
    /// <summary>The trimmed label is the query.</summary>
    ExactName = 0,

    /// <summary>The trimmed label starts with the query.</summary>
    NamePrefix = 1,

    /// <summary>Every term of the query occurs in the label, in any order.</summary>
    NameContains = 2,

    /// <summary>At least one term occurs only in the detail.</summary>
    Detail = 3
}
