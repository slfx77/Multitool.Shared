// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Models;

/// <summary>Samples original Granny 2 numeric controls with explicit noncycling boundaries and source operation precision.</summary>
/// <remarks>
///     The qualified 2.4.0.10 raw path does not normalize or align signs. A complete nine-component scale/shear
///     is represented by three width-three row curves with identical source knots. No quaternion, matrix, control
///     accumulation or playback-clock policy is inferred from a numeric curve.
/// </remarks>
public static class SceneGranny2NumericSampler
{
    /// <summary>Evaluates unchanged source controls and publishes a complete numeric result only after successful sampling.</summary>
    /// <param name="curve">The bounded immutable degree-zero, linear or quadratic numeric source.</param>
    /// <param name="seconds">Finite time in the original knot interval; a singleton accepts any finite time.</param>
    /// <param name="precision">The explicit PC24 or PC53 operation precision.</param>
    /// <param name="destination">At least ComponentCount slots; trailing slots are left unchanged.</param>
    /// <param name="cancellationToken">Cancels before sampling and before publication.</param>
    /// <exception cref="ArgumentNullException">The source curve is null.</exception>
    /// <exception cref="ArgumentException">The destination is shorter than the source width.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Time or precision is outside the qualified domain.</exception>
    /// <exception cref="ArithmeticException">A required divisor, intermediate or Float32 result is not representable.</exception>
    /// <exception cref="OperationCanceledException">Sampling is canceled; the destination is unchanged.</exception>
    /// <remarks>
    ///     Time is O(log(control count) + component count); auxiliary space is constant. Linear weights retain
    ///     their operation precision until the final lane store. Quadratic sampling preserves the native coefficient
    ///     stores. CurveDurationSeconds and KnotSelection describe the generic policy and do not override this one.
    /// </remarks>
    public static void Sample(SceneGrannyCurve curve, float seconds, SceneGranny2Precision precision,
        Span<float> destination, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(curve);
        if (destination.Length < curve.ComponentCount)
        {
            throw new ArgumentException("The destination is shorter than the curve component domain.",
                nameof(destination));
        }

        var selected = SceneGranny2CurveWindow.Select(curve, seconds, precision);
        Span<float> result = stackalloc float[4];
        var width = curve.ComponentCount;
        if (curve.ControlPointCount == 1 || curve.Degree == 0)
        {
            for (var lane = 0; lane < width; lane++)
            {
                result[lane] = curve.ControlPoints[selected * width + lane];
            }
        }
        else
        {
            var arithmetic = new SceneGrannyCurveArithmetic(precision == SceneGranny2Precision.Pc24);
            if (curve.Degree == 1)
            {
                SampleLinear(curve, seconds, selected, result, arithmetic);
            }
            else
            {
                SampleQuadratic(curve, seconds, selected, result, arithmetic);
            }
        }

        cancellationToken.ThrowIfCancellationRequested();
        result[..width].CopyTo(destination);
    }

    /// <summary>Combines the active pair without introducing a Float32 store for either interpolation weight.</summary>
    /// <param name="curve">The owned multi-control linear source.</param>
    /// <param name="seconds">Admitted source time.</param>
    /// <param name="selected">The original upper control index, at least one.</param>
    /// <param name="result">Private result scratch.</param>
    /// <param name="arithmetic">The selected source operation precision.</param>
    private static void SampleLinear(SceneGrannyCurve curve, float seconds, int selected, Span<float> result,
        SceneGrannyCurveArithmetic arithmetic)
    {
        var previousTime = curve.Times[selected - 1];
        var amount = arithmetic.Divide(arithmetic.Subtract(seconds, previousTime),
            arithmetic.Subtract(curve.Times[selected], previousTime));
        var inverse = arithmetic.Subtract(1, amount);
        var width = curve.ComponentCount;
        for (var lane = 0; lane < width; lane++)
        {
            var previous = curve.ControlPoints[(selected - 1) * width + lane];
            var current = curve.ControlPoints[selected * width + lane];
            result[lane] = SceneGrannyCurveArithmetic.Store(arithmetic.Add(
                arithmetic.Multiply(inverse, previous), arithmetic.Multiply(amount, current)));
        }
    }

    /// <summary>Repeats open boundary knots and controls while retaining the source's coefficient and lane operation order.</summary>
    /// <param name="curve">The owned multi-control quadratic source.</param>
    /// <param name="seconds">Admitted source time.</param>
    /// <param name="selected">The original upper control index, at least one.</param>
    /// <param name="result">Private result scratch.</param>
    /// <param name="arithmetic">The selected source operation precision.</param>
    private static void SampleQuadratic(SceneGrannyCurve curve, float seconds, int selected, Span<float> result,
        SceneGrannyCurveArithmetic arithmetic)
    {
        var earlier = Math.Max(0, selected - 2);
        var weights = SceneGrannyStoredQuadratic.Calculate(seconds, curve.Times[earlier], curve.Times[selected - 1],
            curve.Times[selected], curve.Times[Math.Min(curve.ControlPointCount - 1, selected + 1)], arithmetic);
        var width = curve.ComponentCount;
        for (var lane = 0; lane < width; lane++)
        {
            var first = arithmetic.Multiply(weights.Earlier, curve.ControlPoints[earlier * width + lane]);
            var second = arithmetic.Multiply(weights.Previous, curve.ControlPoints[(selected - 1) * width + lane]);
            var third = arithmetic.Multiply(weights.Current, curve.ControlPoints[selected * width + lane]);
            result[lane] = SceneGrannyCurveArithmetic.Store(arithmetic.Add(arithmetic.Add(first, second), third));
        }
    }
}
