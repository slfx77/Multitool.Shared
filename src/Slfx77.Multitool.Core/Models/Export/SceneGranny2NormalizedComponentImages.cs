// SPDX-License-Identifier: 0BSD

using Bound = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;
using Node = Slfx77.Multitool.Core.Models.Export.SceneScalarTaylorNode;
using static Slfx77.Multitool.Core.Models.Export.SceneGranny2ImageRefinement;

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Retains component and squared-norm correlation in an admitted native polynomial pose finalizer.</summary>
/// <remarks>The complete original source-domain proof and stable contribution sign must already be admitted.
/// This optional image encloses each exact-real component times the native factor polynomial by a multivariate
/// mean-value form over the entire raw quaternion box. A separate graph charges the original ordered native
/// arithmetic and stores. It assumes no curve or time correlation and changes no source values or derivatives.
/// Work and stack storage are O(1); there is no enumeration, allocation, tolerance or additional work allowance.</remarks>
internal static class SceneGranny2NormalizedComponentImages
{
    /// <summary>Atomically intersects four completed rotation images with a correlated polynomial image.</summary>
    /// <param name="raw">Four admitted stored XYZW curve-output ranges before the fixed contribution sign.</param>
    /// <param name="precision">The unchanged PC24 or PC53 source operation precision.</param>
    /// <param name="rotationSigns">One admitted keep or negate sign for the entire nonsingleton source window.</param>
    /// <param name="original">Four admitted final component images; all remain unchanged if refinement is unavailable.</param>
    /// <param name="token">Cancels before fixed-size traversals and before atomic publication.</param>
    /// <exception cref="ArgumentException">Either quaternion span does not contain exactly four lanes.</exception>
    /// <exception cref="OperationCanceledException">No partially refined image is published.</exception>
    /// <remarks>The caller retains singleton-time behavior and all original source and branch admission.
    /// The full rounded norm's Float32 image must lie within the inclusive .9f through 1.1f branch; reciprocal
    /// unions, ambiguous signs, nonfinite arithmetic and inconsistent intersections retain the original images.
    /// Numeric sign reversal preserves the squared norm. Strict intersection comparisons preserve the original
    /// endpoint bits on ties, including signed zero. This O(1) proof never assumes an exactly unit quaternion.</remarks>
    internal static void TryContract(ReadOnlySpan<Bound> raw, SceneGranny2Precision precision, int rotationSigns,
        Span<Bound> original, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (raw.Length != 4) throw new ArgumentException("A raw rotation requires four lanes.", nameof(raw));
        if (original.Length != 4) throw new ArgumentException("A rotation requires four lanes.", nameof(original));
        if (precision is not (SceneGranny2Precision.Pc24 or SceneGranny2Precision.Pc53) ||
            rotationSigns is not (SceneGranny2FrameBounds.KeepRotationSign or SceneGranny2FrameBounds.NegateRotationSign)) return;

        Span<Node> inputs = stackalloc Node[4];
        Span<Bound> centers = stackalloc Bound[4];
        Span<Bound> deltas = stackalloc Bound[4];
        Span<Bound> image = stackalloc Bound[4];
        for (var lane = 0; lane < raw.Length; lane++)
        {
            token.ThrowIfCancellationRequested();
            if (!IsFinite(raw[lane]) || !IsFinite(original[lane])) return;
            var center = raw[lane].Center();
            if (!double.IsFinite(center) || center < raw[lane].Low || center > raw[lane].High) return;
            inputs[lane] = ExactImage(raw[lane]);
            centers[lane] = Bound.Exact(center);
            deltas[lane] = raw[lane] - centers[lane];
        }

        try
        {
            var norm = NativeNorm(inputs, precision);
            // Monotone conversion encloses every actual branch store, including all preceding norm error.
            // The stored node below separately carries that conversion's loss into the factor error graph.
            var storedLow = (float)norm.LowInclusive;
            var storedHigh = (float)norm.HighInclusive;
            if (!(storedLow >= .9f && storedHigh <= 1.1f)) return;
            var storedNorm = norm.StoreFloat32();
            storedNorm.RequireFinite();
            var factor = SceneGranny2NormalizationImages.NativePolynomialFactor(storedNorm, precision);
            var squaredNorm = ReferenceNorm(raw);
            var polynomial = SceneGranny2NormalizationImages.PolynomialReference(squaredNorm);
            var derivative = PolynomialDerivative(squaredNorm);
            var centerFactor = SceneGranny2NormalizationImages.PolynomialReference(ReferenceNorm(centers));
            var negate = rotationSigns == SceneGranny2FrameBounds.NegateRotationSign;
            for (var lane = 0; lane < image.Length; lane++)
            {
                token.ThrowIfCancellationRequested();
                var reference = MeanValue(raw, centers, deltas, lane, polynomial, derivative, centerFactor);
                var component = inputs[lane];
                if (negate)
                {
                    reference = Bound.Exact(0) - reference;
                    component = Node.Constant(0).Subtract(component);
                }
                var execution = Round(factor.Multiply(component), precision).StoreFloat32();
                execution.RequireFinite();
                var candidate = reference + Bound.Around(0, execution.Error);
                if (!IsFinite(candidate)) return;
                var prior = original[lane];
                var low = candidate.Low > prior.Low ? candidate.Low : prior.Low;
                var high = candidate.High < prior.High ? candidate.High : prior.High;
                if (low > high) return;
                image[lane] = Bound.FromBounds(low, high);
            }
        }
        catch (NotSupportedException)
        {
            token.ThrowIfCancellationRequested();
            return;
        }
        catch (ArithmeticException)
        {
            token.ThrowIfCancellationRequested();
            return;
        }
        token.ThrowIfCancellationRequested();
        image.CopyTo(original);
    }

    /// <summary>Encloses the native z-squared, y-squared, x-squared, w-squared norm and every ordered rounding.</summary>
    /// <param name="raw">The four actual stored input images, seeded with no preceding execution error.</param>
    /// <param name="precision">The unchanged native arithmetic policy.</param>
    /// <returns>The retained norm graph before its branch-only Float32 store.</returns>
    /// <exception cref="NotSupportedException">The optional native arithmetic cannot be enclosed finitely.</exception>
    private static Node NativeNorm(ReadOnlySpan<Node> raw, SceneGranny2Precision precision)
    {
        var norm = Round(Round(raw[2].Multiply(raw[2]), precision)
            .Add(Round(raw[1].Multiply(raw[1]), precision)), precision);
        norm = Round(norm.Add(Round(raw[0].Multiply(raw[0]), precision)), precision);
        return Round(norm.Add(Round(raw[3].Multiply(raw[3]), precision)), precision);
    }

    /// <summary>Encloses the exact-real squared norm while retaining each square's repeated-operand identity.</summary>
    /// <param name="raw">Four component intervals or exact midpoint constants.</param>
    /// <returns>The outward squared-norm reference interval.</returns>
    private static Bound ReferenceNorm(ReadOnlySpan<Bound> raw) =>
        raw[2].Square() + raw[1].Square() + raw[0].Square() + raw[3].Square();

    /// <summary>Encloses the exact derivative of the centered factor polynomial with respect to squared norm.</summary>
    /// <param name="norm">The complete squared-norm reference interval.</param>
    /// <returns>The outward image of -.5 + .75d - .9375d-squared + .25d-cubed, where d is norm minus one.</returns>
    private static Bound PolynomialDerivative(Bound norm)
    {
        var delta = norm - Bound.Exact(1);
        return Bound.Exact(-.5) + delta * (Bound.Exact(.75) + delta *
            (Bound.Exact(-.9375) + delta * Bound.Exact(.25)));
    }

    /// <summary>Encloses one component polynomial by its midpoint value and its complete box gradient.</summary>
    /// <param name="raw">The convex raw quaternion box containing every source input.</param>
    /// <param name="centers">Exact binary64 midpoint constants lying inside that box.</param>
    /// <param name="deltas">Outward component displacements from those constants.</param>
    /// <param name="lane">The output component ordinal.</param>
    /// <param name="polynomial">The factor polynomial over the full squared-norm box.</param>
    /// <param name="derivative">Its derivative over the same box.</param>
    /// <param name="centerFactor">The factor polynomial at the midpoint quaternion.</param>
    /// <returns>An outward exact-real component image before separately charged source execution error.</returns>
    /// <remarks>The own-component derivative is P(s) + 2*q-lane-squared*P'(s); each cross derivative is
    /// 2*q-lane*q-other*P'(s). The mean-value theorem applies along every midpoint-to-input segment in the box.</remarks>
    private static Bound MeanValue(ReadOnlySpan<Bound> raw, ReadOnlySpan<Bound> centers,
        ReadOnlySpan<Bound> deltas, int lane, Bound polynomial, Bound derivative, Bound centerFactor)
    {
        var result = centers[lane] * centerFactor;
        for (var other = 0; other < raw.Length; other++)
        {
            var gradient = other == lane
                ? polynomial + Bound.Exact(2) * raw[lane].Square() * derivative
                : Bound.Exact(2) * raw[lane] * raw[other] * derivative;
            result += gradient * deltas[other];
        }
        return result;
    }

    /// <summary>Checks whether an optional interval is finite, ordered and suitable for intersection.</summary>
    /// <param name="value">The interval to inspect.</param><returns>True for two ordered finite endpoints.</returns>
    private static bool IsFinite(Bound value) =>
        double.IsFinite(value.Low) && double.IsFinite(value.High) && value.Low <= value.High;
}
