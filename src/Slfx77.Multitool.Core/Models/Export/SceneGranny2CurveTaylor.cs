// SPDX-License-Identifier: 0BSD

using Bound = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;
using Node = Slfx77.Multitool.Core.Models.Export.SceneScalarTaylorNode;
using static Slfx77.Multitool.Core.Models.Export.SceneGranny2ImageRefinement;

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Retains source-time derivatives and separate runtime losses for one admitted native curve selector.</summary>
/// <remarks>
///     The parameter is exact stored source time. Derivatives belong to the exact-real reference graph, never to
///     rounded execution. Original PC24/PC53 operations, explicit Float32 stores and quaternion register W remain
///     separately charged. Clock mapping, pose accumulation, world composition and destination fidelity are excluded.
///     Original defined-domain admission runs before this additional certificate. Work is O(log(control count))
///     and auxiliary space is constant. An unavailable finite Taylor proof may conservatively refuse an admitted source.
/// </remarks>
internal static class SceneGranny2CurveTaylor
{
    /// <summary>Builds atomic component certificates after admitting every original curve operation.</summary>
    /// <param name="curve">The retained numeric or four-component quaternion source.</param>
    /// <param name="start">First included finite stored source time.</param>
    /// <param name="stop">Last included stored source time on the same native selector.</param>
    /// <param name="precision">The qualified native operation precision.</param>
    /// <param name="quaternion">Whether to retain quaternion control alignment and approximate normalization.</param>
    /// <param name="destination">At least ComponentCount lanes; trailing lanes remain unchanged.</param>
    /// <param name="token">Cancels admission, computation and atomic publication.</param>
    /// <exception cref="ArgumentException">A destination or quaternion width is invalid.</exception>
    /// <exception cref="ArgumentNullException">The source is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Time or precision is invalid.</exception>
    /// <exception cref="ArithmeticException">An original source operation or store fails.</exception>
    /// <exception cref="NotSupportedException">The original domain or additional finite certificate cannot be proved.</exception>
    /// <exception cref="OperationCanceledException">Cancellation leaves all destination lanes unchanged.</exception>
    internal static void Enclose(SceneGrannyCurve curve, float start, float stop,
        SceneGranny2Precision precision, bool quaternion, Span<Node> destination, CancellationToken token)
    {
        Span<Bound> admitted = stackalloc Bound[4];
        var capacity = Math.Min(admitted.Length, destination.Length);
        if (quaternion)
        {
            SceneGranny2CurveBounds.EncloseQuaternionDefined(curve, start, stop, precision, admitted[..capacity],
                token);
        }
        else
        {
            SceneGranny2CurveBounds.EncloseNumericDefined(curve, start, stop, precision, admitted[..capacity], token);
        }

        EncloseAdmitted(curve, start, stop, precision, quaternion, destination, token);
    }

    /// <summary>Reuses a complete native-domain premise while retaining selector and destination checks.</summary>
    /// <param name="curve">The unchanged source already covered by the caller's complete defined-domain proof.</param>
    /// <param name="start">First included stored source time within that proof.</param>
    /// <param name="stop">Last included stored time on the same original selector.</param>
    /// <param name="precision">The admitted source precision.</param>
    /// <param name="quaternion">The admitted channel interpretation.</param>
    /// <param name="destination">At least ComponentCount lanes; publication remains atomic.</param>
    /// <param name="token">Cancels before arithmetic and publication.</param>
    /// <exception cref="ArgumentException">A destination or quaternion width is invalid.</exception>
    /// <exception cref="ArgumentNullException">The source is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The interval or precision is invalid.</exception>
    /// <exception cref="NotSupportedException">A selector changes or the additional finite proof is unavailable.</exception>
    /// <remarks>This does not establish native definedness; only an owner retaining that exact source premise may use it.</remarks>
    internal static void EncloseAdmitted(SceneGrannyCurve curve, float start, float stop,
        SceneGranny2Precision precision, bool quaternion, Span<Node> destination, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(curve);
        if (!float.IsFinite(stop) || stop < start)
        {
            throw new ArgumentOutOfRangeException(nameof(stop));
        }

        if (destination.Length < curve.ComponentCount || (quaternion && curve.ComponentCount != 4))
        {
            throw new ArgumentException("The native curve or Taylor destination has an invalid width.",
                nameof(destination));
        }

        var selected = SceneGranny2CurveWindow.Select(curve, start, precision);
        if (selected != SceneGranny2CurveWindow.Select(curve, stop, precision))
        {
            throw new NotSupportedException("A Granny 2 Taylor graph requires one unchanged native selector.");
        }

        Span<Node> result = stackalloc Node[4];
        if (curve.ControlPointCount == 1 || curve.Degree == 0)
        {
            for (var lane = 0; lane < curve.ComponentCount; lane++)
            {
                result[lane] = Node.Constant(curve.ControlPoints[selected * curve.ComponentCount + lane]);
            }
        }
        else
        {
            Span<float> controls = stackalloc float[12];
            var arithmetic = new SceneGrannyCurveArithmetic(precision == SceneGranny2Precision.Pc24);
            if (quaternion)
            {
                SceneGranny2QuaternionSampler.Gather(curve, selected, controls, arithmetic);
            }
            else
            {
                GatherNumeric(curve, selected, controls);
            }

            Span<Node> blended = stackalloc Node[4];
            Blend(curve, selected, Node.Parameter(Bound.FromBounds(start, stop), 0), controls, blended, precision);
            for (var lane = 0; lane < curve.ComponentCount; lane++)
            {
                result[lane] = Store(blended[lane], precision);
            }

            if (quaternion)
            {
                Normalize(blended, result, precision);
            }
        }

        for (var lane = 0; lane < curve.ComponentCount; lane++)
        {
            result[lane].RequireFinite();
        }

        token.ThrowIfCancellationRequested();
        result[..curve.ComponentCount].CopyTo(destination);
    }

    /// <summary>Copies unchanged numeric controls with the native open-boundary repetition.</summary>
    /// <param name="curve">The admitted multi-control numeric source.</param>
    /// <param name="selected">Its stable upper control index.</param>
    /// <param name="controls">Private scratch for at most three complete controls.</param>
    private static void GatherNumeric(SceneGrannyCurve curve, int selected, Span<float> controls)
    {
        for (var control = 0; control <= curve.Degree; control++)
        {
            var offset = Math.Max(0, selected - curve.Degree + control) * curve.ComponentCount;
            for (var lane = 0; lane < curve.ComponentCount; lane++)
            {
                controls[control * curve.ComponentCount + lane] = curve.ControlPoints[offset + lane];
            }
        }
    }

    /// <summary>Evaluates the original weighted blend with precision-rounded constant knot divisors.</summary>
    /// <param name="curve">The admitted source with original knots.</param>
    /// <param name="selected">The stable native upper control index.</param>
    /// <param name="time">The exact shared source-time reference.</param>
    /// <param name="controls">The gathered source controls, already aligned only where required.</param>
    /// <param name="result">Private pre-store register lanes.</param>
    /// <param name="precision">The unchanged native operation precision.</param>
    private static void Blend(SceneGrannyCurve curve, int selected, Node time, ReadOnlySpan<float> controls,
        Span<Node> result, SceneGranny2Precision precision)
    {
        var arithmetic = new SceneGrannyCurveArithmetic(precision == SceneGranny2Precision.Pc24);
        var previous = curve.Times[selected - 1];
        var current = curve.Times[selected];
        var divisor = arithmetic.Subtract(current, previous);
        var delta = Round(time.Subtract(Node.Constant(previous)), precision);
        if (curve.Degree == 1)
        {
            var amount = Divide(delta, divisor, precision);
            var inverse = Round(Node.Constant(1).Subtract(amount), precision);
            for (var lane = 0; lane < curve.ComponentCount; lane++)
            {
                var a = Node.Constant(controls[lane]);
                var b = Node.Constant(controls[curve.ComponentCount + lane]);
                var first = Round(inverse.Multiply(a), precision);
                var last = Round(amount.Multiply(b), precision);
                var original = Round(first.Add(last), precision);
                result[lane] = Correlate(original, a.Add(amount.Multiply(b.Subtract(a))));
            }

            return;
        }

        var earlier = curve.Times[Math.Max(0, selected - 2)];
        var next = curve.Times[Math.Min(curve.ControlPointCount - 1, selected + 1)];
        delta = Store(delta, precision);
        var u = Store(Divide(delta, divisor, precision), precision);
        var v = Divide(Round(time.Subtract(Node.Constant(earlier)), precision),
            arithmetic.Subtract(current, earlier), precision);
        var mix = Store(Round(Round(u.Add(v), precision).Subtract(Round(v.Multiply(u), precision)), precision),
            precision);
        var final = Round(Divide(delta, arithmetic.Subtract(next, previous), precision).Multiply(u), precision);
        var firstWeight = Round(Node.Constant(1).Subtract(mix), precision);
        var secondWeight = Round(mix.Subtract(final), precision);
        for (var lane = 0; lane < curve.ComponentCount; lane++)
        {
            var a = Node.Constant(controls[lane]);
            var b = Node.Constant(controls[curve.ComponentCount + lane]);
            var c = Node.Constant(controls[2 * curve.ComponentCount + lane]);
            var first = Round(firstWeight.Multiply(a), precision);
            var second = Round(secondWeight.Multiply(b), precision);
            var third = Round(final.Multiply(c), precision);
            var original = Round(Round(first.Add(second), precision).Add(third), precision);
            result[lane] = Correlate(original,
                a.Add(mix.Multiply(b.Subtract(a))).Add(final.Multiply(c.Subtract(b))));
        }
    }

    /// <summary>Contracts an identical ideal reference while retaining every original runtime rounding loss.</summary>
    /// <param name="original">The completed, ordered native blend graph and its unchanged error allowance.</param>
    /// <param name="equivalent">An algebraically identical anchored reference using the same controls and weights.</param>
    /// <returns>The intersected reference and derivatives, or the original node if any intersection is unavailable.</returns>
    /// <remarks>
    ///     Round and Store preserve the ideal function. Anchoring at a control avoids treating complementary weights
    ///     independently, especially for nearly equal controls. The alternative graph supplies no runtime error bound.
    ///     This optional contraction takes constant time and space and never changes source-domain admission.
    /// </remarks>
    private static Node Correlate(Node original, Node equivalent)
    {
        var value = Intersect(original.Value, equivalent.Value);
        var first = Intersect(original.First, equivalent.First);
        var second = Intersect(original.Second, equivalent.Second);
        return value is { } v && first is { } d1 && second is { } d2
            ? new Node(v, d1, d2, original.Error)
            : original;
    }

    /// <summary>Intersects two independently enclosing intervals without rounding their existing endpoints.</summary>
    /// <param name="original">The enclosure from the original ideal operation graph.</param>
    /// <param name="equivalent">The enclosure from its algebraically identical anchored form.</param>
    /// <returns>A finite ordered intersection, or null when the optional contraction is unavailable.</returns>
    private static Bound? Intersect(Bound original, Bound equivalent)
    {
        var low = Math.Max(original.Low, equivalent.Low);
        var high = Math.Min(original.High, equivalent.High);
        return double.IsFinite(low) && double.IsFinite(high) && low <= high
            ? Bound.FromBounds(low, high)
            : null;
    }

    /// <summary>Retains xyz memory stores and register W in the native approximate quaternion normalization.</summary>
    /// <param name="blended">The complete pre-store register graph.</param>
    /// <param name="stored">Private stored input lanes replaced by final stored quaternion certificates.</param>
    /// <param name="precision">The original native operation precision.</param>
    private static void Normalize(ReadOnlySpan<Node> blended, Span<Node> stored, SceneGranny2Precision precision)
    {
        var norm = Round(Round(stored[0].Multiply(stored[0]), precision)
            .Add(Round(stored[1].Multiply(stored[1]), precision)), precision);
        norm = Round(norm.Add(Round(stored[2].Multiply(stored[2]), precision)), precision);
        norm = Round(norm.Add(Round(blended[3].Multiply(blended[3]), precision)), precision);
        var factor = Round(Round(Node.Constant(3).Subtract(norm), precision).Multiply(Node.Constant(.5)), precision);
        for (var lane = 0; lane < 4; lane++)
        {
            stored[lane] = Store(Round(factor.Multiply(stored[lane]), precision), precision);
        }
    }

    /// <summary>Divides the reference and derivatives by one actual positive native constant before charging division.</summary>
    /// <param name="value">The numerator and its already charged execution losses.</param>
    /// <param name="divisor">An admitted native knot subtraction, retained exactly as a constant.</param>
    /// <param name="precision">The original operation precision.</param>
    /// <returns>A finite quotient reference with the original division's rounding allowance.</returns>
    /// <exception cref="ArithmeticException">The required native divisor is not positive and finite.</exception>
    /// <exception cref="NotSupportedException">The additional error certificate cannot remain finite.</exception>
    private static Node Divide(Node value, double divisor, SceneGranny2Precision precision)
    {
        if (!(divisor > 0) || !double.IsFinite(divisor))
        {
            throw new ArithmeticException("Granny 2 source requires a positive finite knot divisor.");
        }

        var denominator = Bound.Exact(divisor);
        return Round(new Node(value.Value / denominator, value.First / denominator, value.Second / denominator,
            (Bound.Exact(value.Error) / denominator).High), precision);
    }

    /// <summary>Admits an explicit Float32 store and retains proved representability of its rounded native register.</summary>
    /// <param name="value">The original rounded register; blend correlation changes only its ideal reference enclosures.</param>
    /// <param name="precision">The explicit Round precision retained by every caller, including after blend correlation.</param>
    /// <returns>The unchanged reference derivatives with the store's additional rounding allowance.</returns>
    /// <exception cref="NotSupportedException">The widened register value has no finite stored certificate.</exception>
    private static Node Store(Node value, SceneGranny2Precision precision)
    {
        var result = StoreRoundedRegister(value, precision);
        result.RequireFinite();
        return result;
    }
}
