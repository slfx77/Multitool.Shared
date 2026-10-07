// SPDX-License-Identifier: 0BSD

using Bound = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;
using Node = Slfx77.Multitool.Core.Models.Export.SceneScalarTaylorNode;

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Retains quaternion correlation across a point's complete native SSE rotation dot.</summary>
/// <remarks>The point is an exact-real coefficient, not a newly executed point transform. For any stored
/// quaternion q=(v,w), its ideal row-vector rotation is p+2*(v*(v dot p)-p*(v dot v)+w*(v cross p));
/// no unit length or normalization is assumed. The existing SSE graph bounds the deviation of each actual
/// stored basis lane from that polynomial. All upstream quaternion execution is already inside the supplied
/// stored ranges. Work and scratch storage are O(1): at most two complete nine-lane native graphs and three
/// four-variable mean-value bounds per alternative, within one already charged native ancestor visit. A
/// qualified source frame may also retain its raw normalization box and already computed basis errors for
/// three additional mean-value bounds, without repeating normalization or any native operation.</remarks>
internal static class SceneGranny2SsePointImages
{
    /// <summary>Intersects an admitted translated SSE point image with a complete quaternion-correlated image.</summary>
    /// <param name="frame">The unchanged stored native frame, including any complete contribution-sign alternatives.</param>
    /// <param name="point">Three finite exact-real point coefficient intervals before this native edge.</param>
    /// <param name="original">Three admitted translation-plus-point-times-stored-basis intervals, published atomically.</param>
    /// <param name="token">Cancels before each alternative, each axis and final publication.</param>
    /// <returns>True when a complete finite intersection is published; false retains every original lane.</returns>
    /// <exception cref="ArgumentNullException">The frame is null.</exception>
    /// <exception cref="ArgumentException">The point or result does not contain exactly three lanes.</exception>
    /// <exception cref="OperationCanceledException">Cancellation retains every original result lane.</exception>
    /// <remarks>The caller must first complete CopySseRotationBounds and all original world-lane rounding
    /// charges. This optional proof changes only the exact-real point image; those world execution losses remain
    /// unchanged. Basis errors reuse every original RN64 operation and Float32 store, including gradual
    /// underflow without FTZ. No extra point store, x87 substitution, source sample or retained cache is added.
    /// The stored-quaternion proof completes before any retained raw-normalization image is considered. That
    /// second image is intersected atomically and falls back to the completed first proof if unavailable.
    /// Unsupported dispatch, nonfinite optional arithmetic or any disjoint lane retains the complete prior image.</remarks>
    internal static bool TryContract(SceneGranny2FrameBounds frame, ReadOnlySpan<Bound> point,
        Span<Bound> original, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(frame);
        if (point.Length != 3 || original.Length != 3)
            throw new ArgumentException("An SSE point image requires three input and result lanes.");
        if ((frame.Components & SceneGranny2TransformComponents.Rotation) == 0 ||
            (frame.Components & SceneGranny2TransformComponents.ScaleShear) != 0) return false;
        for (var axis = 0; axis < 3; axis++)
            if (!Finite(point[axis]) || !Finite(original[axis])) return false;
        Span<Bound> quaternion = stackalloc Bound[4];
        Span<Bound> candidate = stackalloc Bound[3];
        Span<Bound> alternative = stackalloc Bound[3];
        var first = true;
        try
        {
            for (var sign = SceneGranny2FrameBounds.KeepRotationSign; sign <= SceneGranny2FrameBounds.NegateRotationSign; sign <<= 1)
            {
                token.ThrowIfCancellationRequested();
                if ((frame.RotationSigns & sign) == 0) continue;
                frame.CopyRotationAlternative(sign, quaternion);
                if (!TryEnclose(quaternion, point, frame.Translation, alternative, token)) return false;
                for (var axis = 0; axis < 3; axis++)
                    candidate[axis] = first ? alternative[axis] : Bound.FromBounds(
                        Math.Min(candidate[axis].Low, alternative[axis].Low), Math.Max(candidate[axis].High, alternative[axis].High));
                first = false;
            }
            for (var axis = 0; axis < 3; axis++)
            {
                var low = candidate[axis].Low > original[axis].Low ? candidate[axis].Low : original[axis].Low;
                var high = candidate[axis].High < original[axis].High ? candidate[axis].High : original[axis].High;
                if (!Finite(candidate[axis]) || low > high) return false;
                candidate[axis] = Bound.FromBounds(low, high);
            }
            TryContractNormalized(frame, point, candidate, token);
        }
        catch (NotSupportedException)
        {
            token.ThrowIfCancellationRequested();
            return false;
        }
        catch (ArithmeticException)
        {
            token.ThrowIfCancellationRequested();
            return false;
        }
        token.ThrowIfCancellationRequested();
        candidate.CopyTo(original);
        return true;
    }

    /// <summary>Retains the common polynomial normalization factor across the entire exact-real point dot.</summary>
    /// <param name="frame">The admitted frame and its optional immutable raw-box/native-error evidence.</param>
    /// <param name="point">Three complete point ranges, held fixed along each raw-quaternion segment.</param>
    /// <param name="original">The completed stored-quaternion point proof; changed only by a complete intersection.</param>
    /// <param name="token">Cancels each axis and atomic publication.</param>
    /// <exception cref="OperationCanceledException">No partial normalized intersection is published.</exception>
    /// <remarks>For the factored quadratic G, F=p+P(s)^2*G and dF/dr-j=P(s)^2*dG/dr-j+
    /// 4*r-j*P(s)*P'(s)*G, where s is the exact-real sum of raw squares. The mean-value theorem uses
    /// the full convex raw box and assumes no relation between point, quaternion components or time.
    /// Global contribution negation cancels. The retained native errors already cover norm/factor rounding,
    /// component stores and every original SSE operation; their point-weighted sum is added once. Work and
    /// scratch are O(1), within the existing ancestor charge, with no native reevaluation or point store.
    /// Unavailable or inconsistent normalized evidence retains the complete first proof.</remarks>
    private static void TryContractNormalized(SceneGranny2FrameBounds frame, ReadOnlySpan<Bound> point,
        Span<Bound> original, CancellationToken token)
    {
        if (frame.NormalizedRotationEvidence is not { } evidence) return;
        var raw = evidence.Raw;
        var errors = evidence.SseErrors;
        Span<Bound> center = stackalloc Bound[4];
        Span<Bound> delta = stackalloc Bound[4];
        Span<Bound> candidate = stackalloc Bound[3];
        for (var lane = 0; lane < raw.Length; lane++)
        {
            var midpoint = raw[lane].Center();
            if (!double.IsFinite(midpoint) || midpoint < raw[lane].Low || midpoint > raw[lane].High) return;
            center[lane] = Bound.Exact(midpoint);
            delta[lane] = raw[lane] - center[lane];
        }
        try
        {
            var norm = SceneGranny2NormalizedRotationImages.SquaredNorm(raw);
            var factor = SceneGranny2NormalizationImages.PolynomialReference(norm);
            var derivative = SceneGranny2NormalizationImages.PolynomialDerivative(norm);
            var factorSquared = factor.Square();
            var centerFactorSquared = SceneGranny2NormalizationImages.PolynomialReference(
                SceneGranny2NormalizedRotationImages.SquaredNorm(center)).Square();
            for (var axis = 0; axis < candidate.Length; axis++)
            {
                token.ThrowIfCancellationRequested();
                var quadratic = QuadraticCoordinate(raw, point, axis);
                var reference = point[axis] + centerFactorSquared * QuadraticCoordinate(center, point, axis);
                for (var lane = 0; lane < raw.Length; lane++)
                {
                    var gradient = factorSquared * Gradient(raw, point, axis, lane) +
                        Bound.Exact(4) * raw[lane] * factor * derivative * quadratic;
                    reference += gradient * delta[lane];
                }
                var error = Bound.Exact(0);
                for (var row = 0; row < 3; row++)
                    error += Bound.Exact(point[row].Magnitude()) * Bound.Exact(errors[row * 3 + axis]);
                var image = frame.Translation[axis] + reference + Bound.Around(0, error.High);
                if (!Finite(image)) return;
                var low = image.Low > original[axis].Low ? image.Low : original[axis].Low;
                var high = image.High < original[axis].High ? image.High : original[axis].High;
                if (low > high) return;
                candidate[axis] = Bound.FromBounds(low, high);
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
        candidate.CopyTo(original);
    }

    /// <summary>Encloses one complete quaternion alternative without separating the three basis rows first.</summary>
    /// <param name="quaternion">Four actual stored component images; their amplitude is unchanged.</param>
    /// <param name="point">Three exact-real coefficient ranges.</param><param name="translation">Original stored translation lanes.</param>
    /// <param name="result">Three private candidate lanes, discarded together on failure.</param>
    /// <param name="token">Cancels the shared native basis graph and each point coordinate.</param>
    /// <returns>Whether every candidate lane is finite and ordered.</returns>
    private static bool TryEnclose(ReadOnlySpan<Bound> quaternion, ReadOnlySpan<Bound> point,
        IReadOnlyList<Bound> translation, Span<Bound> result, CancellationToken token)
    {
        Span<Bound> center = stackalloc Bound[4];
        Span<Bound> delta = stackalloc Bound[4];
        Span<Node> inputs = stackalloc Node[4];
        Span<Node> basis = stackalloc Node[9];
        for (var lane = 0; lane < 4; lane++)
        {
            var midpoint = quaternion[lane].Center();
            if (!double.IsFinite(midpoint) || midpoint < quaternion[lane].Low || midpoint > quaternion[lane].High) return false;
            center[lane] = Bound.Exact(midpoint);
            delta[lane] = quaternion[lane] - center[lane];
            inputs[lane] = SceneGranny2ImageRefinement.ExactImage(quaternion[lane]);
        }
        SceneGranny2TransformTaylor.CopySseRotation(inputs, basis, token);
        for (var axis = 0; axis < 3; axis++)
        {
            token.ThrowIfCancellationRequested();
            var reference = Coordinate(center, point, axis);
            for (var lane = 0; lane < 4; lane++) reference += Gradient(quaternion, point, axis, lane) * delta[lane];
            var error = Bound.Exact(0);
            for (var row = 0; row < 3; row++)
                error += Bound.Exact(point[row].Magnitude()) * Bound.Exact(basis[row * 3 + axis].Error);
            result[axis] = translation[axis] + reference + Bound.Around(0, error.High);
            if (!Finite(result[axis])) return false;
        }
        return true;
    }

    /// <summary>Evaluates one exact-real quaternion point coordinate with its canceled repeated-square terms factored out.</summary>
    /// <param name="q">Four quaternion values or intervals.</param><param name="p">Three point coefficients.</param>
    /// <param name="axis">The output axis.</param><returns>The complete amplitude-preserving coordinate polynomial.</returns>
    private static Bound Coordinate(ReadOnlySpan<Bound> q, ReadOnlySpan<Bound> p, int axis) =>
        p[axis] + QuadraticCoordinate(q, p, axis);

    /// <summary>Encloses the factored quadratic point term before the diagonal point constant.</summary>
    /// <param name="q">Four raw or finalized quaternion ranges.</param><param name="p">Three point coefficients.</param>
    /// <param name="axis">The output axis.</param><returns>The common degree-two term used by both point proofs.</returns>
    private static Bound QuadraticCoordinate(ReadOnlySpan<Bound> q, ReadOnlySpan<Bound> p, int axis)
    {
        var next = (axis + 1) % 3;
        var last = (axis + 2) % 3;
        return Bound.Exact(2) * (q[axis] * (q[next] * p[next] + q[last] * p[last]) -
            p[axis] * (q[next].Square() + q[last].Square()) + q[3] * (q[next] * p[last] - q[last] * p[next]));
    }

    /// <summary>Encloses one exact quaternion partial derivative while retaining cancellation between basis rows.</summary>
    /// <param name="q">The entire quaternion box.</param><param name="p">The entire point box, held fixed along each quaternion segment.</param>
    /// <param name="axis">Output coordinate.</param><param name="lane">Quaternion differentiation component.</param>
    /// <returns>The factored linear quaternion gradient over the full convex input domain.</returns>
    private static Bound Gradient(ReadOnlySpan<Bound> q, ReadOnlySpan<Bound> p, int axis, int lane)
    {
        var next = (axis + 1) % 3;
        var last = (axis + 2) % 3;
        var two = Bound.Exact(2);
        if (lane == axis) return two * (q[next] * p[next] + q[last] * p[last]);
        if (lane == next) return two * (q[axis] * p[next] - two * p[axis] * q[next] + q[3] * p[last]);
        if (lane == last) return two * (q[axis] * p[last] - two * p[axis] * q[last] - q[3] * p[next]);
        return two * (q[next] * p[last] - q[last] * p[next]);
    }

    /// <summary>Checks a complete optional interval before atomic intersection.</summary>
    /// <param name="value">The candidate.</param><returns>Whether its endpoints are finite and ordered.</returns>
    private static bool Finite(Bound value) => double.IsFinite(value.Low) && double.IsFinite(value.High) && value.Low <= value.High;
}
