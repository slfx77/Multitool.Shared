// SPDX-License-Identifier: 0BSD

using System.Numerics;
using System.Runtime.CompilerServices;
using Bound = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;
using Domain = Slfx77.Multitool.Core.Models.Export.SceneGranny2DomainInterval;
using static Slfx77.Multitool.Core.Models.Export.SceneGranny2DomainArithmetic;

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Encloses successful Granny 2 unit-weight local-pose sampling and finalization on stable selector windows.</summary>
/// <remarks>
///     Endpoints are already stored Float32 source times. The ranges include source arithmetic and memory stores,
///     but Enclose alone does not prove complete interior definedness. EncloseDefined additionally proves finite
///     evaluation at every stored Float32 source time in the window, and can conservatively refuse that proof.
///     Neither method proves interpolation error, clocks, matrices, hierarchy or skinning. In particular,
///     rejected PC24 subnormal intermediates are not certified by finite endpoint arithmetic alone.
///     Original source curves, binding decisions and raw controls are never replaced.
/// </remarks>
public static class SceneGranny2SrtBounds
{
    private static readonly ConditionalWeakTable<SceneGranny2SrtCurve, SceneGranny2FrameBounds> HeldPoints = new();
    private static readonly ConditionalWeakTable<SceneGranny2SrtCurve, SceneGranny2FrameBounds> HeldWindows = new();

    /// <summary>Encloses every successful finite sampled frame over one unchanged selector in each present source domain.</summary>
    /// <param name="source">The unchanged source track, including prepared quaternion mode and both precisions.</param>
    /// <param name="startSeconds">Finite inclusive stored Float32 source time.</param>
    /// <param name="stopSeconds">Finite inclusive stored source time, at least the start.</param>
    /// <param name="cancellationToken">Cancels curve traversal, pose stages and publication.</param>
    /// <returns>Sixteen immutable stored-component ranges with the exact source flags and sampling precision.</returns>
    /// <exception cref="ArgumentNullException">The source is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Time is nonfinite, reversed or outside a present source domain.</exception>
    /// <exception cref="NotSupportedException">A selector changes, or a normalization divisor cannot be proved positive.</exception>
    /// <exception cref="ArithmeticException">Required endpoint arithmetic or output storage is invalid.</exception>
    /// <exception cref="OperationCanceledException">No partial frame is published.</exception>
    /// <remarks>
    ///     Costs O(log(P) + log(Q) + log(S)) time and constant space for the present control counts.
    ///     A present empty track supplies identities and still performs contribution and pose finalization; it never
    ///     substitutes the bind frame. Singleton windows use the same interval graph as larger windows. An optional
    ///     polynomial factor image visits at most 256 complete stored-norm values with constant scratch space.
    /// </remarks>
    public static SceneGranny2FrameBounds Enclose(SceneGranny2SrtCurve source, float startSeconds, float stopSeconds,
        CancellationToken cancellationToken = default)
    {
        return Compute(source, startSeconds, stopSeconds, false, cancellationToken);
    }

    /// <summary>Encloses the local frame and proves finite sampling and finalization at every stored Float32 time.</summary>
    /// <param name="source">The unchanged source track, including prepared quaternion mode and both precisions.</param>
    /// <param name="startSeconds">Finite inclusive stored Float32 source time.</param>
    /// <param name="stopSeconds">Finite inclusive stored source time, at least the start.</param>
    /// <param name="cancellationToken">Cancels curve traversal, pose stages and publication.</param>
    /// <returns>Sixteen immutable stored-component ranges with the exact source flags and sampling precision.</returns>
    /// <exception cref="ArgumentNullException">The source is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Time is nonfinite, reversed or outside a present source domain.</exception>
    /// <exception cref="NotSupportedException">
    ///     A selector changes or finite evaluation cannot be proved throughout the
    ///     interval.
    /// </exception>
    /// <exception cref="ArithmeticException">Required endpoint arithmetic or output storage is invalid.</exception>
    /// <exception cref="OperationCanceledException">No partial frame is published.</exception>
    /// <remarks>
    ///     Uses the same ordered curve and pose graphs as Enclose, including singleton windows and present
    ///     empty tracks. Conservative refusal does not establish a source failure. This is a source evaluation proof,
    ///     not a smooth conversion or destination error proof. Costs O(log(P) + log(Q) + log(S)) time and constant
    ///     space for the present control counts. After the original polynomial factor graph succeeds, its image
    ///     may use at most 256 complete stored-norm values. After complete frame admission, stable nonsingleton
    ///     branches may use source Taylor images and at most 256 complete stored quaternion tuples per source cell
    ///     to narrow their runtime ranges. A polynomial mean-value image and bounded stored-norm factor images retain
    ///     each component's dependence on its shared normalization factor. The same prepared component proof may retain
    ///     nine correlated SSE basis images without another norm enumeration. A qualified basis also retains its
    ///     raw quaternion box and nine existing execution errors for later point correlation, O(1) extra work and
    ///     storage without another native evaluation. These refinements establish no destination equivalence.
    /// </remarks>
    public static SceneGranny2FrameBounds EncloseDefined(SceneGranny2SrtCurve source, float startSeconds,
        float stopSeconds,
        CancellationToken cancellationToken = default)
    {
        return Compute(source, startSeconds, stopSeconds, true, cancellationToken);
    }

    /// <summary>Runs the shared channel and pose graphs with optional proof of every enclosed arithmetic operation.</summary>
    private static SceneGranny2FrameBounds Compute(SceneGranny2SrtCurve source, float startSeconds, float stopSeconds,
        bool requireDefinedDomain, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(source);
        if (!float.IsFinite(startSeconds))
        {
            throw new ArgumentOutOfRangeException(nameof(startSeconds));
        }

        if (!float.IsFinite(stopSeconds) || stopSeconds < startSeconds)
        {
            throw new ArgumentOutOfRangeException(nameof(stopSeconds));
        }

        if (requireDefinedDomain && source.Translation is not { ControlPointCount: > 1 } &&
            source.Rotation is not { ControlPointCount: > 1 } &&
            (source.ScaleRows.Count == 0 || source.ScaleRows[0].ControlPointCount == 1))
        {
            // Every present sampler returns its only control at any finite time. Scale rows share
            // one knot domain by construction. Run the usual arithmetic and definedness checks
            // once per immutable track, retaining the separate point and interval refinements.
            var point = startSeconds == stopSeconds;
            var frames = point ? HeldPoints : HeldWindows;
            var frame = frames.GetOrAdd(source, static (track, context) =>
                ComputeFrame(track, 0, context.Point ? 0 : float.Epsilon, true, context.Token),
                (Point: point, Token: cancellationToken));
            cancellationToken.ThrowIfCancellationRequested();
            return frame;
        }
        return ComputeFrame(source, startSeconds, stopSeconds, requireDefinedDomain, cancellationToken);
    }

    private static SceneGranny2FrameBounds ComputeFrame(SceneGranny2SrtCurve source, float startSeconds,
        float stopSeconds, bool requireDefinedDomain, CancellationToken cancellationToken)
    {
        var lanes = new Bound[16];
        lanes[6] = lanes[7] = lanes[11] = lanes[15] = Bound.Exact(1);
        if (source.Translation is { } translation)
        {
            EncloseChannel(translation, startSeconds, stopSeconds, source.SamplingPrecision,
                lanes.AsSpan(0, 3), false, requireDefinedDomain, cancellationToken);
        }

        if (source.Rotation is { } rotation)
        {
            EncloseChannel(rotation, startSeconds, stopSeconds, source.SamplingPrecision,
                lanes.AsSpan(3, 4), true, requireDefinedDomain, cancellationToken);
        }

        for (var row = 0; row < source.ScaleRows.Count; row++)
        {
            EncloseChannel(source.ScaleRows[row], startSeconds, stopSeconds, source.SamplingPrecision,
                lanes.AsSpan(7 + row * 3, 3), false, requireDefinedDomain, cancellationToken);
        }

        cancellationToken.ThrowIfCancellationRequested();
        var arithmetic = new SceneGranny2DomainArithmetic(source.SamplingPrecision, requireDefinedDomain);
        Span<Bound> rawRotation = stackalloc Bound[4];
        lanes.AsSpan(3, 4).CopyTo(rawRotation);
        Span<Domain> orientation = stackalloc Domain[4];
        for (var lane = 0; lane < orientation.Length; lane++)
        {
            orientation[lane] = Domain.FromStoredRange(lanes[3 + lane]);
        }

        Span<Domain> unaligned = stackalloc Domain[4];
        orientation.CopyTo(unaligned);
        // An exact sign change leaves each rounded square unchanged. Keep that correlation when a
        // rest-relative dot crosses zero; the union of +q and -q need not imply an attainable zero norm.
        var norm = Norm(orientation, arithmetic);
        var signs = Accumulate(orientation, source.BindFrame.Rotation, source.QuaternionMode, arithmetic);
        var factor = NormalizationFactor(norm, arithmetic, source.SamplingPrecision, startSeconds < stopSeconds,
            cancellationToken);
        for (var lane = 0; lane < orientation.Length; lane++)
        {
            lanes[3 + lane] = Store(arithmetic.Multiply(factor, orientation[lane])).Range;
        }

        // Keep the existing public hull and its domain checks above. Only a genuinely ambiguous contribution
        // needs additional boxes, each finalized with the same admitted norm/factor and original stores.
        Span<Bound> alternatives = stackalloc Bound[8];
        Span<Bound> sseRotation = stackalloc Bound[9];
        SceneGranny2NormalizedRotationEvidence? normalizedRotationEvidence = null;
        var hasSseRotation = false;
        var bothSigns =
            signs == (SceneGranny2FrameBounds.KeepRotationSign | SceneGranny2FrameBounds.NegateRotationSign);
        if (bothSigns)
        {
            for (var lane = 0; lane < orientation.Length; lane++)
            {
                alternatives[lane] = Store(arithmetic.Multiply(factor, unaligned[lane])).Range;
                alternatives[4 + lane] = Store(arithmetic.Multiply(factor, Negate(unaligned[lane]))).Range;
            }
        }

        if (requireDefinedDomain && startSeconds < stopSeconds && !bothSigns)
        {
            // A late optional refusal retains the original proof; it must not spend a second tuple allowance.
            if (!SceneGranny2CurveBounds.TryContractRoundedBlendPose(source, startSeconds, stopSeconds,
                    rawRotation, lanes.AsSpan(3, 4), out var attemptedTuples, cancellationToken) && !attemptedTuples)
            {
                SceneGranny2RotationImages.TryContract(rawRotation, source, lanes.AsSpan(3, 4), cancellationToken);
            }

            if ((source.Components & SceneGranny2TransformComponents.Rotation) != 0 &&
                (source.Components & SceneGranny2TransformComponents.ScaleShear) == 0)
            {
                hasSseRotation = SceneGranny2NormalizedComponentImages.TryContractWithSseRotation(rawRotation,
                    source.SamplingPrecision, signs, lanes.AsSpan(3, 4), sseRotation,
                    out normalizedRotationEvidence, cancellationToken);
            }
            else
            {
                SceneGranny2NormalizedComponentImages.TryContract(rawRotation, source.SamplingPrecision,
                    signs, lanes.AsSpan(3, 4), cancellationToken);
            }

            SceneGranny2SrtImages.TryContract(source, startSeconds, stopSeconds, signs, lanes, cancellationToken);
        }

        cancellationToken.ThrowIfCancellationRequested();
        return new SceneGranny2FrameBounds(lanes, source.Components, source.SamplingPrecision, signs,
            bothSigns ? alternatives : [], hasSseRotation ? sseRotation : [], normalizedRotationEvidence);
    }

    /// <summary>Selects the numeric or quaternion channel contract while retaining one arithmetic graph for each.</summary>
    private static void EncloseChannel(SceneGrannyCurve curve, float start, float stop, SceneGranny2Precision precision,
        Span<Bound> destination, bool quaternion, bool requireDefinedDomain, CancellationToken token)
    {
        if (quaternion)
        {
            if (requireDefinedDomain)
            {
                SceneGranny2CurveBounds.EncloseQuaternionDefined(curve, start, stop, precision, destination, token);
            }
            else
            {
                SceneGranny2CurveBounds.EncloseQuaternion(curve, start, stop, precision, destination, token);
            }
        }
        else if (requireDefinedDomain)
        {
            SceneGranny2CurveBounds.EncloseNumericDefined(curve, start, stop, precision, destination, token);
        }
        else
        {
            SceneGranny2CurveBounds.EncloseNumeric(curve, start, stop, precision, destination, token);
        }
    }

    /// <summary>Accumulates the ordered z, y, x, w squared norm before the finalizer's explicit Float32 branch store.</summary>
    private static Domain Norm(ReadOnlySpan<Domain> rotation, SceneGranny2DomainArithmetic arithmetic)
    {
        var norm = arithmetic.Add(arithmetic.Square(rotation[2]), arithmetic.Square(rotation[1]));
        norm = arithmetic.Add(norm, arithmetic.Square(rotation[0]));
        return arithmetic.Add(norm, arithmetic.Square(rotation[3]));
    }

    /// <summary>Retains the fixed contribution sign or unions both strict-negative rest-relative outcomes.</summary>
    /// <returns>The actual possible contribution-sign slots, separate from their public component hull.</returns>
    private static int Accumulate(Span<Domain> rotation, Quaternion rest, SceneGranny2QuaternionMode mode,
        SceneGranny2DomainArithmetic arithmetic)
    {
        var negate = mode == SceneGranny2QuaternionMode.Negate;
        var uncertain = false;
        if (mode == SceneGranny2QuaternionMode.RestRelative)
        {
            var dot = arithmetic.Add(arithmetic.Multiply(Domain.Exact(rest.W), rotation[3]),
                arithmetic.Multiply(Domain.Exact(rest.Z), rotation[2]));
            dot = arithmetic.Add(dot, arithmetic.Multiply(Domain.Exact(rest.Y), rotation[1]));
            dot = arithmetic.Add(dot, arithmetic.Multiply(Domain.Exact(rest.X), rotation[0]));
            negate = dot.High < 0;
            uncertain = dot.Low < 0 && dot.High >= 0;
        }

        if (!negate && !uncertain)
        {
            return SceneGranny2FrameBounds.KeepRotationSign;
        }

        for (var lane = 0; lane < rotation.Length; lane++)
        {
            rotation[lane] = uncertain ? Union(rotation[lane], Negate(rotation[lane])) : Negate(rotation[lane]);
        }

        return uncertain
            ? SceneGranny2FrameBounds.KeepRotationSign | SceneGranny2FrameBounds.NegateRotationSign
            : SceneGranny2FrameBounds.NegateRotationSign;
    }

    /// <summary>
    ///     Unions eligible native polynomial and retained-norm reciprocal-root factors without requiring a finite norm
    ///     store.
    /// </summary>
    /// <param name="norm">The admitted retained quaternion norm before its branch-only Float32 store.</param>
    /// <param name="arithmetic">The unchanged original arithmetic and complete-domain policy.</param>
    /// <param name="precision">The same source operation precision, used by optional image refinement.</param>
    /// <param name="refinePolynomial">Whether this non-singleton time request may refine the polynomial factor image.</param>
    /// <param name="token">Cancels the optional complete stored-norm image and final publication.</param>
    /// <returns>The eligible factor union with original discrete-grid metadata.</returns>
    /// <exception cref="NotSupportedException">The retained norm cannot be proved strictly positive.</exception>
    /// <exception cref="OperationCanceledException">The optional factor image is canceled.</exception>
    private static Domain NormalizationFactor(Domain norm, SceneGranny2DomainArithmetic arithmetic,
        SceneGranny2Precision precision, bool refinePolynomial, CancellationToken token)
    {
        if (!(norm.Low > 0))
        {
            throw new NotSupportedException(
                "Granny 2 pose enclosure cannot prove a positive accumulated quaternion norm.");
        }

        // Unlike component stores, this branch-only store intentionally permits +infinity. The native
        // reciprocal-root branch still uses the finite pre-store norm and may return a finite quaternion.
        var storedLow = (float)norm.Low;
        var storedHigh = (float)norm.High;
        var polynomial = storedHigh >= .9f && storedLow <= 1.1f;
        var reciprocal = storedLow < .9f || storedHigh > 1.1f;
        var factor = default(Domain);
        if (polynomial)
        {
            var selected = Domain.StoredRange(Math.Max(storedLow, .9f), Math.Min(storedHigh, 1.1f));
            var residual = arithmetic.Subtract(Domain.Exact(3), selected);
            var squared = arithmetic.Square(residual);
            var weighted = arithmetic.Multiply(squared, selected);
            factor = arithmetic.Multiply(arithmetic.Multiply(arithmetic.Subtract(Domain.Exact(12), weighted), residual),
                Domain.Exact(.0625));
            if (refinePolynomial && selected.Low < selected.High)
            {
                factor = SceneGranny2NormalizationImages.Polynomial(factor, selected, precision, token);
            }
        }

        if (reciprocal)
        {
            var alternative = arithmetic.Divide(Domain.Exact(1), arithmetic.SquareRoot(norm));
            factor = polynomial ? Union(factor, alternative) : alternative;
        }

        return factor;
    }
}
