// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Media.Blender;

/// <summary>The display-blend grid bound routine (display-blend design section 4.2), deterministic and pure.</summary>
/// <remarks>
///     <para>
///         The base grid is 257 x 1025 over (Cs, Cd) with As fixed at one when the terms do not read the source alpha, and
///         33 x 17 x 129 over (Cs, As, Cd) when they do. The 64 worst base cells (error descending, ties by grid order)
///         are each
///         refined three times by an 11 x 11 x 11 grid at a tenth of the previous spacing, clamped to the unit cube and
///         recentered
///         on each level's first maximum. The result is the largest error found plus
///         <see cref="BlendDisplayConstants.Margin" />.
///     </para>
///     <para>
///         This is the routine as the design specifies it, NOT seeded at a fit's non-smooth loci: it can under-read a
///         supremum sitting on such a locus (by 0.012/255 on the over family's two-node fit, CHALLENGE item 1). The pinned
///         family
///         bounds therefore come from the seeded Python derivation (<see cref="BlendDisplayConstants" />); this routine
///         measures
///         what is not tabulated, and a test runs it on the pinned fits (it may not exceed a pin by more than the margin)
///         and on
///         today's linear graph (it must see the 73.22 and 80.11/255 display errors that same-space algebra called zero).
///         A numpy
///         mirror (TestOutput/gap-impl-20260927/display-blend/derive/csharp_mirror.py) reproduces the design routine's
///         unseeded values on set A to 1e-4/255.
///     </para>
/// </remarks>
internal static class BlendDisplayBound
{
    /// <summary>How many of the worst base cells are refined.</summary>
    private const int Worst = 64;

    /// <summary>How many nested refinements each worst cell receives.</summary>
    private const int Levels = 3;

    /// <summary>The refinement grid's half width in steps: offsets -5 to 5, eleven points per axis.</summary>
    private const int Offsets = 5;

    /// <summary>Measures the largest error of a display-space graph over the unit cube.</summary>
    /// <param name="error">The absolute display error at a point, finite and in [0, 1].</param>
    /// <param name="readsAlpha">Whether the error depends on the source alpha; when false As is fixed at one.</param>
    /// <returns>The bound (the largest error found plus the margin), the largest error found, and where it was found.</returns>
    /// <exception cref="ArgumentNullException">The error function is null.</exception>
    /// <exception cref="InvalidOperationException">The error function returned a nonfinite value.</exception>
    public static (double Bound, double Found, BlendDisplayPoint At) Measure(Func<BlendDisplayPoint, double> error,
        bool readsAlpha)
    {
        ArgumentNullException.ThrowIfNull(error);
        var (colors, alphas, destinations) = readsAlpha ? (33, 17, 129) : (257, 1, 1025);
        var count = colors * alphas * destinations;
        var errors = new double[count];
        var best = -1.0;
        var at = default(BlendDisplayPoint);
        var index = 0;
        for (var i = 0; i < colors; i++)
        for (var j = 0; j < alphas; j++)
        for (var k = 0; k < destinations; k++)
        {
            var point = new BlendDisplayPoint(Grid(i, colors), readsAlpha ? Grid(j, alphas) : 1, Grid(k, destinations));
            var value = Evaluate(error, point);
            errors[index++] = value;
            if (value > best)
            {
                best = value;
                at = point;
            }
        }

        var order = new int[count];
        for (var n = 0; n < count; n++)
        {
            order[n] = n;
        }

        Array.Sort(order, (left, right) =>
        {
            var byError = errors[right].CompareTo(errors[left]);
            return byError != 0 ? byError : left.CompareTo(right);
        });
        var centers = new BlendDisplayPoint[Math.Min(Worst, count)];
        for (var n = 0; n < centers.Length; n++)
        {
            var flat = order[n];
            var k = flat % destinations;
            var j = flat / destinations % alphas;
            var i = flat / (destinations * alphas);
            centers[n] =
                new BlendDisplayPoint(Grid(i, colors), readsAlpha ? Grid(j, alphas) : 1, Grid(k, destinations));
        }

        double colorStep = 1d / (colors - 1),
            alphaStep = readsAlpha ? 1d / (alphas - 1) : 0,
            destinationStep = 1d / (destinations - 1);
        for (var level = 0; level < Levels; level++)
        {
            colorStep /= 10;
            alphaStep /= 10;
            destinationStep /= 10;
            for (var n = 0; n < centers.Length; n++)
            {
                var center = centers[n];
                var localBest = -1.0;
                var localAt = center;
                for (var oc = -Offsets; oc <= Offsets; oc++)
                for (var oa = readsAlpha ? -Offsets : 0; oa <= (readsAlpha ? Offsets : 0); oa++)
                for (var od = -Offsets; od <= Offsets; od++)
                {
                    var point = new BlendDisplayPoint(Math.Clamp(center.SourceColor + colorStep * oc, 0, 1),
                        readsAlpha ? Math.Clamp(center.SourceAlpha + alphaStep * oa, 0, 1) : 1,
                        Math.Clamp(center.Destination + destinationStep * od, 0, 1));
                    var value = Evaluate(error, point);
                    if (value > localBest)
                    {
                        localBest = value;
                        localAt = point;
                    }
                }

                if (localBest > best)
                {
                    best = localBest;
                    at = localAt;
                }

                centers[n] = localAt;
            }
        }

        return (best + BlendDisplayConstants.Margin, best, at);
    }

    /// <summary>
    ///     The display error of a fit drawn from one component's compiled terms: Blender's Standard-view value of
    ///     <c>E + T · lin(Cd)</c> against Gamebryo's <c>clamp(k0 + k1 · Cd)</c> on display-encoded values.
    /// </summary>
    /// <param name="fit">The fit.</param>
    /// <param name="emission">The component's compiled source term, giving k0 on display values.</param>
    /// <param name="transmission">The component's compiled destination factor, giving k1 on display values.</param>
    /// <param name="point">The display-encoded source color, source alpha and destination.</param>
    /// <returns>The absolute display error in normalized [0, 1] units.</returns>
    public static double FitError(BlendDisplayFit fit, BlendGraphTerm emission, BlendGraphTerm transmission,
        BlendDisplayPoint point)
    {
        ArgumentNullException.ThrowIfNull(fit);
        var k0 = emission.Evaluate(point.SourceColor, point.SourceAlpha);
        var k1 = transmission.Evaluate(point.SourceColor, point.SourceAlpha);
        var (e, t) = fit.Terms(k0, k1);
        return Math.Abs(BlendDisplaySrgb.Display(e + t * BlendDisplaySrgb.Decode(point.Destination))
                        - Math.Clamp(k0 + k1 * point.Destination, 0, 1));
    }

    /// <summary>Whether a component's compiled terms read the source alpha.</summary>
    /// <param name="emission">The compiled source term.</param>
    /// <param name="transmission">The compiled destination factor.</param>
    /// <returns>True when either term has a source-alpha coefficient.</returns>
    public static bool ReadsAlpha(BlendGraphTerm emission, BlendGraphTerm transmission)
    {
        return emission.SourceAlpha != 0 || emission.SourceColorAlpha != 0 || transmission.SourceAlpha != 0 ||
               transmission.SourceColorAlpha != 0;
    }

    /// <summary>The i-th of n evenly spaced values from zero to one inclusive.</summary>
    /// <param name="i">The index.</param>
    /// <param name="n">The count, at least two.</param>
    /// <returns>The value.</returns>
    private static double Grid(int i, int n)
    {
        return i == n - 1 ? 1 : i * (1d / (n - 1));
    }

    /// <summary>Evaluates the error and rejects a nonfinite value, which would otherwise be skipped by every comparison.</summary>
    /// <param name="error">The error function.</param>
    /// <param name="point">The point.</param>
    /// <returns>The finite error.</returns>
    /// <exception cref="InvalidOperationException">The error is nonfinite.</exception>
    private static double Evaluate(Func<BlendDisplayPoint, double> error, BlendDisplayPoint point)
    {
        var value = error(point);
        return double.IsFinite(value)
            ? value
            : throw new InvalidOperationException("The display-blend error is not finite at a grid point.");
    }
}
