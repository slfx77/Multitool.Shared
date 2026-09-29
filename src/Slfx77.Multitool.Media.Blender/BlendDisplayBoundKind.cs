// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Media.Blender;

/// <summary>Where a display-blend error bound comes from.</summary>
internal enum BlendDisplayBoundKind
{
    /// <summary>Zero by construction: the fit reproduces the display result exactly.</summary>
    Exact,

    /// <summary>
    ///     A tabulated family or pair: the seeded supremum of the probe derivation plus a 0.05/255 margin, pinned from
    ///     <c>display_blend_constants.json</c>.
    /// </summary>
    Pinned,

    /// <summary>
    ///     An untabulated equation, or the generic linear lit curve: measured at plan time by the design's grid routine
    ///     (base grid and three nested refinements of its 64 worst cells) plus a 0.05/255 margin, not seeded at the fit's
    ///     non-smooth loci; the value is the largest grid error found, not a supremum.
    /// </summary>
    GridMeasured
}
