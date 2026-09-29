// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;
using Bound = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Adapts positive-degree B-spline reference spans without changing the established conversion allowance.</summary>
/// <remarks>
///     The zero arithmetic allowances preserve the existing exact-real basis-conversion scope. They do
///     not newly certify the runtime sampler's time mapping or Float32 component quantization.
/// </remarks>
internal sealed class ModelGltfBSplineQuaternionCurve : IModelGltfQuaternionCurve
{
    private readonly SceneBSplineCurve _curve;

    /// <summary>Retains a continuous four-component source spline without copying its immutable controls.</summary>
    /// <param name="curve">The already validated positive-degree source spline.</param>
    /// <exception cref="NotSupportedException">The curve is discontinuous or has a non-quaternion component domain.</exception>
    internal ModelGltfBSplineQuaternionCurve(SceneBSplineCurve curve)
    {
        ArgumentNullException.ThrowIfNull(curve);
        if (curve.Degree == 0 || curve.ComponentCount != 4)
            throw new NotSupportedException(
                "Continuous quaternion conversion requires a positive-degree four-component spline.");
        _curve = curve;
    }

    /// <inheritdoc />
    public int SpanCount => _curve.ControlPointCount - _curve.Degree;

    /// <inheritdoc />
    public float StartSeconds => _curve.StartSeconds;

    /// <inheritdoc />
    public float StopSeconds => _curve.StopSeconds;

    /// <inheritdoc />
    public double SourceRoundingRadius => 0;

    /// <inheritdoc />
    public double NormalizedRoundingErrorRadians => 0;

    /// <inheritdoc />
    public void ReadControls(int span, Span<Bound> controls, CancellationToken cancellationToken)
    {
        ReadControls(_curve, span, controls, cancellationToken);
    }

    /// <inheritdoc />
    public Bound Boundary(int index)
    {
        if (index == 0) return Bound.Exact(StartSeconds);
        if (index == SpanCount) return Bound.Exact(StopSeconds);
        return (Bound.Exact(StartSeconds) * Bound.Exact(SpanCount - index)
                + Bound.Exact(StopSeconds) * Bound.Exact(index)) / Bound.Exact(SpanCount);
    }

    /// <summary>Uses the existing source kernel for both continuous spans and the preserved degree-zero conversion path.</summary>
    /// <param name="curve">The original four-component spline, including degree zero.</param>
    /// <param name="span">The source span to extract.</param>
    /// <param name="controls">Storage for sixteen component enclosures.</param>
    /// <param name="cancellationToken">Cancels source control extraction.</param>
    internal static void ReadControls(SceneBSplineCurve curve, int span, Span<Bound> controls,
        CancellationToken cancellationToken)
    {
        Span<double> centers = stackalloc double[16];
        Span<double> errors = stackalloc double[16];
        SceneBSplineSegments.GetCubicBezierSpan(curve, span, centers, errors, cancellationToken);
        for (var index = 0; index < 16; index++) controls[index] = Bound.Around(centers[index], errors[index]);
    }
}
