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
/// four-variable mean-value bounds per alternative, within one already charged native ancestor visit.</remarks>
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
    /// Unsupported dispatch, nonfinite optional arithmetic or any disjoint lane retains the complete old image.</remarks>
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
    private static Bound Coordinate(ReadOnlySpan<Bound> q, ReadOnlySpan<Bound> p, int axis)
    {
        var next = (axis + 1) % 3;
        var last = (axis + 2) % 3;
        return p[axis] + Bound.Exact(2) * (q[axis] * (q[next] * p[next] + q[last] * p[last]) -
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
