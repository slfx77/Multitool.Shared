// SPDX-License-Identifier: 0BSD

using Node = Slfx77.Multitool.Core.Models.Export.SceneScalarTaylorNode;
using static Slfx77.Multitool.Core.Models.Export.SceneGranny1SrtCertificateArithmetic;

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Encloses the qualified padded numeric sampler on one proven inclusive-selector branch.</summary>
internal static class SceneGranny1SrtCertificateCurve
{
    /// <summary>Runs the source's degree-specific operation graph without sampling or changing its retained controls.</summary>
    /// <param name="curve">A present raw numeric source.</param>
    /// <param name="start">Inclusive source-time start, exactly representable as Float32.</param>
    /// <param name="stop">Inclusive source-time stop, exactly representable as Float32.</param>
    /// <param name="time">The caller's continuous time with its single Float32-store error already included.</param>
    /// <param name="result">Private fixed-width output for the source lanes.</param>
    internal static void Enclose(SceneGrannyCurve curve, float start, float stop, Node time, Span<Node> result)
        => Enclose(curve, start, stop, time, result, []);

    /// <summary>Also retains the common coefficient perturbations for optional cross-lane error propagation.</summary>
    /// <param name="curve">The unchanged raw numeric source.</param>
    /// <param name="start">Inclusive Float32 start on one selector branch.</param>
    /// <param name="stop">Inclusive Float32 stop on the same selector branch.</param>
    /// <param name="time">Continuous caller time including its one Float32-store error.</param>
    /// <param name="result">The unchanged independently certified scalar outputs.</param>
    /// <param name="coefficients">Either empty or one private correlation descriptor per output lane.</param>
    internal static void Enclose(SceneGrannyCurve curve, float start, float stop, Node time, Span<Node> result,
        Span<SceneGranny1SrtCertificateCoefficientLane> coefficients)
    {
        if (!coefficients.IsEmpty && coefficients.Length != curve.ComponentCount)
            throw new ArgumentException("Coefficient scratch must match the source width.", nameof(coefficients));
        coefficients.Clear();
        var selected = Select(curve.Times, start);
        if (selected != Select(curve.Times, stop))
            throw new NotSupportedException("A Granny SRT certificate cannot cross a source selector boundary.");
        if (curve.Degree == 0)
        {
            for (var lane = 0; lane < curve.ComponentCount; lane++) result[lane] = Control(curve, selected, lane);
            return;
        }
        double t0 = Knot(curve.Times, selected), t1 = Knot(curve.Times, selected - 1);
        if (curve.Degree == 1)
        {
            var amount = Divide(Subtract(time, Node.Constant(t1)), t0 - t1);
            for (var lane = 0; lane < curve.ComponentCount; lane++)
            {
                var first = Control(curve, selected - 1, lane);
                var last = Control(curve, selected, lane);
                var original = Store(Add(Multiply(Subtract(Node.Constant(1), amount), first), Multiply(amount, last)));
                result[lane] = SceneGranny1SrtCertificateLinear.Refine(amount, first.Value.Low, last.Value.Low, original);
                if (!coefficients.IsEmpty)
                    coefficients[lane] = SceneGranny1SrtCertificateCoefficientLane.Linear(amount, first.Value.Low, last.Value.Low);
            }
            return;
        }
        double t2 = Knot(curve.Times, selected - 2), next = Knot(curve.Times, selected + 1);
        var delta = Store(Subtract(time, Node.Constant(t1)));
        var u = Store(Divide(delta, t0 - t1));
        var v = Divide(Subtract(time, Node.Constant(t2)), t0 - t2);
        var mix = Store(Subtract(Add(u, v), Multiply(v, u)));
        mix = SceneGranny1SrtCertificateMix.Refine(u, v, mix);
        var current = Multiply(Divide(delta, next - t1), u);
        var earlier = Subtract(Node.Constant(1), mix);
        var previous = Subtract(mix, current);
        for (var lane = 0; lane < curve.ComponentCount; lane++)
        {
            var first = Control(curve, selected - 2, lane);
            var middle = Control(curve, selected - 1, lane);
            var last = Control(curve, selected, lane);
            var original = Store(Add(Add(Multiply(earlier, first), Multiply(previous, middle)), Multiply(current, last)));
            result[lane] = SceneGranny1SrtCertificateQuadratic.Refine(mix, current,
                first.Value.Low, middle.Value.Low, last.Value.Low, original);
            if (!coefficients.IsEmpty)
                coefficients[lane] = SceneGranny1SrtCertificateCoefficientLane.Quadratic(mix, current,
                    first.Value.Low, middle.Value.Low, last.Value.Low);
        }
    }

    /// <summary>Finds the exact first equal-or-later knot and clamps only the selected control index.</summary>
    /// <param name="times">The finite nondecreasing immutable source knots.</param>
    /// <param name="seconds">The already stored Float32 caller time.</param>
    /// <returns>The source control index, including the final index after the domain.</returns>
    internal static int Select(IReadOnlyList<float> times, float seconds)
    {
        var lower = 0;
        var upper = times.Count;
        while (lower < upper)
        {
            var middle = lower + (upper - lower) / 2;
            if (times[middle] < seconds) lower = middle + 1;
            else upper = middle;
        }
        return Math.Min(lower, times.Count - 1);
    }

    /// <summary>Reproduces sequential binary64 prefix subtraction and individual Float32 knot stores.</summary>
    /// <param name="times">The nonempty original knot domain.</param>
    /// <param name="index">The source-relative control index, possibly in the fixed prefix or suffix.</param>
    /// <returns>The exact retained or padded knot used by the qualified sampler.</returns>
    private static float Knot(IReadOnlyList<float> times, int index)
    {
        if (index >= 0) return times[Math.Min(index, times.Count - 1)];
        double first = times[0];
        var minusOne = first - 1;
        var minusTwo = minusOne - 1;
        var value = (float)(index switch
        {
            -1 => minusOne,
            -2 => minusTwo,
            -3 => minusTwo - 1,
            _ => throw new ArgumentOutOfRangeException(nameof(index))
        });
        if (!float.IsFinite(value)) throw new NotSupportedException("A padded Granny source knot is nonfinite.");
        return value;
    }

    /// <summary>Reads the exact raw scalar with repeated prefix/suffix control ownership.</summary>
    /// <param name="curve">Immutable flattened source controls.</param>
    /// <param name="index">The source-relative control slot.</param>
    /// <param name="lane">One valid scalar lane.</param>
    /// <returns>An exact constant node, without rotation normalization.</returns>
    private static Node Control(SceneGrannyCurve curve, int index, int lane) =>
        Node.Constant(curve.ControlPoints[Math.Clamp(index, 0, curve.ControlPointCount - 1) * curve.ComponentCount + lane]);
}
