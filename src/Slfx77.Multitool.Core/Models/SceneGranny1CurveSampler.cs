// SPDX-License-Identifier: 0BSD

using System.Diagnostics.CodeAnalysis;

namespace Slfx77.Multitool.Core.Models;

/// <summary>Evaluates retained numeric controls using the qualified Granny 1.2b PC padded-curve operation policy.</summary>
/// <remarks>
///     This policy follows the Jimmy Negatron PC runtime's constructor/selector and degree-zero through degree-two
///     arithmetic: selection uses incoming binary64 time, evaluation separately stores it as Float32, and the quadratic
///     dt, u and mix intermediates have explicit Float32 stores. Other operations use binary64 in their stated order.
///     It models the qualified finite PC53/round-to-nearest domain, not every x87 exponent/subnormal behavior or runtime
///     revision. Source quaternion controls remain raw; this method performs no fast normalization or SRT composition.
///     The payload's legacy CurveDurationSeconds and KnotSelection are retained but not executed: this explicit policy
///     always uses inclusive selection and the native prefix/suffix padding. SceneGrannyCurve.Sample is unchanged.
/// </remarks>
public static class SceneGranny1CurveSampler
{
    /// <summary>Evaluates the padded source without allocating or modifying it, publishing only a complete finite vector.</summary>
    /// <param name="curve">Immutable width-one through width-four controls and finite nondecreasing source knots.</param>
    /// <param name="seconds">Finite binary64 source time, before any independent Float32 evaluation-time store.</param>
    /// <param name="destination">At least ComponentCount elements; trailing elements remain unchanged.</param>
    /// <param name="cancellationToken">Cancels before computation and immediately before publication.</param>
    /// <exception cref="ArgumentNullException">The source curve is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Source time is nonfinite.</exception>
    /// <exception cref="ArgumentException">The destination is shorter than the component width.</exception>
    /// <exception cref="ArithmeticException">A required divisor is exactly zero or an intermediate/output is nonfinite.</exception>
    /// <exception cref="OperationCanceledException">Sampling is canceled; no destination element changes.</exception>
    /// <remarks>
    ///     Time is not clamped: only the selected control index is bounded. Even singleton sources execute the selected
    ///     degree's arithmetic, including its padding and possible zero divisors. Time is O(log(control count) + width)
    ///     and auxiliary space is four stack scalars. No tolerance, constant shortcut or denominator substitution is used.
    /// </remarks>
    public static void Sample(SceneGrannyCurve curve, double seconds, Span<float> destination,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(curve);
        if (!double.IsFinite(seconds))
        {
            throw new ArgumentOutOfRangeException(nameof(seconds));
        }

        if (destination.Length < curve.ComponentCount)
        {
            throw new ArgumentException("The destination is shorter than the curve component domain.",
                nameof(destination));
        }

        var selected = Select(curve.Times, seconds);
        var evaluationTime = Store(seconds);
        Span<float> result = stackalloc float[4];
        if (curve.Degree == 0)
        {
            for (var component = 0; component < curve.ComponentCount; component++)
            {
                result[component] = Control(curve, selected, component);
            }
        }
        else if (curve.Degree == 1)
        {
            var priorTime = Knot(curve.Times, selected - 1);
            var amount = Divide((double)evaluationTime - priorTime, (double)Knot(curve.Times, selected) - priorTime);
            for (var component = 0; component < curve.ComponentCount; component++)
            {
                result[component] = Store((1 - amount) * Control(curve, selected - 1, component) +
                                          amount * Control(curve, selected, component));
            }
        }
        else
        {
            Quadratic(curve, selected, evaluationTime, result);
        }

        cancellationToken.ThrowIfCancellationRequested();
        result[..curve.ComponentCount].CopyTo(destination);
    }

    /// <summary>Finds the first equal-or-later actual knot using the unrounded incoming time, clamping only its index.</summary>
    /// <param name="times">The immutable, nonempty sorted Float32 source domain.</param>
    /// <param name="seconds">Finite binary64 selector time.</param>
    /// <returns>The original source control index, excluding the implicit prefix and suffix slots.</returns>
    private static int Select(IReadOnlyList<float> times, double seconds)
    {
        var lower = 0;
        var upper = times.Count;
        while (lower < upper)
        {
            var middle = lower + (upper - lower) / 2;
            if (times[middle] < seconds)
            {
                lower = middle + 1;
            }
            else
            {
                upper = middle;
            }
        }

        return Math.Min(lower, times.Count - 1);
    }

    /// <summary>Evaluates the three-control quadratic with the native dt, u and mix Float32 spill boundaries.</summary>
    /// <param name="curve">The source scalar controls.</param>
    /// <param name="selected">The control selected using binary64 time.</param>
    /// <param name="time">The separately stored Float32 evaluation time.</param>
    /// <param name="result">Unpublished, bounded stack storage for the complete vector.</param>
    private static void Quadratic(SceneGrannyCurve curve, int selected, float time, Span<float> result)
    {
        var weights = SceneGrannyStoredQuadratic.Calculate(time,
            Knot(curve.Times, selected - 2), Knot(curve.Times, selected - 1),
            Knot(curve.Times, selected), Knot(curve.Times, selected + 1),
            new SceneGrannyCurveArithmetic(false));
        for (var component = 0; component < curve.ComponentCount; component++)
        {
            result[component] = Store(weights.Earlier * Control(curve, selected - 2, component) +
                                      weights.Previous * Control(curve, selected - 1, component) +
                                      weights.Current * Control(curve, selected, component));
        }
    }

    /// <summary>Reads implicit first-minus-three/two/one padding or repeated terminal knots without building a padded array.</summary>
    /// <param name="times">The original nonempty source knots.</param>
    /// <param name="index">The source-relative index required by the admitted degree, including virtual padding.</param>
    /// <returns>The native knot after its individual Float32 store.</returns>
    private static float Knot(IReadOnlyList<float> times, int index)
    {
        if (index >= 0)
        {
            return times[Math.Min(index, times.Count - 1)];
        }

        double first = times[0];
        var minusOne = first - 1;
        var minusTwo = minusOne - 1;
        return Store(index switch
        {
            -1 => minusOne,
            -2 => minusTwo,
            -3 => minusTwo - 1,
            _ => throw new ArgumentOutOfRangeException(nameof(index))
        });
    }

    /// <summary>Reads an original control or the native repeated first/last padding without normalizing scalar values.</summary>
    /// <param name="curve">The immutable flattened source controls.</param>
    /// <param name="index">The source-relative control index, possibly in virtual padding.</param>
    /// <param name="component">A validated scalar lane within the source width.</param>
    /// <returns>The original Float32 scalar with its bit pattern unchanged.</returns>
    private static float Control(SceneGrannyCurve curve, int index, int component)
    {
        return curve.ControlPoints
            [Math.Clamp(index, 0, curve.ControlPointCount - 1) * curve.ComponentCount + component];
    }

    /// <summary>Executes a required binary64 division without inventing a zero-denominator fallback.</summary>
    /// <param name="numerator">The finite native numerator.</param>
    /// <param name="denominator">The exact required knot difference.</param>
    /// <returns>The finite quotient.</returns>
    /// <exception cref="ArithmeticException">The divisor is zero or the quotient is nonfinite.</exception>
    [SuppressMessage("Sonar", "S1244", Justification =
        "Only an exact zero divisor is invalid; an epsilon would change the qualified native source policy.")]
    private static double Divide(double numerator, double denominator)
    {
        if (denominator == 0)
        {
            throw new ArithmeticException("Granny 1 curve requires a nonzero knot divisor.");
        }

        var quotient = numerator / denominator;
        if (!double.IsFinite(quotient))
        {
            throw new ArithmeticException("Granny 1 curve division is not finite.");
        }

        return quotient;
    }

    /// <summary>Performs an explicit Float32 store and rejects nonfinite arithmetic before destination publication.</summary>
    /// <param name="value">The native binary64 intermediate.</param>
    /// <returns>The finite stored value, preserving signed zero.</returns>
    /// <exception cref="ArithmeticException">The intermediate or its Float32 representation is nonfinite.</exception>
    private static float Store(double value)
    {
        var stored = (float)value;
        if (!float.IsFinite(stored))
        {
            throw new ArithmeticException("Granny 1 curve storage is not finite.");
        }

        return stored;
    }
}
