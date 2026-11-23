// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Models;

/// <summary>Describes one owned original-knot polynomial window, with explicit source endpoint ownership.</summary>
/// <remarks>Instances come from SceneGranny2CurveSegments. A default value is not a valid source span.</remarks>
public readonly struct SceneGranny2CurveSpan
{
    private readonly SceneGrannyCurve? _curve;

    /// <summary>Retains an admitted immutable source window without copying its controls.</summary>
    internal SceneGranny2CurveSpan(SceneGrannyCurve curve, float start, float end, int selected,
        bool includesStart, SceneGranny2Precision precision, bool quaternion)
    {
        _curve = curve;
        StartSeconds = start;
        EndSeconds = end;
        SourceUpperControlIndex = selected;
        IncludesStart = includesStart;
        Precision = precision;
        IsQuaternion = quaternion;
    }

    /// <summary>The unchanged source, which also establishes this descriptor's ownership.</summary>
    public SceneGrannyCurve Source => _curve ?? throw new InvalidOperationException("A default curve span has no source.");

    /// <summary>The first represented source time, included only when IncludesStart is true.</summary>
    public float StartSeconds { get; }

    /// <summary>The included last represented source time.</summary>
    public float EndSeconds { get; }

    /// <summary>Whether this span owns its starting time; every span owns its end.</summary>
    public bool IncludesStart { get; }

    /// <summary>Whether the descriptor represents one exact source time instead of a positive-duration interval.</summary>
    public bool IsInstant => StartSeconds == EndSeconds;

    /// <summary>The original inclusive upper control selected by the Granny 2 source policy.</summary>
    public int SourceUpperControlIndex { get; }

    /// <summary>The original polynomial degree, before elevation to quadratic Bernstein controls.</summary>
    public int Degree => Source.Degree;

    /// <summary>The unchanged number of scalar components per source control.</summary>
    public int ComponentCount => Source.ComponentCount;

    /// <summary>Whether raw quaternion boundary sign alignment is applied, without normalization.</summary>
    public bool IsQuaternion { get; }

    /// <summary>The source arithmetic precision used for the quaternion boundary sign decision.</summary>
    public SceneGranny2Precision Precision { get; }

    /// <summary>Publishes three control-major quadratic Bernstein vectors over this descriptor's time interval.</summary>
    /// <param name="controlPoints">At least three times ComponentCount doubles; trailing slots remain unchanged.</param>
    /// <param name="cancellationToken">Cancels before calculation and before atomic publication.</param>
    /// <exception cref="InvalidOperationException">This is an uninitialized span.</exception>
    /// <exception cref="ArgumentException">The destination cannot hold three complete controls.</exception>
    /// <exception cref="ArithmeticException">Native boundary-sign arithmetic cannot represent an intermediate.</exception>
    /// <exception cref="OperationCanceledException">Calculation is canceled; the destination remains unchanged.</exception>
    /// <remarks>
    /// Degree zero is held, degree one is elevated, and degree two changes basis analytically. Clipped ranges
    /// use the quadratic blossom; an instant repeats its ideal polynomial value. Calculation reads at most
    /// three source controls and uses O(component count) time and constant stack storage, with double
    /// intermediates. It excludes source PC24/PC53 coefficient and lane rounding, Float32 output storage,
    /// quaternion normalization and binding contributions. It provides no fidelity bound for those operations.
    /// For an excluded start the first control is the right-hand polynomial limit, not the owned knot value.
    /// </remarks>
    public void CopyQuadraticBezierControls(Span<double> controlPoints, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var curve = Source;
        var width = curve.ComponentCount;
        if (controlPoints.Length < 3 * width)
        {
            throw new ArgumentException("The destination must hold three complete Bernstein controls.", nameof(controlPoints));
        }
        Span<double> result = stackalloc double[12];
        if (curve.ControlPointCount == 1 || curve.Degree == 0)
        {
            for (var lane = 0; lane < width; lane++)
            {
                var value = curve.ControlPoints[SourceUpperControlIndex * width + lane];
                result[lane] = value;
                result[width + lane] = value;
                result[2 * width + lane] = value;
            }
        }
        else
        {
            DeriveControls(curve, result);
        }
        cancellationToken.ThrowIfCancellationRequested();
        result[..(3 * width)].CopyTo(controlPoints);
    }

    /// <summary>Uses the native active control window and changes its exact-real polynomial basis before clipping.</summary>
    private void DeriveControls(SceneGrannyCurve curve, Span<double> result)
    {
        var width = curve.ComponentCount;
        var selected = SourceUpperControlIndex;
        Span<float> controls = stackalloc float[12];
        if (IsQuaternion)
        {
            SceneGranny2QuaternionSampler.Gather(curve, selected, controls,
                new SceneGrannyCurveArithmetic(Precision == SceneGranny2Precision.Pc24));
        }
        else
        {
            for (var control = 0; control <= curve.Degree; control++)
            {
                var source = Math.Max(0, selected - curve.Degree + control) * width;
                for (var lane = 0; lane < width; lane++)
                {
                    controls[control * width + lane] = curve.ControlPoints[source + lane];
                }
            }
        }
        double start = curve.Times[selected - 1], end = curve.Times[selected];
        var u0 = ((double)StartSeconds - start) / (end - start);
        var u1 = ((double)EndSeconds - start) / (end - start);
        var earlier = (double)curve.Times[Math.Max(0, selected - 2)];
        var next = (double)curve.Times[Math.Min(curve.ControlPointCount - 1, selected + 1)];
        for (var lane = 0; lane < width; lane++)
        {
            double p0, p1, p2;
            if (curve.Degree == 1)
            {
                p0 = controls[lane];
                p2 = controls[width + lane];
                p1 = Lerp(p0, p2, .5);
            }
            else
            {
                p0 = Lerp(controls[lane], controls[width + lane], (start - earlier) / (end - earlier));
                p1 = controls[width + lane];
                p2 = Lerp(controls[width + lane], controls[2 * width + lane], (end - start) / (next - start));
            }
            var first = Lerp(p0, p1, u0);
            var second = Lerp(p1, p2, u0);
            result[lane] = Lerp(first, second, u0);
            result[width + lane] = Lerp(first, second, u1);
            result[2 * width + lane] = Lerp(Lerp(p0, p1, u1), Lerp(p1, p2, u1), u1);
        }
    }

    /// <summary>Interpolates finite convex controls while preserving exact endpoints and held values.</summary>
    private static double Lerp(double first, double second, double amount)
    {
        if (amount == 0 || first == second)
        {
            return first;
        }
        if (amount == 1)
        {
            return second;
        }
        return (1 - amount) * first + amount * second;
    }
}
