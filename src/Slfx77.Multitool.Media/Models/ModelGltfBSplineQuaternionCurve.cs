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
        {
            throw new NotSupportedException(
                "Continuous quaternion conversion requires a positive-degree four-component spline.");
        }

        _curve = curve;
    }

    /// <summary>Gets the positive number of nonempty source knot spans: control count minus degree.</summary>
    public int SpanCount => _curve.ControlPointCount - _curve.Degree;

    /// <summary>Gets the unchanged finite signed Float32 source start, before any output-clock retiming.</summary>
    public float StartSeconds => _curve.StartSeconds;

    /// <summary>Gets the unchanged finite signed Float32 source stop, strictly after the source start.</summary>
    public float StopSeconds => _curve.StopSeconds;

    /// <summary>Reports zero additional raw-source arithmetic allowance for the existing exact-real conversion scope.</summary>
    /// <remarks>This does not certify runtime time mapping or Float32 component quantization.</remarks>
    public double SourceRoundingRadius => 0;

    /// <summary>Reports zero additional normalization allowance in radians, preserving the existing reference-curve scope.</summary>
    /// <remarks>The zero allowance does not certify error-free runtime quaternion normalization.</remarks>
    public double NormalizedRoundingErrorRadians => 0;

    /// <summary>Writes four control-major XYZW cubic Bernstein controls with exact-real basis-conversion enclosures.</summary>
    /// <param name="span">Zero-based source knot span, less than <see cref="SpanCount" />.</param>
    /// <param name="controls">Borrowed storage for at least sixteen components; trailing elements are unchanged.</param>
    /// <param name="cancellationToken">Cancels derivation before destination components are written.</param>
    /// <exception cref="ArgumentOutOfRangeException">The source span is outside the knot domain.</exception>
    /// <exception cref="OperationCanceledException">Derivation is canceled; the destination remains unchanged.</exception>
    /// <exception cref="IndexOutOfRangeException">The destination is too short; an already written prefix may remain.</exception>
    /// <remarks>
    ///     The source controls are neither normalized nor modified. Enclosures include basis-conversion error,
    ///     not subsequent time mapping, Float32 quantization or normalization. Destination length is not prevalidated.
    /// </remarks>
    public void ReadControls(int span, Span<Bound> controls, CancellationToken cancellationToken)
    {
        ReadControls(_curve, span, controls, cancellationToken);
    }

    /// <summary>Encloses a uniformly spaced source-time boundary directly from the endpoints without accumulated time steps.</summary>
    /// <param name="index">Caller-supplied boundary from zero through <see cref="SpanCount" />; not range-checked here.</param>
    /// <returns>Exact Float32 endpoints at the ends, or an outward-rounded weighted endpoint combination inside.</returns>
    public Bound Boundary(int index)
    {
        if (index == 0)
        {
            return Bound.Exact(StartSeconds);
        }

        if (index == SpanCount)
        {
            return Bound.Exact(StopSeconds);
        }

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
        for (var index = 0; index < 16; index++)
        {
            controls[index] = Bound.Around(centers[index], errors[index]);
        }
    }
}
