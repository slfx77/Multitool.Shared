// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Media.Blender;

/// <summary>The display-blend tokens the package writes and the text the fidelity rows carry, in one place.</summary>
/// <remarks>
///     The tokens are the names <c>display_blend_constants.json</c>, <c>display_blend_math</c> and
///     <c>Python/import_model.py</c> read; the row text states the fit, the bound with its provenance and the inferred
///     framebuffer model (<see cref="BlendDisplayConstants.FramebufferModel" />).
/// </remarks>
internal static class BlendDisplayText
{
    /// <summary>The package token of a family.</summary>
    /// <param name="family">The family.</param>
    /// <returns><c>exact</c>, <c>additive</c>, <c>multiplicative</c>, <c>over</c> or <c>other</c>.</returns>
    public static string FamilyToken(BlendDisplayFamily family)
    {
        return family switch
        {
            BlendDisplayFamily.Exact => "exact",
            BlendDisplayFamily.Additive => "additive",
            BlendDisplayFamily.Multiplicative => "multiplicative",
            BlendDisplayFamily.Over => "over",
            _ => "other"
        };
    }

    /// <summary>The package token of a fit form.</summary>
    /// <param name="kind">The form.</param>
    /// <returns><c>exact</c>, <c>one</c>, <c>two</c> or <c>anchored</c>.</returns>
    public static string FitToken(BlendDisplayFitKind kind)
    {
        return kind switch
        {
            BlendDisplayFitKind.Exact => "exact",
            BlendDisplayFitKind.OneNode => "one",
            BlendDisplayFitKind.TwoNode => "two",
            _ => "anchored"
        };
    }

    /// <summary>The package token of a lit-curve form.</summary>
    /// <param name="form">The form.</param>
    /// <returns><c>power</c>, <c>scaled-power</c>, <c>constant</c> or <c>linear</c>.</returns>
    public static string LitToken(BlendDisplayLitForm form)
    {
        return form switch
        {
            BlendDisplayLitForm.Power => "power",
            BlendDisplayLitForm.ScaledPower => "scaled-power",
            BlendDisplayLitForm.Linear => "linear",
            _ => "constant"
        };
    }

    /// <summary>Describes a fit's form and parameters.</summary>
    /// <param name="fit">The fit.</param>
    /// <returns>The description.</returns>
    public static string Fit(BlendDisplayFit fit)
    {
        ArgumentNullException.ThrowIfNull(fit);
        return fit.Kind switch
        {
            BlendDisplayFitKind.Exact => "E = lin(clamp(k0)), T = k1",
            BlendDisplayFitKind.OneNode => F($"one node at Cd {fit.Xa:R} with T = 1"),
            BlendDisplayFitKind.TwoNode => F(
                $"two nodes at Cd {fit.X1:R} and {fit.X2:R}, T clamped to [0, {fit.Tmax:R}]"),
            _ => F(
                $"anchored nodes: Cd {fit.X1:R}, and a second node {fit.Frac:R} of the way from it to the saturation point (1 - k0) / k1, at most {fit.X2:R} and at least {fit.Guard:R} above the first; T clamped to [0, {fit.Tmax:R}]")
        };
    }

    /// <summary>Describes a lit curve's m(As) and tau(As).</summary>
    /// <param name="lit">The curve.</param>
    /// <returns>The description.</returns>
    public static string Lit(BlendDisplayLitCurve lit)
    {
        ArgumentNullException.ThrowIfNull(lit);
        return lit.Form switch
        {
            BlendDisplayLitForm.Power => F($"m = As^{lit.P:R}, tau = (1 - As)^{lit.P:R}"),
            BlendDisplayLitForm.ScaledPower => F(
                $"m = min({lit.Mmax:R}, {lit.S:R} As^{lit.P:R}), tau = min({lit.Tmax:R}, 1 + {lit.Q:R} As^{lit.R:R})"),
            BlendDisplayLitForm.Linear => F(
                $"m = ({lit.M:R} + {lit.MAlpha:R} As)^{lit.P:R}, tau = ({lit.Tau:R} + {lit.TauAlpha:R} As)^{lit.P:R} (the generic lit route: the equation's own source scale and source-alpha transmission raised to the exponent {lit.P:R}, chosen by a coarse search over 0.5 to 3 in steps of 0.25 and a local refinement to hundredths, keeping the smallest grid-measured lit bound, and never an exponent that lifts m above 2)"),
            _ => F($"m = {lit.M:R}, tau = {lit.Tau:R}")
        };
    }

    /// <summary>The description of a render-state blend row.</summary>
    /// <param name="equations">The declared equations, as the admission describes them.</param>
    /// <param name="display">The display recipe.</param>
    /// <param name="clamp">
    ///     The color equation's <c>Clamp</c> flag: false states the unclamped target in place of the
    ///     clamping 8-bit framebuffer (<see cref="BlendDisplayConstants.UnclampedTargetModel" />).
    /// </param>
    /// <param name="litSurface">
    ///     Whether the material is lit: a lit surface under an equation with a lit route draws that
    ///     route, not the fit, and the row says so first.
    /// </param>
    /// <returns>The row text.</returns>
    public static string BlendRow(string equations, BlendDisplayRecipe display, bool clamp, bool litSurface)
    {
        ArgumentNullException.ThrowIfNull(display);
        var model = Model(clamp);
        var lit = litSurface && display.Lit is { } curve
            ? F(
                $"This lit surface draws the lit route instead of the display fit this row describes ({Lit(curve)}, with a lit display error bound of {Bound(curve.Bound)} relative to Blender's own lit color{(curve.Bound != 0 ? ", reported in renderState/blend/lighting" : ", exact by construction")}); the fit is the one the package records for the equation, which an unlit surface draws. ")
            : string.Empty;
        if (display.BoundKind == BlendDisplayBoundKind.Exact)
        {
            return F(
                $"{lit}Gamebryo's display-space result for {equations} is affine in the linear destination, so the exact display fit ({Fit(display.Fit)}, with k0 the source term and k1 the destination factor on display-encoded values) reproduces it. {model} The exact equations stay in mt_render_state.");
        }

        return F(
            $"{lit}Blender composites E + T*Cd in scene-linear light and cannot read the destination, while the source blends display-encoded values. The {FamilyToken(display.Family)} display fit for {equations} ({Fit(display.Fit)}) has a display error bound of {Bound(display.Bound)} ({Source(display.BoundKind, "the fit")}); {Where(display.BoundKind)} {display.Worst}. {model} The exact equations stay in mt_render_state.");
    }

    /// <summary>The description of a lit-route row.</summary>
    /// <param name="lit">The lit curve.</param>
    /// <param name="clamp">The color equation's <c>Clamp</c> flag (see <see cref="BlendRow" />).</param>
    /// <returns>The row text.</returns>
    public static string LitRow(BlendDisplayLitCurve lit, bool clamp)
    {
        ArgumentNullException.ThrowIfNull(lit);
        return F(
            $"The lit route draws E = m(As) times the lit closure (Mix Shader factors min(m, 1) and clamp(m - 1, 0, 1), so m reaches 2) plus a Transparent BSDF of tau(As), both blind to the lit color: {Lit(lit)}. Against Gamebryo blending the lit display color, its display error bound is {Bound(lit.Bound)} ({Source(lit.BoundKind, "the curve")}, over every lit display color in [0, 1]), relative to Blender's own lit color; {Where(lit.BoundKind)} {lit.Worst}.{TransmissionAboveOne(lit)} {Model(clamp)}");
    }

    /// <summary>
    ///     What a generic lit curve whose transmission reaches one does not search (review fixes 2, finding 4): the
    ///     route keeps tau within [0, <see cref="BlendDisplayConstants.LinearLitTransmissionMaximum" />], while the tabulated
    ///     ONE/ONE curve (<see cref="BlendDisplayConstants.LitOneOne" />) lowers its bound with a transmission above one. At
    ///     an
    ///     alpha end where the equation is ONE/ONE the generic route draws m = tau = 1 whatever its exponent, so it does not
    ///     reach that curve's bound there. Empty for any other curve, and whenever the tabulated ONE/ONE curve itself keeps
    ///     tau within one or is no better (set K's m = tau = 1 under owner decision D1).
    /// </summary>
    /// <param name="lit">The lit curve.</param>
    /// <returns>The sentences, each with a leading space, or empty.</returns>
    private static string TransmissionAboveOne(BlendDisplayLitCurve lit)
    {
        var oneOne = BlendDisplayConstants.LitOneOne;
        if (lit.Form != BlendDisplayLitForm.Linear || lit is not { Tau: { } tau, TauAlpha: { } tauAlpha }
                                                   || Math.Max(tau, tau + tauAlpha) <
                                                   BlendDisplayConstants.LinearLitTransmissionMaximum
                                                   || oneOne.Tau is not { } oneOneTau ||
                                                   oneOneTau <= BlendDisplayConstants.LinearLitTransmissionMaximum ||
                                                   oneOne.Bound >= lit.Bound)
        {
            return string.Empty;
        }

        var text = F(
            $" The generic route keeps its transmission within [0, {BlendDisplayConstants.LinearLitTransmissionMaximum:R}] and does not search one above it, which can lower a lit bound where the transmission reaches one (the tabulated ONE/ONE lit curve reaches {Bound(oneOne.Bound)} with m = tau = {oneOneTau:R}).");
        foreach (var end in BlendDisplayApproximation.OneOneEnds(lit))
        {
            text += F(
                $" At As {end:R} this equation is ONE/ONE, where the generic route draws m = tau = 1 whatever its exponent, so it does not reach the tabulated ONE/ONE curve's {Bound(oneOne.Bound)} there.");
        }

        return text;
    }

    /// <summary>Where a bound comes from, for the row text.</summary>
    /// <param name="kind">The bound kind.</param>
    /// <param name="subject">What was measured (<c>the fit</c> or <c>the curve</c>).</param>
    /// <returns>The provenance clause.</returns>
    private static string Source(BlendDisplayBoundKind kind, string subject)
    {
        return kind == BlendDisplayBoundKind.Pinned
            ? "the seeded supremum of the display-blend derivation plus a 0.05/255 margin, pinned from display_blend_constants.json set B"
            : F(
                $"grid-measured at plan time: the grid maximum of a base grid refined three times around its 64 worst cells, plus a 0.05/255 margin; the grid is not seeded at {subject}'s non-smooth loci");
    }

    /// <summary>
    ///     The clause that introduces where a bound was found: a supremum for a pinned bound, the grid maximum for a
    ///     grid-measured one.
    /// </summary>
    /// <param name="kind">The bound kind.</param>
    /// <returns>The clause, ending before the locus.</returns>
    private static string Where(BlendDisplayBoundKind kind)
    {
        return kind == BlendDisplayBoundKind.Pinned
            ? "the supremum was found at"
            : "the largest grid error was found at";
    }

    /// <summary>The framebuffer sentence of a row.</summary>
    /// <param name="clamp">The color equation's <c>Clamp</c> flag.</param>
    /// <returns>
    ///     <see cref="BlendDisplayConstants.FramebufferModel" />, or <see cref="BlendDisplayConstants.UnclampedTargetModel" />
    ///     for an unclamped target.
    /// </returns>
    private static string Model(bool clamp)
    {
        return clamp ? BlendDisplayConstants.FramebufferModel : BlendDisplayConstants.UnclampedTargetModel;
    }

    /// <summary>A normalized bound in eight-bit steps, to 4 decimals.</summary>
    /// <param name="bound">The bound in normalized [0, 1] units.</param>
    /// <returns>For example <c>14.1854/255</c>.</returns>
    public static string Bound(double bound)
    {
        return F($"{bound * 255:0.0000}/255");
    }

    /// <summary>Formats invariantly.</summary>
    /// <param name="text">The interpolated text.</param>
    /// <returns>The invariant string.</returns>
    private static string F(FormattableString text)
    {
        return FormattableString.Invariant(text);
    }
}
