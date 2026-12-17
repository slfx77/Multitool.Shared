// SPDX-License-Identifier: 0BSD

using Bound = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;
using Node = Slfx77.Multitool.Core.Models.Export.SceneScalarTaylorNode;

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Retains quaternion correlation across a point's complete native SSE rotation dot.</summary>
/// <remarks>
///     The point is an exact-real coefficient, not a newly executed point transform. For any stored
///     quaternion q=(v,w), its ideal row-vector rotation is p+2*(v*(v dot p)-p*(v dot v)+w*(v cross p));
///     no unit length or normalization is assumed. The existing SSE graph bounds the deviation of each actual
///     stored basis lane from that polynomial. All upstream quaternion execution is already inside the supplied
///     stored ranges. Work and scratch storage are O(1) per query: at most two complete nine-lane native graphs and
///     three four-variable mean-value bounds per alternative, within one already charged native ancestor visit. A
///     qualified source frame may also retain its raw normalization box and already computed basis errors for
///     three additional mean-value bounds, without repeating normalization or any native operation.
/// </remarks>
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
    /// <remarks>
    ///     The caller must first complete CopySseRotationBounds and all original world-lane rounding
    ///     charges. This optional proof changes only the exact-real point image; those world execution losses remain
    ///     unchanged. Basis errors reuse every original RN64 operation and Float32 store, including gradual
    ///     underflow without FTZ. No extra point store, x87 substitution, source sample or retained cache is added.
    ///     The stored-quaternion proof completes before any retained raw-normalization image is considered. That
    ///     second image is intersected atomically and falls back to the completed first proof if unavailable.
    ///     Unsupported dispatch, nonfinite optional arithmetic or any disjoint lane retains the complete prior image.
    /// </remarks>
    internal static bool TryContract(SceneGranny2FrameBounds frame, ReadOnlySpan<Bound> point,
        Span<Bound> original, CancellationToken token)
    {
        return TryContractCore(frame, point, [], original, token);
    }

    /// <summary>Retains the common quaternion through each complete linear projection of a translated native point.</summary>
    /// <param name="frame">The unchanged admitted native frame and its optional normalization evidence.</param>
    /// <param name="point">Three exact-real point coefficient ranges.</param>
    /// <param name="projection">Nine finite row-major linear coefficients; no parent translation is included.</param>
    /// <param name="original">Three complete projected native images, intersected atomically.</param>
    /// <param name="token">Cancels before each alternative, axis and publication.</param>
    /// <returns>True when the complete finite intersection is published; otherwise every original lane is retained.</returns>
    /// <exception cref="ArgumentNullException">The frame is null.</exception>
    /// <exception cref="ArgumentException">The projection, point or result has the wrong shape.</exception>
    /// <exception cref="OperationCanceledException">Cancellation leaves the caller's images unchanged.</exception>
    /// <remarks>
    ///     Point and projection ranges are independent parameters, held fixed along each quaternion segment.
    ///     Their realized values need not be independent of the quaternion: the full Cartesian enclosure covers every
    ///     choice without assuming a relationship. Projection occurs before the shared quaternion increments are
    ///     enclosed, so opposite output-axis gradients can cancel. The original stored-basis errors are projected by
    ///     absolute coefficients once; native and destination world-operation losses remain outside this image.
    ///     No parent translation, new point store, native sample, retained cache or extra traversal is introduced.
    /// </remarks>
    internal static bool TryContractProjected(SceneGranny2FrameBounds frame, ReadOnlySpan<Bound> point,
        ReadOnlySpan<Bound> projection, Span<Bound> original, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (projection.Length != 9)
        {
            throw new ArgumentException("An SSE point projection requires nine linear coefficients.",
                nameof(projection));
        }

        return TryContractCore(frame, point, projection, original, token);
    }

    /// <summary>Intersects complete quaternion alternatives in local axes or after a linear projection.</summary>
    /// <param name="frame">The unchanged admitted native frame.</param>
    /// <param name="point">Three coefficient ranges.</param>
    /// <param name="projection">Empty for the original local image, or nine row-major linear coefficients.</param>
    /// <param name="original">Three complete images changed only after every optional lane succeeds.</param>
    /// <param name="token">Cancels native arithmetic and final publication.</param>
    /// <returns>Whether a complete optional intersection was published.</returns>
    private static bool TryContractCore(SceneGranny2FrameBounds frame, ReadOnlySpan<Bound> point,
        ReadOnlySpan<Bound> projection, Span<Bound> original, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(frame);
        if (point.Length != 3 || original.Length != 3)
        {
            throw new ArgumentException("An SSE point image requires three input and result lanes.");
        }

        if ((frame.Components & SceneGranny2TransformComponents.Rotation) == 0 ||
            (frame.Components & SceneGranny2TransformComponents.ScaleShear) != 0)
        {
            return false;
        }

        for (var axis = 0; axis < 3; axis++)
        {
            if (!Finite(point[axis]) || !Finite(original[axis]))
            {
                return false;
            }
        }

        foreach (var coefficient in projection)
        {
            if (!Finite(coefficient))
            {
                return false;
            }
        }

        Span<Bound> quaternion = stackalloc Bound[4];
        Span<Bound> candidate = stackalloc Bound[3];
        Span<Bound> alternative = stackalloc Bound[3];
        var first = true;
        try
        {
            for (var sign = SceneGranny2FrameBounds.KeepRotationSign;
                 sign <= SceneGranny2FrameBounds.NegateRotationSign;
                 sign <<= 1)
            {
                token.ThrowIfCancellationRequested();
                if ((frame.RotationSigns & sign) == 0)
                {
                    continue;
                }

                frame.CopyRotationAlternative(sign, quaternion);
                if (!TryEnclose(quaternion, point, frame.Translation, projection, alternative, token))
                {
                    return false;
                }

                for (var axis = 0; axis < 3; axis++)
                {
                    candidate[axis] = first
                        ? alternative[axis]
                        : Bound.FromBounds(
                            Math.Min(candidate[axis].Low, alternative[axis].Low),
                            Math.Max(candidate[axis].High, alternative[axis].High));
                }

                first = false;
            }

            for (var axis = 0; axis < 3; axis++)
            {
                var low = candidate[axis].Low > original[axis].Low ? candidate[axis].Low : original[axis].Low;
                var high = candidate[axis].High < original[axis].High ? candidate[axis].High : original[axis].High;
                if (!Finite(candidate[axis]) || low > high)
                {
                    return false;
                }

                candidate[axis] = Bound.FromBounds(low, high);
            }

            TryContractNormalized(frame, point, projection, candidate, token);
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
    /// <param name="projection">Empty for local axes, or nine independent row-major linear coefficient ranges.</param>
    /// <param name="original">The completed stored-quaternion point proof; changed only by a complete intersection.</param>
    /// <param name="token">Cancels each axis and atomic publication.</param>
    /// <exception cref="OperationCanceledException">No partial normalized intersection is published.</exception>
    /// <remarks>
    ///     For the factored quadratic G, F=p+P(s)^2*G and dF/dr-j=P(s)^2*dG/dr-j+
    ///     4*r-j*P(s)*P'(s)*G, where s is the exact-real sum of raw squares. The mean-value theorem uses
    ///     the full convex raw box and assumes no relation between point, quaternion components or time.
    ///     Global contribution negation cancels. The retained native errors already cover norm/factor rounding,
    ///     component stores and every original SSE operation; their point-weighted sum is added once. An optional
    ///     second image preserves the common factor residual before adding independent component/SSE losses. Work and
    ///     scratch are O(1), within the existing ancestor charge, with no native reevaluation or point store.
    ///     Unavailable or inconsistent normalized evidence retains the complete first proof.
    /// </remarks>
    private static void TryContractNormalized(SceneGranny2FrameBounds frame, ReadOnlySpan<Bound> point,
        ReadOnlySpan<Bound> projection, Span<Bound> original, CancellationToken token)
    {
        if (frame.NormalizedRotationEvidence is not { } evidence)
        {
            return;
        }

        var raw = evidence.Raw;
        var errors = evidence.SseErrors;
        Span<Bound> center = stackalloc Bound[4];
        Span<Bound> delta = stackalloc Bound[4];
        Span<Bound> candidate = stackalloc Bound[3];
        var column = projection.IsEmpty ? Span<Bound>.Empty : stackalloc Bound[3];
        for (var lane = 0; lane < raw.Length; lane++)
        {
            var midpoint = raw[lane].Center();
            if (!double.IsFinite(midpoint) || midpoint < raw[lane].Low || midpoint > raw[lane].High)
            {
                return;
            }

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
                if (!projection.IsEmpty)
                {
                    CopyColumn(projection, axis, column);
                }

                var quadratic = QuadraticCoordinate(raw, point, axis, column);
                var reference = projection.IsEmpty
                    ? point[axis] + centerFactorSquared * QuadraticCoordinate(center, point, axis)
                    : Dot(point, column) + centerFactorSquared * ProjectedQuadratic(center, point, column);
                for (var lane = 0; lane < raw.Length; lane++)
                {
                    var gradient = factorSquared * Gradient(raw, point, axis, lane, column) +
                                   Bound.Exact(4) * raw[lane] * factor * derivative * quadratic;
                    reference += gradient * delta[lane];
                }

                var error = BasisError(point, errors, axis, column);
                var translation = projection.IsEmpty
                    ? frame.Translation[axis]
                    : ProjectedTranslation(frame.Translation, column);
                var image = translation + reference + Bound.Around(0, error.High);
                if (!Finite(image))
                {
                    return;
                }

                if (TryEncloseNormalizationResidual(evidence, point, axis, column, out var residual, token))
                {
                    var separated = translation + reference + residual;
                    if (Finite(separated))
                    {
                        var separatedLow = separated.Low > image.Low ? separated.Low : image.Low;
                        var separatedHigh = separated.High < image.High ? separated.High : image.High;
                        if (separatedLow <= separatedHigh)
                        {
                            image = Bound.FromBounds(separatedLow, separatedHigh);
                        }
                    }
                }

                var low = image.Low > original[axis].Low ? image.Low : original[axis].Low;
                var high = image.High < original[axis].High ? image.High : original[axis].High;
                if (low > high)
                {
                    return;
                }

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

    /// <summary>Encloses the native point residual while retaining the normalization factor shared by all four lanes.</summary>
    /// <param name="evidence">Completed raw evidence and separately derived local operation errors.</param>
    /// <param name="point">Three independent point coefficients.</param>
    /// <param name="axis">One local output axis.</param>
    /// <param name="column">Empty for that axis, or three complete linear projection coefficients.</param>
    /// <param name="residual">Deviation from the exact-real normalized point polynomial, only valid on success.</param>
    /// <param name="token">Cancels the bounded residual graph and publication.</param>
    /// <returns>Whether the complete optional residual is finite and ordered.</returns>
    /// <remarks>
    ///     With q=(P+e)r+eta and homogeneous quadratic point term G, the residual is
    ///     (2Pe+e²)G(r)+(P+e)sum(dG/dr-j*eta-j)+G(eta), followed by the separately charged SSE errors.
    ///     The one factor error e is retained through the complete scalar contraction; the four eta lanes remain
    ///     independent, symmetric multiplication/store residuals. Negating both r and eta leaves G unchanged.
    ///     Nothing is projected to unit length, and no prior error bound is subtracted or lost. The existing
    ///     complete normalized proof remains authoritative when this optional finite image is unavailable.
    /// </remarks>
    internal static bool TryEncloseNormalizationResidual(SceneGranny2NormalizedRotationEvidence evidence,
        ReadOnlySpan<Bound> point, int axis, ReadOnlySpan<Bound> column, out Bound residual, CancellationToken token)
    {
        residual = default;
        token.ThrowIfCancellationRequested();
        if (point.Length != 3 || axis is < 0 or > 2 || column.Length is not (0 or 3) ||
            !evidence.HasSeparatedErrors)
        {
            return false;
        }

        foreach (var value in point)
        {
            if (!Finite(value))
            {
                return false;
            }
        }

        foreach (var value in column)
        {
            if (!Finite(value))
            {
                return false;
            }
        }

        try
        {
            var raw = evidence.Raw;
            var factor = SceneGranny2NormalizationImages.PolynomialReference(
                SceneGranny2NormalizedRotationImages.SquaredNorm(raw));
            var factorResidual = Bound.Around(0, evidence.FactorError);
            Span<Bound> components = stackalloc Bound[4];
            var linear = Bound.Exact(0);
            for (var lane = 0; lane < components.Length; lane++)
            {
                token.ThrowIfCancellationRequested();
                components[lane] = Bound.Around(0, evidence.ComponentErrors[lane]);
                linear += Gradient(raw, point, axis, lane, column) * components[lane];
            }

            var common = (Bound.Exact(2) * factor * factorResidual + factorResidual.Square()) *
                         QuadraticCoordinate(raw, point, axis, column);
            var error = NormalizedSseError(evidence, point, axis, column, token);
            var candidate = common + (factor + factorResidual) * linear +
                            QuadraticCoordinate(components, point, axis, column) + Bound.Around(0, error.High);
            if (!Finite(candidate))
            {
                return false;
            }

            token.ThrowIfCancellationRequested();
            residual = candidate;
            return true;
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
    }

    /// <summary>Encloses one complete quaternion alternative without separating the three basis rows first.</summary>
    /// <param name="quaternion">Four actual stored component images; their amplitude is unchanged.</param>
    /// <param name="point">Three exact-real coefficient ranges.</param>
    /// <param name="translation">Original stored translation lanes.</param>
    /// <param name="projection">Empty for local axes, or nine independent row-major linear coefficient ranges.</param>
    /// <param name="result">Three private candidate lanes, discarded together on failure.</param>
    /// <param name="token">Cancels the shared native basis graph and each point coordinate.</param>
    /// <returns>Whether every candidate lane is finite and ordered.</returns>
    private static bool TryEnclose(ReadOnlySpan<Bound> quaternion, ReadOnlySpan<Bound> point,
        IReadOnlyList<Bound> translation, ReadOnlySpan<Bound> projection, Span<Bound> result, CancellationToken token)
    {
        Span<Bound> center = stackalloc Bound[4];
        Span<Bound> delta = stackalloc Bound[4];
        Span<Node> inputs = stackalloc Node[4];
        Span<Node> basis = stackalloc Node[9];
        var column = projection.IsEmpty ? Span<Bound>.Empty : stackalloc Bound[3];
        Span<double> errors = stackalloc double[9];
        for (var lane = 0; lane < 4; lane++)
        {
            var midpoint = quaternion[lane].Center();
            if (!double.IsFinite(midpoint) || midpoint < quaternion[lane].Low ||
                midpoint > quaternion[lane].High)
            {
                return false;
            }

            center[lane] = Bound.Exact(midpoint);
            delta[lane] = quaternion[lane] - center[lane];
            inputs[lane] = SceneGranny2ImageRefinement.ExactImage(quaternion[lane]);
        }

        SceneGranny2TransformTaylor.CopySseRotation(inputs, basis, token);
        for (var lane = 0; lane < basis.Length; lane++)
        {
            errors[lane] = basis[lane].Error;
        }

        for (var axis = 0; axis < 3; axis++)
        {
            token.ThrowIfCancellationRequested();
            if (!projection.IsEmpty)
            {
                CopyColumn(projection, axis, column);
            }

            var reference = Coordinate(center, point, axis, column);
            for (var lane = 0; lane < 4; lane++)
            {
                reference += Gradient(quaternion, point, axis, lane, column) * delta[lane];
            }

            var error = BasisError(point, errors, axis, column);
            var offset = projection.IsEmpty ? translation[axis] : ProjectedTranslation(translation, column);
            result[axis] = offset + reference + Bound.Around(0, error.High);
            if (!Finite(result[axis]))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Evaluates one exact-real quaternion point coordinate with its canceled repeated-square terms factored out.</summary>
    /// <param name="q">Four quaternion values or intervals.</param>
    /// <param name="p">Three point coefficients.</param>
    /// <param name="axis">The local output axis.</param>
    /// <param name="column">Empty for that axis, or a complete linear projection.</param>
    /// <returns>The complete amplitude-preserving coordinate polynomial.</returns>
    private static Bound Coordinate(ReadOnlySpan<Bound> q, ReadOnlySpan<Bound> p, int axis, ReadOnlySpan<Bound> column)
    {
        return (column.IsEmpty ? p[axis] : Dot(p, column)) + QuadraticCoordinate(q, p, axis, column);
    }

    /// <summary>Encloses the factored quadratic point term before the diagonal point constant.</summary>
    /// <param name="q">Four raw or finalized quaternion ranges.</param>
    /// <param name="p">Three point coefficients.</param>
    /// <param name="axis">The local output axis.</param>
    /// <param name="column">Empty for that axis, or a complete linear projection.</param>
    /// <returns>The common degree-two term used by both point proofs.</returns>
    private static Bound QuadraticCoordinate(ReadOnlySpan<Bound> q, ReadOnlySpan<Bound> p, int axis,
        ReadOnlySpan<Bound> column = default)
    {
        if (!column.IsEmpty)
        {
            return ProjectedQuadratic(q, p, column);
        }

        var next = (axis + 1) % 3;
        var last = (axis + 2) % 3;
        return Bound.Exact(2) * (q[axis] * (q[next] * p[next] + q[last] * p[last]) -
            p[axis] * (q[next].Square() + q[last].Square()) + q[3] * (q[next] * p[last] - q[last] * p[next]));
    }

    /// <summary>Encloses one exact quaternion partial derivative while retaining cancellation between basis rows.</summary>
    /// <param name="q">The entire quaternion box.</param>
    /// <param name="p">The entire point box, held fixed along each quaternion segment.</param>
    /// <param name="axis">Output coordinate.</param>
    /// <param name="lane">Quaternion differentiation component.</param>
    /// <param name="column">Empty for the local coordinate, or a complete linear projection before the shared increment.</param>
    /// <returns>The factored linear quaternion gradient over the full convex input domain.</returns>
    private static Bound Gradient(ReadOnlySpan<Bound> q, ReadOnlySpan<Bound> p, int axis, int lane,
        ReadOnlySpan<Bound> column)
    {
        if (!column.IsEmpty)
        {
            return ProjectedGradient(q, p, column, lane);
        }

        var next = (axis + 1) % 3;
        var last = (axis + 2) % 3;
        var two = Bound.Exact(2);
        if (lane == axis)
        {
            return two * (q[next] * p[next] + q[last] * p[last]);
        }

        if (lane == next)
        {
            return two * (q[axis] * p[next] - two * p[axis] * q[next] + q[3] * p[last]);
        }

        if (lane == last)
        {
            return two * (q[axis] * p[last] - two * p[axis] * q[last] - q[3] * p[next]);
        }

        return two * (q[next] * p[last] - q[last] * p[next]);
    }

    /// <summary>Charges the existing stored-basis uncertainty once, before any separate world-operation losses.</summary>
    /// <param name="point">Three independent point coefficients.</param>
    /// <param name="errors">Nine original stored-basis errors.</param>
    /// <param name="axis">The local output coordinate.</param>
    /// <param name="column">Empty for that coordinate, or its linear projection.</param>
    /// <returns>A nonnegative outward-rounded bound on the same basis errors in the requested axes.</returns>
    private static Bound BasisError(ReadOnlySpan<Bound> point, ReadOnlySpan<double> errors, int axis,
        ReadOnlySpan<Bound> column)
    {
        var error = Bound.Exact(0);
        for (var row = 0; row < 3; row++)
        {
            if (column.IsEmpty)
            {
                error += Bound.Exact(point[row].Magnitude()) * Bound.Exact(errors[row * 3 + axis]);
            }
            else
            {
                for (var component = 0; component < 3; component++)
                {
                    error += Bound.Exact(point[row].Magnitude()) * Bound.Exact(column[component].Magnitude()) *
                             Bound.Exact(errors[row * 3 + component]);
                }
            }
        }

        return error;
    }

    /// <summary>Intersects the original cell-wise error with a shared-product contraction.</summary>
    /// <param name="evidence">Complete original SSE errors and optional separately derived local errors.</param>
    /// <param name="point">Three exact-real point coefficient ranges.</param>
    /// <param name="axis">The local output coordinate when no projection is supplied.</param>
    /// <param name="column">Empty for that coordinate, or a complete three-lane linear projection.</param>
    /// <param name="token">Cancels the bounded product contraction.</param>
    /// <returns>A nonnegative upper bound that never exceeds the original independent-cell bound.</returns>
    /// <remarks>
    ///     Each doubled product has one execution residual even when it occurs in two matrix cells.
    ///     Its signed coefficients combine before taking magnitudes; all terminal errors stay independent.
    ///     Arbitrary point/projection boxes are allowed. No shared source/destination execution is assumed.
    /// </remarks>
    private static Bound NormalizedSseError(SceneGranny2NormalizedRotationEvidence evidence,
        ReadOnlySpan<Bound> point, int axis, ReadOnlySpan<Bound> column, CancellationToken token)
    {
        var original = BasisError(point, evidence.SseOperationErrors, axis, column);
        if (!evidence.HasSharedSseErrors)
        {
            return original;
        }

        var zero = Bound.Exact(0);
        var cx = column.IsEmpty ? Bound.Exact(axis == 0 ? 1 : 0) : column[0];
        var cy = column.IsEmpty ? Bound.Exact(axis == 1 ? 1 : 0) : column[1];
        var cz = column.IsEmpty ? Bound.Exact(axis == 2 ? 1 : 0) : column[2];
        Span<Bound> coefficients = stackalloc Bound[9];
        coefficients[0] = zero - (point[1] * cy + point[2] * cz);
        coefficients[1] = zero - (point[0] * cx + point[2] * cz);
        coefficients[2] = zero - (point[0] * cx + point[1] * cy);
        coefficients[3] = point[0] * cy + point[1] * cx;
        coefficients[4] = point[0] * cz + point[2] * cx;
        coefficients[5] = point[1] * cz + point[2] * cy;
        coefficients[6] = point[1] * cz - point[2] * cy;
        coefficients[7] = point[2] * cx - point[0] * cz;
        coefficients[8] = point[0] * cy - point[1] * cx;
        var candidate = BasisError(point, evidence.SseTerminalErrors, axis, column);
        for (var lane = 0; lane < coefficients.Length; lane++)
        {
            token.ThrowIfCancellationRequested();
            candidate += Bound.Exact(coefficients[lane].Magnitude()) * Bound.Exact(evidence.SseProductErrors[lane]);
        }

        return Finite(candidate) && candidate.High < original.High ? Bound.Exact(candidate.High) : original;
    }

    /// <summary>Copies one linear output column without adding the parent's affine translation.</summary>
    /// <param name="projection">Nine row-major coefficients.</param>
    /// <param name="axis">The output column.</param>
    /// <param name="column">Three independent coefficient ranges.</param>
    private static void CopyColumn(ReadOnlySpan<Bound> projection, int axis, Span<Bound> column)
    {
        for (var row = 0; row < 3; row++)
        {
            column[row] = projection[row * 3 + axis];
        }
    }

    /// <summary>Encloses a three-lane exact-real dot without any executed point store.</summary>
    /// <param name="left">Three left coefficients.</param>
    /// <param name="right">Three right coefficients.</param>
    /// <returns>The complete outward-rounded dot interval.</returns>
    private static Bound Dot(ReadOnlySpan<Bound> left, ReadOnlySpan<Bound> right)
    {
        return left[0] * right[0] + left[1] * right[1] + left[2] * right[2];
    }

    /// <summary>Maps the native local translation by the same independent linear column as its rotated point.</summary>
    /// <param name="translation">Three original stored translation ranges.</param>
    /// <param name="column">Three projection coefficients.</param>
    /// <returns>The exact-real projected local translation image.</returns>
    private static Bound ProjectedTranslation(IReadOnlyList<Bound> translation, ReadOnlySpan<Bound> column)
    {
        return translation[0] * column[0] + translation[1] * column[1] + translation[2] * column[2];
    }

    /// <summary>Evaluates the quaternion's entire projected quadratic term before splitting output coordinates.</summary>
    /// <param name="q">Four raw or finalized quaternion ranges.</param>
    /// <param name="p">Three point coefficients.</param>
    /// <param name="column">Three independent linear output coefficients.</param>
    /// <returns>The degree-two scalar polynomial.</returns>
    private static Bound ProjectedQuadratic(ReadOnlySpan<Bound> q, ReadOnlySpan<Bound> p, ReadOnlySpan<Bound> column)
    {
        return Bound.Exact(2) * (Dot(q, p) * Dot(q, column) - Dot(p, column) *
            (q[0].Square() + q[1].Square() + q[2].Square()) + q[3] * ProjectedCross(q, p, column));
    }

    /// <summary>Encloses one derivative of the complete projected quaternion polynomial.</summary>
    /// <param name="q">The entire quaternion box.</param>
    /// <param name="p">The independent point box.</param>
    /// <param name="column">Independent projection coefficients, fixed with the point along each quaternion segment.</param>
    /// <param name="lane">The quaternion differentiation component.</param>
    /// <returns>The complete scalar derivative image.</returns>
    private static Bound ProjectedGradient(ReadOnlySpan<Bound> q, ReadOnlySpan<Bound> p, ReadOnlySpan<Bound> column,
        int lane)
    {
        if (lane == 3)
        {
            return Bound.Exact(2) * ProjectedCross(q, p, column);
        }

        var next = (lane + 1) % 3;
        var last = (lane + 2) % 3;
        return Bound.Exact(2) * (p[lane] * Dot(q, column) + column[lane] * Dot(q, p) -
            Bound.Exact(2) * q[lane] * Dot(p, column) + q[3] * (p[next] * column[last] - p[last] * column[next]));
    }

    /// <summary>Projects the vector-part cross point term before multiplying the common scalar quaternion component.</summary>
    /// <param name="q">At least three vector-part quaternion ranges.</param>
    /// <param name="p">Three point coefficients.</param>
    /// <param name="column">Three independent output coefficients.</param>
    /// <returns>The exact-real scalar triple-product enclosure.</returns>
    private static Bound ProjectedCross(ReadOnlySpan<Bound> q, ReadOnlySpan<Bound> p, ReadOnlySpan<Bound> column)
    {
        return q[0] * (p[1] * column[2] - p[2] * column[1]) +
               q[1] * (p[2] * column[0] - p[0] * column[2]) +
               q[2] * (p[0] * column[1] - p[1] * column[0]);
    }

    /// <summary>Checks a complete optional interval before atomic intersection.</summary>
    /// <param name="value">The candidate.</param>
    /// <returns>Whether its endpoints are finite and ordered.</returns>
    private static bool Finite(Bound value)
    {
        return double.IsFinite(value.Low) && double.IsFinite(value.High) && value.Low <= value.High;
    }
}
