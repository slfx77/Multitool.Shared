// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Models;

/// <summary>Converts one open-uniform B-spline knot span analytically into cubic Bézier component controls.</summary>
/// <remarks>
///     The calculation changes polynomial basis without time sampling. Degree-zero, linear and quadratic
///     spans are elevated to cubic. Arithmetic uses double intermediates; results remain subject to ordinary double
///     rounding, independently of any later Float32 output quantization. Rotation normalization is not performed.
/// </remarks>
public static class SceneBSplineSegments
{
    /// <summary>Publishes four control-major cubic Bézier points for one exact source knot span.</summary>
    /// <param name="curve">The immutable Float32 or compact source curve.</param>
    /// <param name="spanIndex">Zero-based interval in the curve's ControlPointCount minus Degree nonempty knot spans.</param>
    /// <param name="controlPoints">At least four times ComponentCount writable doubles; trailing elements remain untouched.</param>
    /// <param name="cancellationToken">Cancels local derivation before publishing any destination elements.</param>
    /// <exception cref="ArgumentNullException">The curve is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The span is outside the source knot domain.</exception>
    /// <exception cref="ArgumentException">The destination cannot hold four complete controls.</exception>
    /// <exception cref="OperationCanceledException">Derivation is canceled; the destination is unchanged.</exception>
    /// <remarks>
    ///     The local coordinate is s in [0,1], with source knot parameter spanIndex + s. The corresponding
    ///     source-time interval is start + (stop - start) times [spanIndex, spanIndex + 1] / (control count - degree).
    ///     Only degree + 1 source controls are read. Time is O(components × degree³), auxiliary space is O(1),
    ///     and no allocation or full-curve materialization occurs. Compact controls use the original Float32 decode.
    /// </remarks>
    public static void GetCubicBezierSpan(SceneBSplineCurve curve, int spanIndex, Span<double> controlPoints,
        CancellationToken cancellationToken = default)
    {
        GetCubicBezierSpanCore(curve, spanIndex, controlPoints, [], false, cancellationToken);
    }

    /// <summary>Publishes analytic cubic controls and conservative per-component absolute rounding-error bounds.</summary>
    /// <param name="curve">The immutable source curve.</param>
    /// <param name="spanIndex">The zero-based nonempty source knot span.</param>
    /// <param name="controlPoints">Four control-major component vectors, with any trailing destination elements preserved.</param>
    /// <param name="absoluteErrors">Matching nonnegative absolute-error bounds; storage must not overlap controlPoints.</param>
    /// <param name="cancellationToken">Cancels before either output buffer is published.</param>
    /// <exception cref="ArgumentNullException">The curve is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The span index is outside the source domain.</exception>
    /// <exception cref="ArgumentException">A buffer is too short or the two output regions overlap.</exception>
    /// <exception cref="OperationCanceledException">Derivation is canceled; both destinations remain unchanged.</exception>
    /// <remarks>
    ///     Bounds enclose exact-real basis conversion of the originally decoded Float32 controls.
    ///     Every intermediate interval operation rounds outward, including rational basis and elevation coefficients.
    ///     The bound excludes subsequent time mapping, Float32 output quantization and rotation normalization.
    ///     Bernstein weights are nonnegative and sum to one, so the maximum of a component's four bounds also
    ///     bounds that component's continuous span error. Time and space bounds match the overload without errors.
    /// </remarks>
    public static void GetCubicBezierSpan(SceneBSplineCurve curve, int spanIndex, Span<double> controlPoints,
        Span<double> absoluteErrors, CancellationToken cancellationToken = default)
    {
        GetCubicBezierSpanCore(curve, spanIndex, controlPoints, absoluteErrors, true, cancellationToken);
    }

    /// <summary>Shares local de Boor derivation with optional outward interval evaluation and atomic destination publication.</summary>
    /// <param name="curve">The immutable source.</param>
    /// <param name="spanIndex">The requested source span.</param>
    /// <param name="controlPoints">The cubic-control destination.</param>
    /// <param name="absoluteErrors">The error-bound destination, ignored when bounds are not requested.</param>
    /// <param name="includeBounds">Whether to propagate exact-real arithmetic enclosures.</param>
    /// <param name="cancellationToken">Cancels before publication.</param>
    private static void GetCubicBezierSpanCore(SceneBSplineCurve curve, int spanIndex, Span<double> controlPoints,
        Span<double> absoluteErrors, bool includeBounds, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(curve);
        if (spanIndex < 0 || spanIndex >= curve.ControlPointCount - curve.Degree)
        {
            throw new ArgumentOutOfRangeException(nameof(spanIndex));
        }

        var width = curve.ComponentCount;
        if (controlPoints.Length < 4 * width)
        {
            throw new ArgumentException("The destination must hold four complete Bézier controls.",
                nameof(controlPoints));
        }

        if (includeBounds && (absoluteErrors.Length < 4 * width ||
                              controlPoints[..(4 * width)].Overlaps(absoluteErrors[..(4 * width)])))
        {
            throw new ArgumentException("Error bounds require separate storage for four complete component vectors.",
                nameof(absoluteErrors));
        }

        // Each of four local de Boor controls holds four power coefficients of at most four components.
        Span<double> polynomial = stackalloc double[64];
        polynomial.Clear();
        Span<double> result = stackalloc double[16];
        Span<SceneBSplineInterval> polynomialBounds = stackalloc SceneBSplineInterval[64];
        polynomialBounds.Clear();
        Span<SceneBSplineInterval> resultBounds = stackalloc SceneBSplineInterval[16];
        Span<double> errors = stackalloc double[16];
        for (var local = 0; local <= curve.Degree; local++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            for (var component = 0; component < width; component++)
            {
                var value = curve.ReadControl((spanIndex + local) * width + component);
                polynomial[local * 16 + component] = value;
                if (includeBounds)
                {
                    polynomialBounds[local * 16 + component] = SceneBSplineInterval.Exact(value);
                }
            }
        }

        for (var stage = 1; stage <= curve.Degree; stage++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            for (var local = curve.Degree; local >= stage; local--)
            {
                var lower = Knot(curve, spanIndex + local);
                var upper = Knot(curve, spanIndex + curve.Degree + 1 + local - stage);
                var intercept = (spanIndex - lower) / (upper - lower);
                var slope = 1d / (upper - lower);
                var interceptBounds = SceneBSplineInterval.Exact(spanIndex - lower) / (upper - lower);
                var slopeBounds = SceneBSplineInterval.Exact(1) / (upper - lower);
                // Descending powers preserve the previous-stage coefficient used by the affine multiplier.
                for (var power = stage; power >= 0; power--)
                {
                    for (var component = 0; component < width; component++)
                    {
                        var at = local * 16 + power * 4 + component;
                        var previous = at - 16;
                        var value = polynomial[previous] + intercept * (polynomial[at] - polynomial[previous]);
                        if (power > 0)
                        {
                            value += slope * (polynomial[at - 4] - polynomial[previous - 4]);
                        }

                        polynomial[at] = value;
                        if (includeBounds)
                        {
                            var bounds = polynomialBounds[previous] +
                                         interceptBounds * (polynomialBounds[at] - polynomialBounds[previous]);
                            if (power > 0)
                            {
                                bounds += slopeBounds * (polynomialBounds[at - 4] - polynomialBounds[previous - 4]);
                            }

                            polynomialBounds[at] = bounds;
                        }
                    }
                }
            }
        }

        for (var component = 0; component < width; component++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var at = curve.Degree * 16 + component;
            var constant = polynomial[at];
            var linear = polynomial[at + 4];
            var quadratic = polynomial[at + 8];
            var cubic = polynomial[at + 12];
            result[component] = constant;
            result[width + component] = constant + linear / 3d;
            result[2 * width + component] = constant + 2d * linear / 3d + quadratic / 3d;
            result[3 * width + component] = constant + linear + quadratic + cubic;
            if (includeBounds)
            {
                var constantBounds = polynomialBounds[at];
                var linearBounds = polynomialBounds[at + 4];
                var quadraticBounds = polynomialBounds[at + 8];
                var cubicBounds = polynomialBounds[at + 12];
                resultBounds[component] = constantBounds;
                resultBounds[width + component] = constantBounds + linearBounds / 3d;
                resultBounds[2 * width + component] = constantBounds +
                                                      SceneBSplineInterval.Exact(2) * linearBounds / 3d +
                                                      quadraticBounds / 3d;
                resultBounds[3 * width + component] = constantBounds + linearBounds + quadraticBounds + cubicBounds;
            }
        }

        if (includeBounds)
        {
            for (var index = 0; index < 4 * width; index++)
            {
                errors[index] = resultBounds[index].AbsoluteError(result[index]);
            }
        }

        cancellationToken.ThrowIfCancellationRequested();
        result[..(4 * width)].CopyTo(controlPoints);
        if (includeBounds)
        {
            errors[..(4 * width)].CopyTo(absoluteErrors);
        }
    }

    /// <summary>Returns one implicit repeated-endpoint or interior integer knot without allocating the complete knot vector.</summary>
    /// <param name="curve">The source curve defining the degree and control count.</param>
    /// <param name="index">A knot index within the local de Boor construction.</param>
    /// <returns>The exact integer knot value represented as a double.</returns>
    private static double Knot(SceneBSplineCurve curve, int index)
    {
        if (index <= curve.Degree)
        {
            return 0;
        }

        return index >= curve.ControlPointCount ? curve.ControlPointCount - curve.Degree : index - curve.Degree;
    }
}
