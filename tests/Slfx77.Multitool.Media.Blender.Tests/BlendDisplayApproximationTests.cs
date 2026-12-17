// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Xunit;
using static Slfx77.Multitool.Media.Blender.Tests.BlendTestDocuments;

namespace Slfx77.Multitool.Media.Blender.Tests;

/// <summary>The display-space blend fits and their bounds (display-blend design 6.1 with the challenge's corrected pins).</summary>
/// <remarks>
///     Every expected number is external: the pins, fits and arg-max points of BMT
///     <c>tools/scripts/gate1a/blender/display_blend_constants.json</c> (set B, BMT <c>79b6a95e</c>), the hand vectors and
///     the routine outputs of <c>TestOutput/gap-impl-20260927/display-blend/derive/csharp_mirror.json</c> (computed with
///     the
///     committed <c>display_blend_math</c> and a numpy mirror of the grid routine that reproduces the design routine's
///     unseeded set-A values to 1e-4/255), the untabulated candidates of <c>derive/review_fixes_mirror.json</c> (the same
///     mirror), and the generic lit curves' chosen exponents and bounds of <c>derive/review_fixes2_mirror.json</c> (the
///     same
///     mirror, running the C# exponent search). Nothing expected here is recomputed by the code under test.
/// </remarks>
public sealed class BlendDisplayApproximationTests
{
    private const double PinTolerance255 = 0.01;
    private const double Margin255 = 0.05;

    private static readonly Dictionary<string, SceneBlendTerm> NifFactors = new(StringComparer.Ordinal)
    {
        ["ONE"] = Term(1, 0, SceneBlendInput.Zero),
        ["ZERO"] = Term(0, 0, SceneBlendInput.Zero),
        ["SRC_COLOR"] = Term(0, 1, SceneBlendInput.SourceColor),
        ["INV_SRC_COLOR"] = Term(1, -1, SceneBlendInput.SourceColor),
        ["SRC_ALPHA"] = Term(0, 1, SceneBlendInput.SourceAlpha),
        ["INV_SRC_ALPHA"] = Term(1, -1, SceneBlendInput.SourceAlpha)
    };

    /// <summary>The 11 FNV pairs map to their family, set-B fit and pin (display_blend_constants.json sets.B.pairs).</summary>
    /// <param name="pair">The NIF source/destination factors.</param>
    /// <param name="family">The expected family token.</param>
    /// <param name="kind">The expected fit token.</param>
    /// <param name="x1">The expected first node, or NaN for none.</param>
    /// <param name="x2">The expected second node or cap, or NaN.</param>
    /// <param name="tmax">The expected tmax, or NaN.</param>
    /// <param name="frac">The expected anchor fraction, or NaN.</param>
    /// <param name="pin255">The expected pin in eight-bit steps.</param>
    [Theory]
    [InlineData("SRC_ALPHA/INV_SRC_ALPHA", "over", "anchored", 0.1004, 0.7991, 1.25, 0.6905, 14.1854)]
    [InlineData("SRC_ALPHA/ONE", "additive", "anchored", 0.0512, 0.5928, 8d, 0.6925, 13.1153)]
    [InlineData("ZERO/SRC_COLOR", "multiplicative", "anchored", 0.0625, 0.7261, 1d, 0.2741, 4.1849)]
    [InlineData("ONE/ONE", "additive", "anchored", 0.0512, 0.5928, 8d, 0.6925, 13.1153)]
    [InlineData("ONE/ZERO", "exact", "exact", double.NaN, double.NaN, double.NaN, double.NaN, 0d)]
    [InlineData("SRC_COLOR/ONE", "additive", "anchored", 0.0512, 0.5928, 8d, 0.6925, 13.1153)]
    [InlineData("ZERO/INV_SRC_ALPHA", "multiplicative", "anchored", 0.0625, 0.7261, 1d, 0.2741, 4.1849)]
    [InlineData("SRC_COLOR/SRC_COLOR", "other", "anchored", 0.0642, 0.7712, 8d, 0.6791, 15.9039)]
    [InlineData("SRC_ALPHA/SRC_COLOR", "other", "anchored", 0.0631, 0.7863, 8d, 0.6794, 16.1405)]
    [InlineData("SRC_COLOR/ZERO", "exact", "exact", double.NaN, double.NaN, double.NaN, double.NaN, 0d)]
    [InlineData("ZERO/ZERO", "exact", "exact", double.NaN, double.NaN, double.NaN, double.NaN, 0d)]
    public void FnvPairsTakeTheirFamilyFitAndPin(string pair, string family, string kind, double x1, double x2,
        double tmax,
        double frac, double pin255)
    {
        var display = Display(pair);
        Assert.Equal(family, BlendDisplayText.FamilyToken(display.Family));
        Assert.Equal(kind, BlendDisplayText.FitToken(display.Fit.Kind));
        Assert.Equal(Optional(x1), display.Fit.X1);
        Assert.Equal(Optional(x2), display.Fit.X2);
        Assert.Equal(Optional(tmax), display.Fit.Tmax);
        Assert.Equal(Optional(frac), display.Fit.Frac);
        Assert.Equal(kind == "anchored" ? 0.0625 : null, display.Fit.Guard);
        Assert.InRange(display.Bound * 255, pin255 - PinTolerance255, pin255 + PinTolerance255);
        Assert.Equal(pin255 == 0 ? BlendDisplayBoundKind.Exact : BlendDisplayBoundKind.Pinned, display.BoundKind);
    }

    /// <summary>
    ///     The lit curves are tabulated by exact equation (sets.B.lit, plus replace, exact by construction); every
    ///     other pair has none.
    /// </summary>
    [Fact]
    public void LitCurvesAreTabulatedByEquation()
    {
        var over = Display("SRC_ALPHA/INV_SRC_ALPHA").Lit!;
        Assert.Equal(BlendDisplayLitForm.Power, over.Form);
        Assert.Equal(1.5, over.P);
        Assert.InRange(over.Bound * 255, 36.4189 - PinTolerance255, 36.4189 + PinTolerance255);
        var additive = Display("SRC_ALPHA/ONE").Lit!;
        Assert.Equal((BlendDisplayLitForm.ScaledPower, 1.44203, 1.86099, 2d, 0.56066, 1d, 8d),
            (additive.Form, additive.S!.Value, additive.P!.Value, additive.Mmax!.Value, additive.Q!.Value,
                additive.R!.Value, additive.Tmax!.Value));
        Assert.InRange(additive.Bound * 255, 45.5909 - PinTolerance255, 45.5909 + PinTolerance255);
        var oneOne = Display("ONE/ONE").Lit!;
        Assert.Equal((BlendDisplayLitForm.Constant, 1.5284, 1.5284), (oneOne.Form, oneOne.M!.Value, oneOne.Tau!.Value));
        Assert.InRange(oneOne.Bound * 255, 43.637 - PinTolerance255, 43.637 + PinTolerance255);
        var replace = Display("ONE/ZERO").Lit!;
        Assert.Equal((BlendDisplayLitForm.Constant, 1d, 0d, 0d),
            (replace.Form, replace.M!.Value, replace.Tau!.Value, replace.Bound));
        Assert.Equal(BlendDisplayBoundKind.Exact, replace.BoundKind);
        foreach (var tabulated in new[] { over, additive, oneOne })
        {
            Assert.Equal(BlendDisplayBoundKind.Pinned, tabulated.BoundKind);
        }

        // no lit route: the source term vanishes (ZERO/*), is not the lit color times one factor (SRC_COLOR/*), or the
        // transmission reads the source color (SRC_ALPHA/SRC_COLOR)
        foreach (var pair in new[]
                 {
                     "ZERO/SRC_COLOR", "SRC_COLOR/ONE", "ZERO/INV_SRC_ALPHA", "SRC_COLOR/SRC_COLOR",
                     "SRC_ALPHA/SRC_COLOR", "SRC_COLOR/ZERO", "ZERO/ZERO"
                 })
        {
            Assert.Null(Display(pair).Lit);
        }
    }

    /// <summary>
    ///     Every other lit-scaled equation takes the generic linear lit route (design 3.5, m = s(As)^p, tau = t(As)^p):
    ///     the bases are the equation's own source scale and source-alpha transmission, and the exponent is the one of the
    ///     deterministic search (0.5 to 3 in hundredths) whose lit bound, grid-measured at plan time over the lit display
    ///     color,
    ///     the source alpha and the destination, is smallest (review_fixes2_mirror.json lit, to 1e-3/255; review fixes 2,
    ///     finding 4). Over nothing the exponent moves far from 1 (SRC_ALPHA/ZERO and its mirror INV_SRC_ALPHA/ZERO p 2.07 at
    ///     6.9032/255, where p 1 measured 73.2697); the mirrored over INV_SRC_ALPHA/SRC_ALPHA recovers lit over's tabulated
    ///     exponent 1.5 and its 36.4189/255; an equation that is ONE/ONE at an alpha end keeps p 1 (its bound is flat there).
    /// </summary>
    /// <param name="pair">The NIF pair.</param>
    /// <param name="m">m's base at a source alpha of zero.</param>
    /// <param name="mAlpha">The source-alpha coefficient of m's base.</param>
    /// <param name="tau">tau's base at a source alpha of zero.</param>
    /// <param name="tauAlpha">The source-alpha coefficient of tau's base.</param>
    /// <param name="p">The chosen exponent.</param>
    /// <param name="bound255">The mirror's grid bound at that exponent, margin included.</param>
    [Theory]
    [InlineData("ONE/INV_SRC_ALPHA", 1d, 0d, 1d, -1d, 1d, 80.1618)]
    [InlineData("SRC_ALPHA/ZERO", 0d, 1d, 0d, 0d, 2.07, 6.9032)]
    [InlineData("INV_SRC_ALPHA/ZERO", 1d, -1d, 0d, 0d, 2.07, 6.9032)]
    [InlineData("INV_SRC_ALPHA/SRC_ALPHA", 1d, -1d, 0d, 1d, 1.5, 36.4189)]
    [InlineData("ONE/SRC_ALPHA", 1d, 0d, 0d, 1d, 1d, 80.1618)]
    [InlineData("SRC_ALPHA/SRC_ALPHA", 0d, 1d, 0d, 1d, 1d, 80.1618)]
    [InlineData("INV_SRC_ALPHA/ONE", 1d, -1d, 1d, 0d, 1d, 80.1618)]
    public void LitScaledEquationsTakeTheGenericLinearRoute(string pair, double m, double mAlpha, double tau,
        double tauAlpha,
        double p, double bound255)
    {
        var lit = Display(pair).Lit!;
        Assert.Equal(BlendDisplayLitForm.Linear, lit.Form);
        Assert.Equal((m, mAlpha, tau, tauAlpha, p),
            (lit.M!.Value, lit.MAlpha!.Value, lit.Tau!.Value, lit.TauAlpha!.Value, lit.P!.Value));
        Assert.Equal(BlendDisplayBoundKind.GridMeasured, lit.BoundKind);
        Assert.InRange(lit.Bound * 255, bound255 - 1e-3, bound255 + 1e-3);
        Assert.Contains("lit display color", lit.Worst!, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Review fixes 2, finding 4, the control: the exponent is chosen by the grid-measured lit bound, not fixed.
    ///     On lit SRC_ALPHA/ZERO the generic curve at exponent 1 (the route before this fix) measures 73.2697/255, far above
    ///     the
    ///     chosen curve's 6.9032/255, and the coarse search's best alone (p 2.00) measures 9.5754/255, so both a fixed
    ///     exponent and a search that stopped before refining would fail the pins above. The chosen exponent is the optimum at
    ///     its resolution: its neighbors 2.06 and 2.08 measure 6.9168 and 7.0322/255 (review_fixes2_mirror.json visited). A
    ///     tie
    ///     keeps the earlier exponent: premultiplied over measures the same bound at p 1.25 as at p 1 (it is ONE/ONE at As 0,
    ///     where m = tau = 1 for every exponent), and p 1 is kept.
    /// </summary>
    [Fact]
    public void ExponentIsChosenByTheGridMeasuredLitBound()
    {
        var recipe = Compile("SRC_ALPHA/ZERO");
        var chosen = recipe.Display!.Lit!;
        foreach (var (p, measured255) in new[] { (1d, 73.2697), (2d, 9.5754), (2.06, 6.9168), (2.08, 7.0322) })
        {
            var bound = MeasureLinear(recipe, chosen, p) * 255;
            Assert.InRange(bound, measured255 - 1e-3, measured255 + 1e-3);
            Assert.True(bound > chosen.Bound * 255,
                FormattableString.Invariant(
                    $"p {p:R} measures {bound:R}, not above the chosen {chosen.Bound * 255:R}"));
        }

        Assert.True(MeasureLinear(recipe, chosen, 1) * 255 > chosen.Bound * 255 + 60);

        var premultiplied = Compile("ONE/INV_SRC_ALPHA");
        var flat = premultiplied.Display!.Lit!;
        Assert.Equal(1d, flat.P);
        Assert.InRange(MeasureLinear(premultiplied, flat, 1.25) - flat.Bound, -1e-12, 1e-12);
    }

    /// <summary>
    ///     The reviewer's failing case: a lit ONE/INV_SRC_ALPHA (premultiplied over) surface of albedo 0.8 whose lit
    ///     display color is 0.2, at As 1 over black. Gamebryo blends the lit color: 51/255. The generic lit route draws it
    ///     within its reported lit bound (exactly, here); at As 0.5 over Cd 0.5 it misses Gamebryo's 114.75 by 10.15/255,
    ///     again within the bound. Control: the unlit fallback the importer drew before this fix (the fit on the albedo) shows
    ///     204/255 and 255/255, 153 and 140.25/255 off, both beyond the lit bound, so the case discriminates the route.
    /// </summary>
    [Fact]
    public void LitPremultipliedOverIsDrawnWithinItsLitBound()
    {
        var recipe = Compile("ONE/INV_SRC_ALPHA");
        var display = recipe.Display!;
        var lit = display.Lit!;
        foreach (var (alpha, destination, gamebryo255, fallback255) in new[]
                     { (1d, 0d, 51d, 204d), (0.5, 0.5, 114.75, 255d) })
        {
            var target =
                Math.Clamp(
                    recipe.Emission[0].Evaluate(0.2, alpha) + recipe.Transmission[0].Evaluate(0.2, alpha) * destination,
                    0, 1);
            Assert.InRange(target * 255, gamebryo255 - 1e-9, gamebryo255 + 1e-9);
            var (m, tau) = lit.Terms(alpha);
            var drawn = BlendDisplaySrgb.Display(m * BlendDisplaySrgb.Decode(0.2) +
                                                 tau * BlendDisplaySrgb.Decode(destination));
            Assert.True(Math.Abs(drawn - target) <= lit.Bound,
                FormattableString.Invariant($"lit route {drawn * 255:R} against {gamebryo255:R}"));
            var (e, t) = display.Fit.Terms(recipe.Emission[0].Evaluate(0.8, alpha),
                recipe.Transmission[0].Evaluate(0.8, alpha));
            var fallback = BlendDisplaySrgb.Display(e + t * BlendDisplaySrgb.Decode(destination));
            Assert.InRange(fallback * 255, fallback255 - 1e-3, fallback255 + 1e-3);
            Assert.True(Math.Abs(fallback - target) > lit.Bound,
                FormattableString.Invariant($"fallback {fallback * 255:R} within the lit bound"));
        }
    }

    /// <summary>
    ///     No lit route where the terms do not factor into one: m outside [0, 2] (a constant source factor of 3), a
    ///     transmission above one (a constant destination factor of 2), a transmission that differs between channels, or one
    ///     that reads the source color. Control: a constant source factor of 2 beside ZERO takes the route (m 2, tau 0).
    /// </summary>
    [Fact]
    public void LitRouteNeedsTheLitForm()
    {
        var one = NifFactors["ONE"];
        Assert.Null(BlendGraphCompiler.Compile(Pair(Term(3, 0, SceneBlendInput.Zero), NifFactors["ZERO"], clamp: true))
            .Display!.Lit);
        Assert.Null(BlendGraphCompiler.Compile(Pair(one, Term(2, 0, SceneBlendInput.Zero), clamp: true)).Display!.Lit);
        var perChannel = new SceneBlendTerm(new Vector4(1, 0.5f, 0.5f, 1), Vector4.Zero);
        Assert.Null(BlendGraphCompiler.Compile(Pair(one, perChannel, clamp: true)).Display!.Lit);
        Assert.Null(BlendGraphCompiler.Compile(Pair(one, NifFactors["SRC_COLOR"], clamp: true)).Display!.Lit);
        var control = BlendGraphCompiler
            .Compile(Pair(Term(2, 0, SceneBlendInput.Zero), NifFactors["ZERO"], clamp: true)).Display!.Lit!;
        // m 2 caps the exponent at 1 (2^p above 2 is not drawable), and exponent 1 is the best of those (80.1618/255)
        Assert.Equal((BlendDisplayLitForm.Linear, 2d, 0d, 1d),
            (control.Form, control.M!.Value, control.Tau!.Value, control.P!.Value));
        Assert.InRange(control.Bound * 255, 80.1618 - 1e-3, 80.1618 + 1e-3);
    }

    /// <summary>
    ///     The C# fit reproduces the derivation's worst case: the error at each set-B arg-max equals that entry's
    ///     found255 within 1e-3/255, and stays at or below the pin. A planted change to any fit parameter moves it.
    /// </summary>
    /// <param name="pair">The pair.</param>
    /// <param name="cs">The arg-max source color.</param>
    /// <param name="alpha">The arg-max source alpha.</param>
    /// <param name="cd">The arg-max destination.</param>
    /// <param name="found255">The seeded supremum found there.</param>
    [Theory]
    [InlineData("SRC_ALPHA/INV_SRC_ALPHA", 1.0, 0.199852, 0.0, 14.1354)]
    [InlineData("SRC_ALPHA/ONE", 0.397132, 0.782142, 0.231278, 13.0653)]
    [InlineData("ZERO/SRC_COLOR", 0.476738, 1.0, 0.0, 4.1349)]
    [InlineData("ONE/ONE", 0.310613, 1.0, 0.231278, 13.0653)]
    [InlineData("SRC_COLOR/ONE", 0.557327, 1.0, 0.231279, 13.0653)]
    [InlineData("ZERO/INV_SRC_ALPHA", 0.036993, 0.523262, 0.0, 4.1349)]
    [InlineData("SRC_COLOR/SRC_COLOR", 0.968415, 1.0, 0.0, 15.8539)]
    [InlineData("SRC_ALPHA/SRC_COLOR", 1.0, 0.9369, 0.0, 16.0905)]
    public void FitReproducesTheDerivationsWorstCase(string pair, double cs, double alpha, double cd, double found255)
    {
        var recipe = Compile(pair);
        var error = BlendDisplayBound.FitError(recipe.Display!.Fit, recipe.Emission[0], recipe.Transmission[0],
            new BlendDisplayPoint(cs, alpha, cd)) * 255;
        Assert.InRange(error, found255 - 1e-3, found255 + 1e-3);
        Assert.True(error <= recipe.Display.Bound * 255);
    }

    /// <summary>
    ///     Each lit curve reproduces its derivation's worst case: the lit error at the set-B arg-max (As, lit display
    ///     color, Cd) equals found255 within 1e-3/255.
    /// </summary>
    /// <param name="pair">The pair.</param>
    /// <param name="alpha">The arg-max source alpha.</param>
    /// <param name="lit">The arg-max lit display color.</param>
    /// <param name="cd">The arg-max destination.</param>
    /// <param name="found255">The seeded supremum found there.</param>
    [Theory]
    [InlineData("SRC_ALPHA/INV_SRC_ALPHA", 0.329372, 1.0, 0.0, 36.3689)]
    [InlineData("SRC_ALPHA/ONE", 0.8065, 1.0, 0.0, 45.5409)]
    [InlineData("ONE/ONE", 1.0, 0.0, 0.829071, 43.587)]
    public void LitCurveReproducesTheDerivationsWorstCase(string pair, double alpha, double lit, double cd,
        double found255)
    {
        var curve = Display(pair).Lit!;
        var (m, tau) = curve.Terms(alpha);
        var drawn = BlendDisplaySrgb.Display(m * BlendDisplaySrgb.Decode(lit) + tau * BlendDisplaySrgb.Decode(cd));
        var target = pair switch
        {
            "SRC_ALPHA/INV_SRC_ALPHA" => alpha * lit + (1 - alpha) * cd,
            "SRC_ALPHA/ONE" => Math.Min(1, alpha * lit + cd),
            _ => Math.Min(1, lit + cd)
        };
        Assert.InRange(Math.Abs(drawn - target) * 255, found255 - 1e-3, found255 + 1e-3);
    }

    /// <summary>Hand vectors (display_blend_math, set B): E and T to 1e-6 and the drawn display value to 1e-3/255.</summary>
    /// <param name="pair">The pair.</param>
    /// <param name="csByte">The source color byte.</param>
    /// <param name="alphaByte">The source alpha byte.</param>
    /// <param name="cdByte">The destination byte.</param>
    /// <param name="emission">The expected scene-linear E.</param>
    /// <param name="transmission">The expected T.</param>
    /// <param name="drawn255">The expected drawn display value in eight-bit steps.</param>
    [Theory]
    [InlineData("SRC_ALPHA/INV_SRC_ALPHA", 204, 64, 0, 0.052544726, 0.928293777, 64.802867)]
    [InlineData("SRC_ALPHA/INV_SRC_ALPHA", 204, 64, 128, 0.052544726, 0.928293777, 137.694154)]
    [InlineData("SRC_ALPHA/INV_SRC_ALPHA", 227, 139, 255, 0.236185586, 0.75311771, 253.797204)]
    [InlineData("SRC_ALPHA/INV_SRC_ALPHA", 51, 255, 200, 0.033104767, 0d, 51.0)]
    [InlineData("SRC_ALPHA/ONE", 211, 243, 0, 0.640981349, 8d, 209.492512)]
    [InlineData("SRC_ALPHA/ONE", 128, 128, 128, 0.066393878, 2.08214758, 190.153397)]
    [InlineData("ONE/ONE", 201, 255, 0, 0.640481476, 8d, 209.419865)]
    [InlineData("ZERO/SRC_COLOR", 12, 255, 255, 0.000201733, 0.005026042, 16.111397)]
    [InlineData("ZERO/SRC_COLOR", 128, 255, 128, 0.001251373, 0.228261855, 63.525337)]
    [InlineData("SRC_COLOR/ZERO", 204, 255, 77, 0.367246468, 0d, 163.2)]
    [InlineData("SRC_COLOR/SRC_COLOR", 200, 255, 40, 0.380017824, 3.823355661, 180.836117)]
    [InlineData("SRC_ALPHA/SRC_COLOR", 255, 240, 0, 1.0, 0d, 255.0)]
    [InlineData("ZERO/INV_SRC_ALPHA", 90, 140, 200, 0.00125122, 0.180457802, 91.360386)]
    [InlineData("SRC_COLOR/ONE", 180, 255, 60, 0.245275546, 4.31287883, 177.090668)]
    public void HandVectors(string pair, int csByte, int alphaByte, int cdByte, double emission, double transmission,
        double drawn255)
    {
        var recipe = Compile(pair);
        double cs = csByte / 255d, alpha = alphaByte / 255d, cd = cdByte / 255d;
        var (e, t) = recipe.Display!.Fit.Terms(recipe.Emission[0].Evaluate(cs, alpha),
            recipe.Transmission[0].Evaluate(cs, alpha));
        Assert.InRange(e, emission - 1e-6, emission + 1e-6);
        Assert.InRange(t, transmission - 1e-6, transmission + 1e-6);
        var drawn = BlendDisplaySrgb.Display(e + t * BlendDisplaySrgb.Decode(cd)) * 255;
        Assert.InRange(drawn, drawn255 - 1e-3, drawn255 + 1e-3);
    }

    /// <summary>
    ///     Over's fully opaque and fully transparent texels are exact: at As 0 and 1, over a 1021 x 1021 (Cs, Cd)
    ///     grid, the set-B over fit misses Gamebryo by at most 1e-6/255.
    /// </summary>
    [Fact]
    public void OpaqueAndTransparentTexelsAreExact()
    {
        var recipe = Compile("SRC_ALPHA/INV_SRC_ALPHA");
        var worst = 0.0;
        foreach (var alpha in new[] { 0d, 1d })
        {
            for (var i = 0; i <= 1020; i++)
            for (var k = 0; k <= 1020; k++)
            {
                worst = Math.Max(worst, BlendDisplayBound.FitError(recipe.Display!.Fit, recipe.Emission[0],
                    recipe.Transmission[0],
                    new BlendDisplayPoint(i / 1020d, alpha, k / 1020d)));
            }
        }

        Assert.True(worst * 255 <= 1e-6, FormattableString.Invariant($"worst {worst * 255:R}/255"));
    }

    /// <summary>
    ///     Test 5, the discriminating control: the bound routine on today's LINEAR graph (E = max(sf(S) S, 0),
    ///     T = clamp(df(S)) with S = lin(Cs)) reports the display errors same-space algebra called zero and one: 73.22/255 on
    ///     SRC_ALPHA/INV_SRC_ALPHA and 80.11/255 on ONE/ONE (found values, the margin removed, within 0.05/255).
    /// </summary>
    /// <param name="pair">The pair.</param>
    /// <param name="found255">The display error of today's graph (design section 0; csharp_mirror.json today).</param>
    [Theory]
    [InlineData("SRC_ALPHA/INV_SRC_ALPHA", 73.22)]
    [InlineData("ONE/ONE", 80.11)]
    public void BoundRoutineSeesTodaysDisplayError(string pair, double found255)
    {
        var recipe = Compile(pair);
        var e = recipe.Emission[0];
        var t = recipe.Transmission[0];
        var measured = BlendDisplayBound.Measure(point =>
        {
            var source = BlendDisplaySrgb.Decode(point.SourceColor);
            var emission = Math.Max(e.Evaluate(source, point.SourceAlpha), 0);
            var transmission = Math.Clamp(t.Evaluate(source, point.SourceAlpha), 0, 1);
            var k0 = e.Evaluate(point.SourceColor, point.SourceAlpha);
            var k1 = t.Evaluate(point.SourceColor, point.SourceAlpha);
            return Math.Abs(
                BlendDisplaySrgb.Display(emission + transmission * BlendDisplaySrgb.Decode(point.Destination))
                - Math.Clamp(k0 + k1 * point.Destination, 0, 1));
        }, BlendDisplayBound.ReadsAlpha(e, t));
        Assert.InRange(measured.Found * 255, found255 - Margin255, found255 + Margin255);
        Assert.Equal(measured.Found + BlendDisplayConstants.Margin, measured.Bound);
    }

    /// <summary>
    ///     The routine never exceeds a pinned bound by more than the margin (a grid point above the seeded pin plus
    ///     the margin would mean the pin under-reports), and it measures the same fit (it lands within the margin below).
    /// </summary>
    /// <param name="pair">The pair standing for its family or tabulated fit.</param>
    /// <param name="routine255">The numpy mirror's routine output (csharp_mirror.json setB), to 1e-3/255.</param>
    [Theory]
    [InlineData("SRC_ALPHA/INV_SRC_ALPHA", 14.1854)]
    [InlineData("ONE/ONE", 13.1153)]
    [InlineData("ZERO/SRC_COLOR", 4.1849)]
    [InlineData("SRC_COLOR/SRC_COLOR", 15.8973)]
    [InlineData("SRC_ALPHA/SRC_COLOR", 16.1384)]
    public void RoutineStaysWithinTheMarginOfEachPin(string pair, double routine255)
    {
        var recipe = Compile(pair);
        var pin255 = recipe.Display!.Bound * 255;
        var measured = Measure(recipe, recipe.Display.Fit) * 255;
        Assert.True(measured <= pin255 + Margin255 + 1e-9,
            FormattableString.Invariant($"routine {measured:R} above pin {pin255:R} + margin"));
        Assert.True(measured >= pin255 - Margin255,
            FormattableString.Invariant($"routine {measured:R} far below pin {pin255:R}"));
        Assert.InRange(measured, routine255 - 1e-3, routine255 + 1e-3);
    }

    /// <summary>
    ///     Test 6, planted node shift: moving a fit's first node by 0.05 raises the routine's bound by more than
    ///     0.5/255 above the pin, so a pin checked within 0.01/255 could not survive the change.
    /// </summary>
    /// <param name="pair">The pair.</param>
    /// <param name="planted255">The numpy mirror's routine on the planted fit (csharp_mirror.json planted).</param>
    [Theory]
    [InlineData("SRC_ALPHA/INV_SRC_ALPHA", 20.1568)]
    [InlineData("ZERO/SRC_COLOR", 6.1839)]
    [InlineData("ONE/ONE", 25.8558)]
    public void PinsCanFail(string pair, double planted255)
    {
        var recipe = Compile(pair);
        var fit = recipe.Display!.Fit;
        var measured = Measure(recipe, fit with { X1 = fit.X1 + 0.05 }) * 255;
        Assert.True(measured > recipe.Display.Bound * 255 + 0.5, FormattableString.Invariant($"planted {measured:R}"));
        Assert.InRange(measured, planted255 - 1e-3, planted255 + 1e-3);
    }

    /// <summary>
    ///     Every pin is at least its one-sided closed form, computed here from the fit's own node (CHALLENGE item
    ///     1): additive anchored x1 over black, SRC_ALPHA/SRC_COLOR x1, SRC_COLOR/SRC_COLOR 1 - Cs^2 with Cs^2 + x1 Cs = 1.
    ///     The closed forms equal the constants' analyticLower255 (13.056, 16.0905, 15.8539) within 1e-3/255.
    /// </summary>
    [Fact]
    public void PinsCoverTheirClosedForms()
    {
        var additive = Display("ONE/ONE");
        Assert.InRange(additive.Fit.X1!.Value * 255, 13.056 - 1e-3, 13.056 + 1e-3);
        Assert.True(additive.Bound >= additive.Fit.X1!.Value);
        var sourceAlpha = Display("SRC_ALPHA/SRC_COLOR");
        Assert.InRange(sourceAlpha.Fit.X1!.Value * 255, 16.0905 - 1e-3, 16.0905 + 1e-3);
        Assert.True(sourceAlpha.Bound >= sourceAlpha.Fit.X1!.Value);
        var sourceColor = Display("SRC_COLOR/SRC_COLOR");
        var x1 = sourceColor.Fit.X1!.Value;
        var root = (-x1 + Math.Sqrt(x1 * x1 + 4)) / 2;
        Assert.InRange((1 - root * root) * 255, 15.8539 - 1e-3, 15.8539 + 1e-3);
        Assert.True(sourceColor.Bound >= 1 - root * root);
        Assert.True(Display("SRC_ALPHA/INV_SRC_ALPHA").Lit!.Bound * 255 >= 36.3689);
        Assert.True(Display("SRC_ALPHA/ONE").Lit!.Bound * 255 >= 45.5409);
        Assert.True(Display("ONE/ONE").Lit!.Bound * 255 >= 43.587);
    }

    /// <summary>
    ///     An affine equation outside every family and tabulated pair draws the candidate fit with the smallest
    ///     grid-measured bound (review finding 2): premultiplied over (ONE/INV_SRC_ALPHA) takes the SRC_ALPHA/SRC_COLOR fit at
    ///     16.1935/255 (review_fixes_mirror.json), where the set-A two-node fit alone measured 64.5654/255 (csharp_mirror.json
    ///     untabulated). The control measures that candidate directly, so a choice that ignored the candidates would fail.
    /// </summary>
    [Fact]
    public void UntabulatedEquationTakesTheSmallestCandidate()
    {
        var recipe = Compile("ONE/INV_SRC_ALPHA");
        var display = recipe.Display!;
        Assert.Equal(BlendDisplayFamily.Other, display.Family);
        Assert.Equal(BlendDisplayBoundKind.GridMeasured, display.BoundKind);
        Assert.Equal(BlendDisplayConstants.SourceAlphaSourceColor.Fit, display.Fit);
        Assert.InRange(display.Bound * 255, 16.1935 - 1e-3, 16.1935 + 1e-3);
        Assert.Contains("channel", display.Worst!, StringComparison.Ordinal);
        Assert.InRange(Measure(recipe, BlendDisplayConstants.UntabulatedTwoNode) * 255, 64.5654 - 1e-3, 64.5654 + 1e-3);
    }

    /// <summary>
    ///     The candidates are the set-B fits in their documented tie-breaking order, then set A's two-node fit; the
    ///     additive candidate is the set-B fit whatever owner decision D1 makes of the additive family.
    /// </summary>
    [Fact]
    public void UntabulatedCandidatesAreTheSetBFitsInOrder()
    {
        Assert.Equal(new[]
        {
            BlendDisplayConstants.Over.Fit, BlendDisplayFit.Anchored(0.0512, 0.5928, 8, 0.6925, 0.0625),
            BlendDisplayConstants.Multiplicative.Fit, BlendDisplayConstants.SourceColorSourceColor.Fit,
            BlendDisplayConstants.SourceAlphaSourceColor.Fit, BlendDisplayFit.TwoNode(0.1015, 0.7895, 1)
        }, BlendDisplayConstants.UntabulatedCandidates);
    }

    /// <summary>
    ///     RGB components that differ leave every family (a family bound holds per equation of one shape) and take
    ///     the best candidate over their distinct components (16.1397/255, review_fixes_mirror.json); components that are all
    ///     exact stay exact.
    /// </summary>
    [Fact]
    public void DifferingComponentsAreUntabulatedUnlessAllExact()
    {
        var perChannel = new SceneBlendTerm(new Vector4(1, 0.5f, 0.5f, 1), Vector4.Zero);
        var mixed = BlendGraphCompiler.Compile(Pair(NifFactors["SRC_ALPHA"], perChannel, clamp: true)).Display!;
        Assert.Equal(BlendDisplayBoundKind.GridMeasured, mixed.BoundKind);
        Assert.InRange(mixed.Bound * 255, 16.1397 - 1e-3, 16.1397 + 1e-3);
        var exact = BlendGraphCompiler.Compile(Pair(new SceneBlendTerm(new Vector4(1, 0.5f, 0.25f, 1), Vector4.Zero),
            NifFactors["ZERO"], clamp: true)).Display!;
        Assert.Equal(BlendDisplayFamily.Exact, exact.Family);
        Assert.Equal(0, exact.Bound);
    }

    /// <summary>
    ///     The Clamp flag does not change the recipe (CHALLENGE item 8): the bounds compare displayed values, which a
    ///     display clips to [0, 1] whether or not the target stores values outside it.
    /// </summary>
    /// <param name="pair">The pair.</param>
    [Theory]
    [InlineData("SRC_ALPHA/INV_SRC_ALPHA")]
    [InlineData("ONE/ONE")]
    [InlineData("ONE/ZERO")]
    public void ClampFlagDoesNotChangeTheRecipe(string pair)
    {
        Assert.Equal(Compile(pair).Display, Compile(pair, false).Display);
    }

    /// <summary>
    ///     A family bound is sound for every equation of the family: a scaled additive source (E = 0.5 S, T = 1) and
    ///     a signed multiplicative factor range inside [0, 1] take the family fit and pin. The scaled additive source has no
    ///     tabulated lit curve and takes the generic linear one (bases 0.5 and 1, exponent 1.12, grid-measured 53.7319/255
    ///     where exponent 1 measured 60.066; review_fixes2_mirror.json).
    /// </summary>
    [Fact]
    public void FamilyMembersShareTheFamilyFit()
    {
        var half = BlendGraphCompiler.Compile(Pair(Term(0.5f, 0, SceneBlendInput.Zero), NifFactors["ONE"], clamp: true))
            .Display!;
        Assert.Equal(Display("ONE/ONE").Fit, half.Fit);
        Assert.Equal(Display("ONE/ONE").Bound, half.Bound);
        Assert.Equal((BlendDisplayLitForm.Linear, 0.5, 1d, 1.12),
            (half.Lit!.Form, half.Lit.M!.Value, half.Lit.Tau!.Value, half.Lit.P!.Value));
        Assert.InRange(half.Lit.Bound * 255, 53.7319 - 1e-3, 53.7319 + 1e-3);
        var inverseColor = BlendGraphCompiler
            .Compile(Pair(NifFactors["ZERO"], NifFactors["INV_SRC_COLOR"], clamp: true)).Display!;
        Assert.Equal(BlendDisplayFamily.Multiplicative, inverseColor.Family);
        var aboveOne = BlendGraphCompiler
            .Compile(Pair(NifFactors["ZERO"], Term(0, 2, SceneBlendInput.SourceColor), clamp: true)).Display!;
        Assert.Equal(BlendDisplayBoundKind.GridMeasured, aboveOne.BoundKind);
    }

    /// <summary>Compiles one pair as BMT's NIF reader builds it (the same factors on color and alpha, Add).</summary>
    /// <param name="pair">SOURCE/DESTINATION.</param>
    /// <param name="clamp">The equation's clamp flag; the NIF reader always sets it.</param>
    /// <returns>The compiled recipe.</returns>
    internal static BlendMaterialRecipe Compile(string pair, bool clamp = true)
    {
        var parts = pair.Split('/');
        return BlendGraphCompiler.Compile(Pair(NifFactors[parts[0]], NifFactors[parts[1]], clamp: clamp));
    }

    /// <summary>The display recipe of one pair.</summary>
    /// <param name="pair">SOURCE/DESTINATION.</param>
    /// <returns>The recipe's display record.</returns>
    internal static BlendDisplayRecipe Display(string pair)
    {
        return Compile(pair).Display!;
    }

    /// <summary>The grid routine's bound for a fit drawn from a recipe's red terms.</summary>
    /// <param name="recipe">The compiled recipe.</param>
    /// <param name="fit">The fit to measure.</param>
    /// <returns>The normalized bound, margin included.</returns>
    private static double Measure(BlendMaterialRecipe recipe, BlendDisplayFit fit)
    {
        var e = recipe.Emission[0];
        var t = recipe.Transmission[0];
        return BlendDisplayBound.Measure(point => BlendDisplayBound.FitError(fit, e, t, point),
            BlendDisplayBound.ReadsAlpha(e, t)).Bound;
    }

    /// <summary>The grid routine's lit bound for a recipe's generic lit curve redrawn at another exponent.</summary>
    /// <param name="recipe">The compiled recipe.</param>
    /// <param name="curve">Its linear lit curve.</param>
    /// <param name="p">The exponent to measure.</param>
    /// <returns>The normalized bound, margin included.</returns>
    private static double MeasureLinear(BlendMaterialRecipe recipe, BlendDisplayLitCurve curve, double p)
    {
        var e = recipe.Emission[0];
        var t = recipe.Transmission[0];
        var other = curve with { P = p };
        return BlendDisplayBound.Measure(point => other.Error(e, t, point), BlendDisplayBound.ReadsAlpha(e, t)).Bound;
    }

    /// <summary>NaN as the absent parameter of a theory row.</summary>
    /// <param name="value">The value.</param>
    /// <returns>Null for NaN.</returns>
    private static double? Optional(double value)
    {
        return double.IsNaN(value) ? null : value;
    }
}
