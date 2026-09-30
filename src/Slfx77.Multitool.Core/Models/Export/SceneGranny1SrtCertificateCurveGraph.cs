// SPDX-License-Identifier: 0BSD

using Scalar = Slfx77.Multitool.Core.Models.Export.SceneScalarTaylorNode;
using Term = Slfx77.Multitool.Core.Models.Export.SceneGranny1SrtCertificateTerm;
using Arithmetic = Slfx77.Multitool.Core.Models.Export.SceneGranny1SrtCertificateArithmetic;

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Records the qualified numeric sampler directly in the existing full-frame error trace.</summary>
/// <remarks>
/// The scalar proof already admitted the selector, padded divisors and every actual native store. This optional
/// graph repeats that exact operation schedule with explicit dependencies on one shared caller-time term.
/// Coefficients are recorded once per curve and reused across lanes. Trace.Store alone may replace a complete
/// rounded input image by a proof leaf; no independently refined scalar error constrains an intermediate box.
/// Work is constant per at-most-four-lane source, and the enclosing trace retains its existing capacity limit.
/// </remarks>
internal static class SceneGranny1SrtCertificateCurveGraph
{
    /// <summary>Records degree-one or degree-two native arithmetic on a previously admitted stable selector.</summary>
    /// <param name="trace">The full frame's existing bounded trace.</param>
    /// <param name="curve">Immutable original knots and raw controls.</param>
    /// <param name="start">The exact first endpoint of the already proved stable selector interval.</param>
    /// <param name="time">The common canonical caller-time term owned by this same trace.</param>
    /// <param name="scalar">Original independently certified final Taylor data, used only as output/fallback.</param>
    /// <param name="result">Private output terms retaining the original Taylor fields.</param>
    internal static void Record(ref SceneGranny1SrtCertificateTrace trace, SceneGrannyCurve curve, float start,
        Term time, scoped ReadOnlySpan<Scalar> scalar, scoped Span<Term> result)
    {
        var selected = SceneGranny1SrtCertificateCurve.Select(curve.Times, start);
        double t0 = SceneGranny1SrtCertificateCurve.Knot(curve.Times, selected);
        double t1 = SceneGranny1SrtCertificateCurve.Knot(curve.Times, selected - 1);
        if (curve.Degree == 1)
        {
            var amount = Divide(ref trace, Subtract(ref trace, time, Term.Constant(t1)), t0 - t1);
            var complement = Subtract(ref trace, Term.Constant(1), amount);
            for (var lane = 0; lane < curve.ComponentCount; lane++)
            {
                var first = Control(curve, selected - 1, lane);
                var last = Control(curve, selected, lane);
                var output = Store(ref trace, Add(ref trace, Product(ref trace, complement, first), Product(ref trace, amount, last)));
                result[lane] = new Term(scalar[lane], output.Index);
            }
            return;
        }
        double t2 = SceneGranny1SrtCertificateCurve.Knot(curve.Times, selected - 2);
        double next = SceneGranny1SrtCertificateCurve.Knot(curve.Times, selected + 1);
        var delta = Store(ref trace, Subtract(ref trace, time, Term.Constant(t1)));
        var u = Store(ref trace, Divide(ref trace, delta, t0 - t1));
        var v = Divide(ref trace, Subtract(ref trace, time, Term.Constant(t2)), t0 - t2);
        var mix = Store(ref trace, Subtract(ref trace, Add(ref trace, u, v), Product(ref trace, v, u)));
        mix = new Term(SceneGranny1SrtCertificateMix.Refine(u.Taylor, v.Taylor, mix.Taylor), mix.Index);
        var current = Product(ref trace, Divide(ref trace, delta, next - t1), u);
        var earlier = Subtract(ref trace, Term.Constant(1), mix);
        var previous = Subtract(ref trace, mix, current);
        for (var lane = 0; lane < curve.ComponentCount; lane++)
        {
            var first = Control(curve, selected - 2, lane);
            var middle = Control(curve, selected - 1, lane);
            var last = Control(curve, selected, lane);
            var output = Store(ref trace, Add(ref trace,
                Add(ref trace, Product(ref trace, earlier, first), Product(ref trace, previous, middle)),
                Product(ref trace, current, last)));
            result[lane] = new Term(scalar[lane], output.Index);
        }
    }

    /// <summary>Records one original binary64 addition without changing its scalar policy.</summary>
    /// <param name="trace">The existing trace.</param><param name="a">First operand.</param><param name="b">Second operand.</param>
    /// <returns>The rounded scalar sum with its actual dependencies.</returns>
    private static Term Add(ref SceneGranny1SrtCertificateTrace trace, Term a, Term b) =>
        trace.Sum(a, b, Arithmetic.Add(a.Taylor, b.Taylor), false);

    /// <summary>Records one original binary64 subtraction.</summary>
    /// <param name="trace">The existing trace.</param><param name="a">Minuend.</param><param name="b">Subtrahend.</param>
    /// <returns>The rounded scalar difference with its actual dependencies.</returns>
    private static Term Subtract(ref SceneGranny1SrtCertificateTrace trace, Term a, Term b) =>
        trace.Sum(a, b, Arithmetic.Subtract(a.Taylor, b.Taylor), true);

    /// <summary>Records one binary64 multiplication without fusing its following sum.</summary>
    /// <param name="trace">The existing trace.</param><param name="a">First factor.</param><param name="b">Second factor.</param>
    /// <returns>The rounded scalar product with its actual dependencies.</returns>
    private static Term Product(ref SceneGranny1SrtCertificateTrace trace, Term a, Term b) =>
        trace.Product(a, b, Arithmetic.Multiply(a.Taylor, b.Taylor));

    /// <summary>Records actual division, retaining the native denominator rather than multiplying by a rounded reciprocal.</summary>
    /// <param name="trace">The existing trace.</param><param name="value">Numerator.</param><param name="divisor">Exact retained denominator.</param>
    /// <returns>The original rounded quotient and its shared dependency.</returns>
    private static Term Divide(ref SceneGranny1SrtCertificateTrace trace, Term value, double divisor) =>
        trace.Divide(value, divisor, Arithmetic.Divide(value.Taylor, divisor));

    /// <summary>Records exactly one qualified Float32 store over the trace's complete upstream box.</summary>
    /// <param name="trace">The existing trace.</param><param name="value">The un-stored original expression.</param>
    /// <returns>The stored scalar and its retained trace identity.</returns>
    private static Term Store(ref SceneGranny1SrtCertificateTrace trace, Term value) =>
        trace.Store(value, Arithmetic.Store(value.Taylor));

    /// <summary>Reads retained controls with the native repeated prefix/suffix ownership.</summary>
    /// <param name="curve">The unchanged source.</param><param name="index">Original or padded control slot.</param>
    /// <param name="lane">Numeric component within the source width.</param><returns>An exact raw constant.</returns>
    private static Term Control(SceneGrannyCurve curve, int index, int lane) =>
        Term.Constant(curve.ControlPoints[Math.Clamp(index, 0, curve.ControlPointCount - 1) * curve.ComponentCount + lane]);
}
