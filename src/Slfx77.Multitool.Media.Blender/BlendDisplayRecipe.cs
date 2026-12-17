// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>How the importer draws one affine render-state blend in display space, and the error the fidelity row reports.</summary>
/// <param name="Family">The equation's display-blend family.</param>
/// <param name="Fit">The per-channel fit the importer draws for an unlit surface (and for a lit one without a lit route).</param>
/// <param name="Bound">
///     The display error bound per channel in normalized [0, 1] units: zero for an exact fit, otherwise the
///     seeded supremum (pinned) or the largest grid error (grid-measured) plus a 0.05/255 margin.
/// </param>
/// <param name="BoundKind">Where <paramref name="Bound" /> comes from.</param>
/// <param name="Worst">
///     Where the bound was found (the supremum, or the largest grid error), as text for the fidelity row;
///     null for an exact fit.
/// </param>
/// <param name="Lit">
///     The lit-route curve a lit surface draws (tabulated, or the generic linear curve), or null when the
///     equation's terms admit no lit route.
/// </param>
/// <remarks>Record equality compares every drawn parameter, which is what the package request checks against the plan.</remarks>
internal sealed record BlendDisplayRecipe(
    BlendDisplayFamily Family,
    BlendDisplayFit Fit,
    double Bound,
    BlendDisplayBoundKind BoundKind,
    string? Worst,
    BlendDisplayLitCurve? Lit)
{
    /// <summary>
    ///     The outcome the fidelity row takes: Exact for an exact fit, Approximated within one eight-bit step,
    ///     otherwise Degraded.
    /// </summary>
    public ModelFidelityOutcome Outcome => BoundKind == BlendDisplayBoundKind.Exact ? ModelFidelityOutcome.Exact
        : Bound <= BlendFidelityBounds.ColorMaximum ? ModelFidelityOutcome.Approximated : ModelFidelityOutcome.Degraded;

    /// <summary>The reason code the fidelity row takes for <see cref="Outcome" />.</summary>
    public string ReasonCode => Outcome switch
    {
        ModelFidelityOutcome.Exact => BlendReasonCodes.BlendDisplayExact,
        ModelFidelityOutcome.Approximated => BlendReasonCodes.BlendDisplayApproximated,
        _ => BlendReasonCodes.BlendDisplayDegraded
    };
}
