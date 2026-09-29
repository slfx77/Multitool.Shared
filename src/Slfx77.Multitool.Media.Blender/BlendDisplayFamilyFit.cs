// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Media.Blender;

/// <summary>A tabulated display-blend fit with its pinned bound: one per family, or one per tabulated "other" pair.</summary>
/// <param name="Family">The family the fit serves.</param>
/// <param name="Fit">The per-channel fit.</param>
/// <param name="Bound">
///     The pinned display error bound per channel in normalized [0, 1] units (the seeded supremum plus a
///     0.05/255 margin).
/// </param>
/// <param name="Worst">Where the seeded supremum was found, as text for the fidelity row.</param>
internal sealed record BlendDisplayFamilyFit(
    BlendDisplayFamily Family,
    BlendDisplayFit Fit,
    double Bound,
    string Worst);
