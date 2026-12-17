// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Models;

/// <summary>Declares whether a retained Granny control owns its exact source knot.</summary>
public enum SceneGrannyKnotSelection
{
    /// <summary>Selects the first strictly later knot, or the final control when none follows; the legacy default.</summary>
    FirstAfter,

    /// <summary>
    ///     Selects the first knot equal to or later than the sample, or the final control when none qualifies.
    ///     Equal-knot runs retain their first control at the exact knot. Supported only for degree zero.
    /// </summary>
    FirstAtOrAfter
}
