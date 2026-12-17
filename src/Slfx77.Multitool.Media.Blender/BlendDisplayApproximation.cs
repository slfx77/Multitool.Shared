// SPDX-License-Identifier: 0BSD

using System.Collections.Concurrent;
using System.Globalization;
using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>
///     Chooses how the importer draws an affine render-state blend in display space and what error it reports
///     (display-blend design 4.2, with the probe's set B and the challenge's corrections).
/// </summary>
/// <remarks>
///     <para>
///         Gamebryo writes <c>clamp(k0 + k1 · Cd)</c> per channel on display-encoded values, k0 the source term and k1 the
///         destination factor, both the compiled polynomials of <see cref="BlendGraphCompiler" /> evaluated on the display
///         source.
///         Blender composites <c>E + T · lin(Cd)</c> in scene-linear light and cannot read the destination, so the
///         importer draws
///         a fit of E and T per channel from display-space k0 and k1.
///     </para>
///     <para>
///         The color equation's RGB terms are classified in this order. <b>Exact</b>: every component has T identically 0,
///         or E identically 0 and T identically 1. Otherwise the three components must share one pair of terms, which is
///         then
///         <b>over</b> (E = S·Sa, T = 1 - Sa), <b>additive</b> (T identically 1, E nonnegative over the domain),
///         <b>multiplicative</b> (E identically 0, T within [0, 1]) or one of the two tabulated FNV "other" pairs
///         (SRC_COLOR/SRC_COLOR, SRC_ALPHA/SRC_COLOR). Additive and multiplicative bounds are family bounds: the additive
///         target
///         depends only on k0 and every k0 at or above one draws exactly, the multiplicative one only on k1 in [0, 1], so
///         one
///         pinned bound is sound for every equation of the family. Anything else, including RGB components that differ, is
///         untabulated: each fit of <see cref="BlendDisplayConstants.UntabulatedCandidates" /> is measured at plan time by
///         <see cref="BlendDisplayBound" /> over each distinct component (the design's grid routine plus the 0.05/255
///         margin), and
///         the equation draws the candidate with the smallest such bound, an equal bound keeping the earlier candidate;
///         the row
///         states the bound as grid-measured. No FNV producer in the slice-10 census emits an untabulated equation, but
///         BMT's
///         NIF reader serves every Gamebryo title.
///     </para>
///     <para>
///         <c>SceneBlendEquation.Clamp</c> does not change the classification (CHALLENGE item 8). The bounds compare the
///         displayed value, and a display clips every stored value to [0, 1], so a single blended layer over a displayed
///         destination shows the same image whether the target clamps or not. What an unclamped target changes, the
///         out-of-range
///         value a later blend reads, is outside the single-layer bound exactly as stacked layers are; the row says so
///         (<see cref="BlendDisplayConstants.UnclampedTargetModel" />). The fits saturate the source as the HDR-off 8-bit
///         target
///         does. FNV's NIF reader always sets Clamp.
///     </para>
///     <para>
///         Lit curves: over, SRC_ALPHA/ONE and ONE/ONE are tabulated by exact terms from set B, and replace (ONE/ZERO) is
///         exact. Every other lit-scaled equation (the source term the lit color times one factor
///         <c>s(As) = m0 + m1 As</c> for R,
///         G and B, within [0, 2] and not identically zero, beside a transmission <c>t(As) = t0 + t1 As</c> that reads
///         only the
///         source alpha, the same for R, G and B, within [0, 1]) takes the generic linear curve <c>m = s(As)^p</c>,
///         <c>tau = t(As)^p</c> (design 3.5). The design measured p only for over and assumed 1 elsewhere, which leaves an
///         equation
///         over nothing far from Gamebryo (SRC_ALPHA/ZERO 73.2697/255 at p 1), so the exponent is chosen per equation by
///         the
///         same grid routine over the lit display color, the source alpha and the destination:
///         <see cref="LinearLitRoute" />
///         searches the exponents of <see cref="BlendDisplayConstants.LitExponentCoarse" />, then refines, and keeps the
///         smallest
///         lit bound (SRC_ALPHA/ZERO 6.9032/255 at p 2.07); p 1 stays a candidate and wins ties. Only an equation whose
///         terms do
///         not factor that way has no lit route: a lit surface under it draws the unlit color through the fit, and the
///         admission
///         reports it.
///     </para>
///     <para>Results are memoized per color equation in a process-wide dictionary; the classification is pure.</para>
/// </remarks>
internal static class BlendDisplayApproximation
{
    /// <summary>The recipes already classified, per color equation (record equality).</summary>
    private static readonly ConcurrentDictionary<SceneBlendEquation, BlendDisplayRecipe> Memo = new();

    /// <summary>The term identically one: a ONE factor on the destination.</summary>
    private static readonly BlendGraphTerm UnitTerm = new(1, 0, 0, 0, 0);

    /// <summary>The source itself: a ONE factor on the source (E = S), or SRC_COLOR on the destination (T = S).</summary>
    private static readonly BlendGraphTerm SourceTerm = new(0, 1, 0, 0, 0);

    /// <summary>The source squared: a SRC_COLOR factor on the source (E = S·S).</summary>
    private static readonly BlendGraphTerm SourceSquaredTerm = new(0, 0, 0, 1, 0);

    /// <summary>The source times its alpha: a SRC_ALPHA factor on the source (E = S·Sa).</summary>
    private static readonly BlendGraphTerm SourceAlphaTerm = new(0, 0, 0, 0, 1);

    /// <summary>One minus the source alpha: an INV_SRC_ALPHA factor on the destination (T = 1 - Sa).</summary>
    private static readonly BlendGraphTerm InverseAlphaTerm = new(1, 0, -1, 0, 0);

    /// <summary>The display recipe of an affine color equation, memoized per equation.</summary>
    /// <param name="colorEquation">The color equation the terms were compiled from; the memo key.</param>
    /// <param name="emission">The compiled source terms, at least the three RGB components.</param>
    /// <param name="transmission">The compiled destination factors, at least the three RGB components.</param>
    /// <returns>The family, the fit, its bound and the lit curve.</returns>
    /// <exception cref="ArgumentNullException">An argument is null.</exception>
    /// <exception cref="ArgumentException">Fewer than three components are supplied.</exception>
    public static BlendDisplayRecipe For(SceneBlendEquation colorEquation, IReadOnlyList<BlendGraphTerm> emission,
        IReadOnlyList<BlendGraphTerm> transmission)
    {
        ArgumentNullException.ThrowIfNull(colorEquation);
        ArgumentNullException.ThrowIfNull(emission);
        ArgumentNullException.ThrowIfNull(transmission);
        if (emission.Count < 3 || transmission.Count < 3)
        {
            throw new ArgumentException("The display recipe needs the three RGB components.", nameof(emission));
        }

        return Memo.GetOrAdd(colorEquation, static (_, terms) => Classify(terms.Emission, terms.Transmission),
            (Emission: emission, Transmission: transmission));
    }

    /// <summary>Classifies the RGB terms without the memo (see the class remarks for the order).</summary>
    /// <param name="emission">The compiled source terms, at least the three RGB components.</param>
    /// <param name="transmission">The compiled destination factors, at least the three RGB components.</param>
    /// <returns>The display recipe.</returns>
    internal static BlendDisplayRecipe Classify(IReadOnlyList<BlendGraphTerm> emission,
        IReadOnlyList<BlendGraphTerm> transmission)
    {
        var recipe = ClassifyFit(emission, transmission);
        return recipe.Lit is null ? recipe with { Lit = LinearLitRoute(emission, transmission) } : recipe;
    }

    /// <summary>
    ///     The family, fit and bound, with the lit curve only where it is tabulated (over, SRC_ALPHA/ONE, ONE/ONE,
    ///     replace).
    /// </summary>
    /// <param name="emission">The compiled source terms.</param>
    /// <param name="transmission">The compiled destination factors.</param>
    /// <returns>The recipe before the generic lit route is considered.</returns>
    private static BlendDisplayRecipe ClassifyFit(IReadOnlyList<BlendGraphTerm> emission,
        IReadOnlyList<BlendGraphTerm> transmission)
    {
        if (Enumerable.Range(0, 3).All(c => IsExact(emission[c], transmission[c])))
        {
            var replace = Enumerable.Range(0, 3)
                .All(c => emission[c] == SourceTerm && transmission[c] == BlendGraphTerm.Zero);
            return new BlendDisplayRecipe(BlendDisplayFamily.Exact, BlendDisplayFit.Exact, 0,
                BlendDisplayBoundKind.Exact, null,
                replace ? BlendDisplayConstants.LitReplace : null);
        }

        var e = emission[0];
        var t = transmission[0];
        var shared = Enumerable.Range(1, 2).All(c => emission[c] == e && transmission[c] == t);
        return (shared ? SharedTerms(e, t) : null) ?? Untabulated(emission, transmission);
    }

    /// <summary>
    ///     The tabulated recipe of one pair of terms shared by R, G and B, or null when no family or tabulated pair
    ///     matches.
    /// </summary>
    /// <param name="e">The shared source term.</param>
    /// <param name="t">The shared destination factor.</param>
    /// <returns>The recipe, or null.</returns>
    private static BlendDisplayRecipe? SharedTerms(BlendGraphTerm e, BlendGraphTerm t)
    {
        if (e == SourceAlphaTerm && t == InverseAlphaTerm)
        {
            return Tabulated(BlendDisplayConstants.Over, BlendDisplayConstants.LitOver);
        }

        if (t == UnitTerm && e.ColorRange().Minimum >= 0)
        {
            return Tabulated(BlendDisplayConstants.Additive, AdditiveLit(e));
        }

        if (e == BlendGraphTerm.Zero && t.ColorRange() is (>= 0, <= 1))
        {
            return Tabulated(BlendDisplayConstants.Multiplicative, null);
        }

        if (e == SourceSquaredTerm && t == SourceTerm)
        {
            return Tabulated(BlendDisplayConstants.SourceColorSourceColor, null);
        }

        if (e == SourceAlphaTerm && t == SourceTerm)
        {
            return Tabulated(BlendDisplayConstants.SourceAlphaSourceColor, null);
        }

        return null;
    }

    /// <summary>
    ///     The tabulated lit curve of an additive source term: SRC_ALPHA/ONE and ONE/ONE; null for any other (which
    ///     may still take the generic linear route).
    /// </summary>
    /// <param name="e">The additive equation's source term.</param>
    /// <returns>The curve, or null.</returns>
    private static BlendDisplayLitCurve? AdditiveLit(BlendGraphTerm e)
    {
        if (e == SourceAlphaTerm)
        {
            return BlendDisplayConstants.LitSourceAlphaOne;
        }

        return e == SourceTerm ? BlendDisplayConstants.LitOneOne : null;
    }

    /// <summary>
    ///     Whether one component's display result is affine in the linear destination: T identically zero (then
    ///     <c>E = lin(clamp(k0))</c> is the whole result), or E identically zero and T identically one (the destination
    ///     passes).
    /// </summary>
    /// <param name="emission">The component's source term.</param>
    /// <param name="transmission">The component's destination factor.</param>
    /// <returns>True when the exact fit reproduces the component.</returns>
    private static bool IsExact(BlendGraphTerm emission, BlendGraphTerm transmission)
    {
        return transmission == BlendGraphTerm.Zero || (emission == BlendGraphTerm.Zero && transmission == UnitTerm);
    }

    /// <summary>A tabulated recipe with its pinned bound.</summary>
    /// <param name="entry">The tabulated fit.</param>
    /// <param name="lit">The lit curve, or null.</param>
    /// <returns>The recipe.</returns>
    private static BlendDisplayRecipe Tabulated(BlendDisplayFamilyFit entry, BlendDisplayLitCurve? lit)
    {
        return new BlendDisplayRecipe(entry.Family, entry.Fit, entry.Bound, BlendDisplayBoundKind.Pinned, entry.Worst,
            lit);
    }

    /// <summary>
    ///     An untabulated equation: the candidate fit with the smallest grid-measured bound over the distinct RGB
    ///     components, an equal bound keeping the earlier candidate.
    /// </summary>
    /// <param name="emission">The compiled source terms.</param>
    /// <param name="transmission">The compiled destination factors.</param>
    /// <returns>The recipe with a grid-measured bound.</returns>
    private static BlendDisplayRecipe Untabulated(IReadOnlyList<BlendGraphTerm> emission,
        IReadOnlyList<BlendGraphTerm> transmission)
    {
        var components = Enumerable.Range(0, 3)
            .Where(component => !Enumerable.Range(0, component)
                .Any(earlier => emission[earlier] == emission[component] &&
                                transmission[earlier] == transmission[component]))
            .ToArray();
        BlendDisplayFit? chosen = null;
        var chosenBound = double.PositiveInfinity;
        var chosenWorst = string.Empty;
        foreach (var fit in BlendDisplayConstants.UntabulatedCandidates)
        {
            var bound = -1.0;
            var worst = string.Empty;
            foreach (var component in components)
            {
                var e = emission[component];
                var t = transmission[component];
                var measured = BlendDisplayBound.Measure(point => BlendDisplayBound.FitError(fit, e, t, point),
                    BlendDisplayBound.ReadsAlpha(e, t));
                if (measured.Bound <= bound)
                {
                    continue;
                }

                bound = measured.Bound;
                worst = string.Format(CultureInfo.InvariantCulture,
                    "Cs {0:0.####}, As {1:0.####}, Cd {2:0.####} on the {3} channel",
                    measured.At.SourceColor, measured.At.SourceAlpha, measured.At.Destination, "RGB"[component]);
            }

            if (bound >= chosenBound)
            {
                continue;
            }

            chosen = fit;
            chosenBound = bound;
            chosenWorst = worst;
        }

        return new BlendDisplayRecipe(BlendDisplayFamily.Other, chosen!, chosenBound,
            BlendDisplayBoundKind.GridMeasured, chosenWorst, null);
    }

    /// <summary>
    ///     The generic linear lit curve of an equation whose terms factor into a lit route (see the class remarks), with
    ///     its grid-measured lit bound; the exact replace curve when m is one and tau zero; null when no lit route exists.
    /// </summary>
    /// <remarks>
    ///     The exponent p of <c>m = (m0 + m1 As)^p</c>, <c>tau = (t0 + t1 As)^p</c> is chosen by its grid-measured lit
    ///     bound (<see cref="BlendDisplayBound.Measure" /> of <see cref="BlendDisplayLitCurve.Error" />, margin included):
    ///     every exponent of <see cref="BlendDisplayConstants.LitExponentCoarse" /> in order, then, for each step of
    ///     <see cref="BlendDisplayConstants.LitExponentRefinements" />, <see cref="BlendDisplayConstants.LitExponentReach" />
    ///     steps on each side of the best exponent so far (lower side first). An exponent outside
    ///     [<see cref="BlendDisplayConstants.LitExponentMinimum" />, <see cref="BlendDisplayConstants.LitExponentMaximum" />]
    ///     hundredths, or one that lifts m above <see cref="BlendDisplayConstants.LitFactorMaximum" />, is skipped; exponent 1
    ///     always qualifies (the factors are within the maximum). A strictly smaller bound replaces the best, so an equal
    ///     bound
    ///     keeps the earlier exponent and exponent 1 wins every tie (an equation that is ONE/ONE at an alpha end draws
    ///     m = tau = 1 there for every exponent, so its bound is flat around 1). The choice is deterministic and, with the
    ///     recipe, memoized per color equation; the numpy receipt <c>derive/review_fixes2_mirror.py</c> follows the same
    ///     search.
    /// </remarks>
    /// <param name="emission">The compiled source terms.</param>
    /// <param name="transmission">The compiled destination factors.</param>
    /// <returns>The curve, or null.</returns>
    internal static BlendDisplayLitCurve? LinearLitRoute(IReadOnlyList<BlendGraphTerm> emission,
        IReadOnlyList<BlendGraphTerm> transmission)
    {
        if (LitFactors(emission, transmission) is not { } factors)
        {
            return null;
        }

        var (m0, m1, t0, t1) = factors;
        if (m0 == 1 && m1 == 0 && t0 == 0 && t1 == 0)
        {
            return BlendDisplayConstants.LitReplace;
        }

        var e = emission[0];
        var t = transmission[0];
        var readsAlpha = BlendDisplayBound.ReadsAlpha(e, t);
        var factorMaximum = Math.Max(m0, m0 + m1);
        var chosen = -1;
        var chosenCurve = default(BlendDisplayLitCurve);
        var chosenAt = default(BlendDisplayPoint);

        // <summary>Measures an admissible lit exponent and keeps it only when its grid-measured error improves the current choice.</summary>
        // <param name="hundredths">The candidate exponent multiplied by one hundred.</param>
        // <remarks>Out-of-range exponents and excessive lit factors are skipped. Equal bounds retain the earlier candidate; an improvement replaces the curve and worst-point evidence together.</remarks>
        void Consider(int hundredths)
        {
            if (hundredths < BlendDisplayConstants.LitExponentMinimum ||
                hundredths > BlendDisplayConstants.LitExponentMaximum)
            {
                return;
            }

            var p = hundredths / 100d;
            if (Math.Pow(factorMaximum, p) > BlendDisplayConstants.LitFactorMaximum)
            {
                return;
            }

            var curve = BlendDisplayLitCurve.Linear(m0, m1, t0, t1, p, 0, string.Empty);
            var measured = BlendDisplayBound.Measure(point => curve.Error(e, t, point), readsAlpha);
            if (chosenCurve is not null && measured.Bound >= chosenCurve.Bound)
            {
                return;
            }

            chosen = hundredths;
            chosenCurve = curve with { Bound = measured.Bound };
            chosenAt = measured.At;
        }

        foreach (var hundredths in BlendDisplayConstants.LitExponentCoarse)
        {
            Consider(hundredths);
        }

        foreach (var step in BlendDisplayConstants.LitExponentRefinements)
        {
            var center = chosen;
            for (var k = -BlendDisplayConstants.LitExponentReach; k <= BlendDisplayConstants.LitExponentReach; k++)
            {
                if (k != 0)
                {
                    Consider(center + k * step);
                }
            }
        }

        return chosenCurve! with
        {
            Worst = string.Format(CultureInfo.InvariantCulture,
                "As {0:0.####}, lit display color {1:0.####}, Cd {2:0.####}",
                chosenAt.SourceAlpha, chosenAt.SourceColor, chosenAt.Destination)
        };
    }

    /// <summary>
    ///     The alpha ends (0 and 1, in that order) at which a generic lit curve's equation is ONE/ONE: m's and tau's
    ///     bases both one there, so the curve draws m = tau = 1 at that end whatever its exponent.
    /// </summary>
    /// <param name="curve">A curve of the linear form.</param>
    /// <returns>The ends, possibly none.</returns>
    /// <exception cref="ArgumentException">The curve is not of the linear form.</exception>
    internal static IReadOnlyList<double> OneOneEnds(BlendDisplayLitCurve curve)
    {
        ArgumentNullException.ThrowIfNull(curve);
        if (curve.Form != BlendDisplayLitForm.Linear || curve is not
                { M: { } m, MAlpha: { } mAlpha, Tau: { } tau, TauAlpha: { } tauAlpha })
        {
            throw new ArgumentException("Only a linear lit curve has bases to read.", nameof(curve));
        }

        var atZero = m == 1 && tau == 1;
        var atOne = m + mAlpha == 1 && tau + tauAlpha == 1;
        return (atZero, atOne) switch
        {
            (true, true) => [0d, 1d],
            (true, false) => [0d],
            (false, true) => [1d],
            _ => []
        };
    }

    /// <summary>
    ///     The coefficients of the generic lit route, <c>m(As) = m0 + m1 As</c> and <c>tau(As) = t0 + t1 As</c>, when
    ///     the terms factor that way: the source term is the lit color times one factor of the source alpha for R, G and B,
    ///     within [0, <see cref="BlendDisplayConstants.LitFactorMaximum" />] and not identically zero, and the transmission
    ///     reads only the source alpha, the same for R, G and B, within [0,
    ///     <see cref="BlendDisplayConstants.LinearLitTransmissionMaximum" />]. Both are affine in the alpha, so the alpha
    ///     endpoints bound them.
    /// </summary>
    /// <param name="emission">The compiled source terms.</param>
    /// <param name="transmission">The compiled destination factors.</param>
    /// <returns>The coefficients, or null when no lit route exists.</returns>
    internal static (double M0, double M1, double T0, double T1)? LitFactors(IReadOnlyList<BlendGraphTerm> emission,
        IReadOnlyList<BlendGraphTerm> transmission)
    {
        ArgumentNullException.ThrowIfNull(emission);
        ArgumentNullException.ThrowIfNull(transmission);
        var e = emission[0];
        var t = transmission[0];
        if (!Enumerable.Range(1, 2).All(c => emission[c] == e && transmission[c] == t))
        {
            return null;
        }

        if (e.Constant != 0 || e.SourceAlpha != 0 || e.SourceColorSquared != 0 ||
            (e.SourceColor == 0 && e.SourceColorAlpha == 0))
        {
            return null;
        }

        if (ReadsSourceColor(t))
        {
            return null;
        }

        var (m0, m1, t0, t1) = (e.SourceColor, e.SourceColorAlpha, t.Constant, t.SourceAlpha);
        if (Math.Min(m0, m0 + m1) < 0 || Math.Max(m0, m0 + m1) > BlendDisplayConstants.LitFactorMaximum)
        {
            return null;
        }

        if (Math.Min(t0, t0 + t1) < 0 ||
            Math.Max(t0, t0 + t1) > BlendDisplayConstants.LinearLitTransmissionMaximum)
        {
            return null;
        }

        return (m0, m1, t0, t1);
    }

    /// <summary>
    ///     Whether a destination factor reads the source color (and so, on a lit surface, the lit color Blender
    ///     cannot read from a closure).
    /// </summary>
    /// <param name="term">The compiled destination factor.</param>
    /// <returns>True when a source-color coefficient is nonzero.</returns>
    internal static bool ReadsSourceColor(BlendGraphTerm term)
    {
        return term.SourceColor != 0 || term.SourceColorSquared != 0 || term.SourceColorAlpha != 0;
    }
}
