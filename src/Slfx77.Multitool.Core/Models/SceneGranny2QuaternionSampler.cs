// SPDX-License-Identifier: 0BSD

using System.Numerics;

namespace Slfx77.Multitool.Core.Models;

/// <summary>Samples retained Granny 2 quaternion curves using the qualified open-boundary operation sequence.</summary>
/// <remarks>
/// The policy follows the LCP PC Granny 2.4.0.10 noncycling curve API. It retains original controls,
/// inclusive knot ownership, boundary-only sign alignment, and approximate normalization with the fourth
/// component held through the norm calculation. It does not simulate model control accumulation,
/// neighboring loop curves, world transforms, or skinning. Generic and Granny 1 sampling remain separate.
/// </remarks>
public static class SceneGranny2QuaternionSampler
{
    /// <summary>Evaluates a source quaternion without resampling, exact normalization, or source mutation.</summary>
    /// <param name="curve">An immutable four-component degree-zero through degree-two source curve.</param>
    /// <param name="seconds">Finite Float32 time within the source knot interval; a singleton accepts any finite time.</param>
    /// <param name="precision">The explicit PC24 or PC53 arithmetic policy.</param>
    /// <param name="cancellationToken">Cancels before sampling and before returning the complete quaternion.</param>
    /// <returns>The native-policy components, which need not have exact unit length.</returns>
    /// <exception cref="ArgumentNullException">The source curve is null.</exception>
    /// <exception cref="ArgumentException">The source width is not four.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Time or precision is outside the qualified domain.</exception>
    /// <exception cref="ArithmeticException">A required divisor or intermediate is invalid, or output is nonfinite.</exception>
    /// <exception cref="OperationCanceledException">Cancellation was requested.</exception>
    /// <remarks>Time is O(log(control count)) and auxiliary space is constant. CurveDurationSeconds and
    /// KnotSelection belong to the payload's generic sampler; this explicit policy uses original terminal knots.</remarks>
    public static Quaternion Sample(SceneGrannyCurve curve, float seconds, SceneGranny2Precision precision,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(curve);
        if (curve.ComponentCount != 4) throw new ArgumentException("A quaternion curve requires four components.", nameof(curve));
        if (!float.IsFinite(seconds)) throw new ArgumentOutOfRangeException(nameof(seconds));
        if (!Enum.IsDefined(precision)) throw new ArgumentOutOfRangeException(nameof(precision));
        var count = curve.ControlPointCount;
        if (count > 1 && (seconds < curve.Times[0] || seconds > curve.Times[^1]))
            throw new ArgumentOutOfRangeException(nameof(seconds), "Noncycling Granny 2 time must remain within the original knots.");
        if (count == 1 || curve.Degree == 0)
        {
            var offset = (count == 1 ? 0 : Select(curve.Times, seconds)) * 4;
            var result = new Quaternion(curve.ControlPoints[offset], curve.ControlPoints[offset + 1],
                curve.ControlPoints[offset + 2], curve.ControlPoints[offset + 3]);
            cancellationToken.ThrowIfCancellationRequested();
            return result;
        }

        var arithmetic = new SceneGrannyCurveArithmetic(precision == SceneGranny2Precision.Pc24);
        var selected = Select(curve.Times, seconds);
        Span<float> controls = stackalloc float[12];
        Gather(curve, selected, controls, arithmetic);
        Span<double> blended = stackalloc double[4];
        if (curve.Degree == 1)
        {
            var previous = curve.Times[selected - 1];
            var amount = arithmetic.Divide(arithmetic.Subtract(seconds, previous),
                arithmetic.Subtract(curve.Times[selected], previous));
            var inverse = arithmetic.Subtract(1, amount);
            for (var lane = 0; lane < 4; lane++)
                blended[lane] = arithmetic.Add(arithmetic.Multiply(inverse, controls[lane]),
                    arithmetic.Multiply(amount, controls[4 + lane]));
        }
        else
        {
            var weights = SceneGrannyStoredQuadratic.Calculate(seconds,
                curve.Times[Math.Max(0, selected - 2)], curve.Times[selected - 1], curve.Times[selected],
                curve.Times[Math.Min(count - 1, selected + 1)], arithmetic);
            for (var lane = 0; lane < 4; lane++)
                blended[lane] = arithmetic.Add(arithmetic.Add(arithmetic.Multiply(weights.Earlier, controls[lane]),
                    arithmetic.Multiply(weights.Previous, controls[4 + lane])),
                    arithmetic.Multiply(weights.Current, controls[8 + lane]));
        }

        var normalized = Normalize(blended, arithmetic);
        cancellationToken.ThrowIfCancellationRequested();
        return normalized;
    }

    /// <summary>Finds the first equal-or-later knot among the native sampler's indices one through the final index.</summary>
    /// <param name="times">At least two sorted finite source knots.</param><param name="seconds">An admitted source time.</param>
    /// <returns>The selected source control index, which is always at least one.</returns>
    private static int Select(IReadOnlyList<float> times, float seconds)
    {
        var lower = 1;
        var upper = times.Count - 1;
        while (lower < upper)
        {
            var middle = lower + (upper - lower) / 2;
            if (times[middle] < seconds) lower = middle + 1;
            else upper = middle;
        }

        return lower;
    }

    /// <summary>Copies the active controls, repeating open boundaries and applying native sign alignment only to padded windows.</summary>
    /// <param name="curve">The unchanged source payload.</param><param name="selected">The admitted selected knot.</param>
    /// <param name="controls">Private scratch for the degree plus one quaternion controls.</param>
    /// <param name="arithmetic">Precision used by the boundary alignment dot product.</param>
    private static void Gather(SceneGrannyCurve curve, int selected, Span<float> controls,
        SceneGrannyCurveArithmetic arithmetic)
    {
        var degree = curve.Degree;
        for (var control = 0; control <= degree; control++)
        {
            var offset = Math.Clamp(selected - degree + control, 0, curve.ControlPointCount - 1) * 4;
            for (var lane = 0; lane < 4; lane++) controls[control * 4 + lane] = curve.ControlPoints[offset + lane];
        }

        if (selected >= degree && selected + degree <= curve.ControlPointCount) return;
        for (var control = 1; control <= degree; control++)
        {
            var previous = (control - 1) * 4;
            var current = control * 4;
            var dot = arithmetic.Multiply(controls[previous + 3], controls[current + 3]);
            for (var lane = 2; lane >= 0; lane--)
                dot = arithmetic.Add(dot, arithmetic.Multiply(controls[previous + lane], controls[current + lane]));
            if (dot < 0)
                for (var lane = 0; lane < 4; lane++) controls[current + lane] = -controls[current + lane];
        }
    }

    /// <summary>Applies the observed approximate normalization with xyz stores and a separately retained register w.</summary>
    /// <param name="blended">Four finite register values from the ordered interpolation.</param>
    /// <param name="arithmetic">The explicit source operation precision.</param>
    /// <returns>Finite components after each final Float32 store; no exact-length correction is applied.</returns>
    private static Quaternion Normalize(ReadOnlySpan<double> blended, SceneGrannyCurveArithmetic arithmetic)
    {
        Span<float> stored = stackalloc float[4];
        for (var lane = 0; lane < 4; lane++) stored[lane] = SceneGrannyCurveArithmetic.Store(blended[lane]);
        var norm = arithmetic.Add(arithmetic.Multiply(stored[0], stored[0]), arithmetic.Multiply(stored[1], stored[1]));
        norm = arithmetic.Add(norm, arithmetic.Multiply(stored[2], stored[2]));
        norm = arithmetic.Add(norm, arithmetic.Multiply(blended[3], blended[3]));
        var factor = arithmetic.Multiply(arithmetic.Subtract(3, norm), 0.5);
        for (var lane = 0; lane < 4; lane++) stored[lane] = SceneGrannyCurveArithmetic.Store(arithmetic.Multiply(factor, stored[lane]));
        return new Quaternion(stored[0], stored[1], stored[2], stored[3]);
    }
}
