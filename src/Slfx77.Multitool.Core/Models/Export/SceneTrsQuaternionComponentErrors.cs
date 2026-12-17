// SPDX-License-Identifier: 0BSD

using B = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;
using A = Slfx77.Multitool.Core.Models.Export.SceneTrsBoundArithmetic;

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>
///     Retains quaternion component sensitivity through independently rounded source normalization and target
///     sanitation.
/// </summary>
/// <remarks>
///     The caller supplies a pointwise normalized common reference q=Q/|Q| and four qualified raw deviations
///     from Q. This helper does not infer common clocks, fractions, sine results or arithmetic executions.
///     The existing finite norm profile, source 32u64 normalization allowance and destination 64u32 allowance
///     remain intact. Only coordinate sensitivity and the source's final Float32 store become component-sized.
///     Each component is also intersected with the original Euclidean error and an integrated normalization
///     Jacobian row, since these proofs are independently valid. Work and auxiliary storage are O(1), with
///     exactly four quaternion components.
/// </remarks>
public static class SceneTrsQuaternionComponentErrors
{
    /// <summary>
    ///     Bounds each source and destination quaternion component without spreading unrelated component roundoff into
    ///     every lane.
    /// </summary>
    /// <param name="reference">Four finite intervals of the same pointwise unit reference q=Q/|Q|.</param>
    /// <param name="norm">Positive exact-real norm interval of the common unnormalized Q.</param>
    /// <param name="rawErrors">
    ///     Four nonnegative absolute component deviations of each independent stored raw quaternion from
    ///     Q.
    /// </param>
    /// <param name="sourceErrors">Receives complete component errors after source binary64 normalization and Float32 stores.</param>
    /// <param name="destinationErrors">
    ///     Receives complete component errors for the proved target sanitation branch or both
    ///     possible branches.
    /// </param>
    /// <returns>
    ///     False with empty outputs if the fixed input shape, finite data or existing raw norm profile cannot be
    ///     admitted.
    /// </returns>
    /// <remarks>
    ///     For an actual raw p=Q+e, let E bound |e| and L=inf|Q|-E. Then
    ///     |normalize(p)_i-q_i| is at most (e_i+|q_i|E)/L, by separating numerator and norm changes.
    ///     The original Jacobian bound E/L is independently valid, so each lane uses their minimum.
    ///     A target that skips normalization instead differs by at most e_i+|q_i|*abs(|Q|-1).
    ///     Neither result follows from subtracting moving interval boxes or assuming source and target errors cancel.
    /// </remarks>
    public static bool TryEnclose(IReadOnlyList<B> reference, B norm, ReadOnlySpan<double> rawErrors,
        out double[] sourceErrors, out double[] destinationErrors)
    {
        sourceErrors = destinationErrors = [];
        if (reference is null || reference.Count != 4 || rawErrors.Length != 4 ||
            !double.IsFinite(norm.Low) || !double.IsFinite(norm.High) || !(norm.Low > 0) || norm.Low > norm.High)
        {
            return false;
        }

        Span<B> componentBounds = stackalloc B[4];
        for (var lane = 0; lane < 4; lane++)
        {
            if (!double.IsFinite(reference[lane].Low) || !double.IsFinite(reference[lane].High) ||
                reference[lane].Low > reference[lane].High || !double.IsFinite(rawErrors[lane]) || rawErrors[lane] < 0)
            {
                return false;
            }

            componentBounds[lane] = B.Exact(rawErrors[lane]);
        }

        var rawError = SceneQuaternionGeometry.Norm(componentBounds).High;
        var actualLow = (B.Exact(norm.Low) - B.Exact(rawError)).Low;
        var actualHigh = A.Add(norm.High, rawError);
        if (!(actualLow >= 1d / 32) || actualHigh > 4 || !double.IsFinite(actualHigh))
        {
            return false;
        }

        var normalizedError = (B.Exact(rawError) / B.Exact(actualLow)).High;
        const double sourceArithmetic = 32d / 9007199254740992;
        var sourceStores = A.Add(A.Multiply(A.UnitRoundoff, A.Add(1, sourceArithmetic)), 2d * float.Epsilon);
        var originalSource = A.Add(normalizedError, A.Add(sourceArithmetic, sourceStores));
        var normDeviation = (norm - B.Exact(1)).Magnitude();
        var normalizedTarget = A.Add(normalizedError, 64 * A.UnitRoundoff);
        var rawTarget = A.Add(rawError, normDeviation);
        var lengthError = A.Multiply(16 * A.UnitRoundoff, actualHigh);
        var computedLow = (B.Exact(actualLow) - B.Exact(lengthError)).Low;
        var computedHigh = (B.Exact(actualHigh) + B.Exact(lengthError)).High;
        var skipped = computedLow > 1 - (double).00769f && computedHigh < 1 + (double).00769f;
        var normalized = computedLow > 1 + (double).00769f || computedHigh < 1 - (double).00769f;
        var originalDestination = skipped ? rawTarget : Math.Max(rawTarget, normalizedTarget);
        if (normalized)
        {
            originalDestination = normalizedTarget;
        }

        Span<double> jacobianErrors = stackalloc double[4];
        var hasJacobian = TryJacobianErrors(reference, rawErrors, actualLow, normalizedError, jacobianErrors);
        var source = new double[4];
        var destination = new double[4];
        for (var lane = 0; lane < 4; lane++)
        {
            // The caller's pointwise unit reference provides a second magnitude bound even if its
            // component interval lost correlation during division by an independently enclosed norm.
            var magnitude = Math.Min(1, reference[lane].Magnitude());
            var componentPerturbation = Math.Min(normalizedError,
                (B.Exact(A.Add(rawErrors[lane], A.Multiply(magnitude, rawError))) / B.Exact(actualLow)).High);
            if (hasJacobian)
            {
                componentPerturbation = Math.Min(componentPerturbation, jacobianErrors[lane]);
            }

            var normalizedMagnitude = Math.Min(1, A.Add(magnitude, componentPerturbation));
            var sourcePreStore = A.Add(normalizedMagnitude, sourceArithmetic);
            var componentStore = Float32RoundingBound.MaximumRoundoff(-sourcePreStore, sourcePreStore);
            source[lane] = Math.Min(originalSource,
                A.Add(componentPerturbation, A.Add(sourceArithmetic, componentStore)));
            var skippedError = A.Add(rawErrors[lane], A.Multiply(magnitude, normDeviation));
            var normalizedComponent = A.Add(componentPerturbation, 64 * A.UnitRoundoff);
            var target = skipped ? skippedError : Math.Max(skippedError, normalizedComponent);
            if (normalized)
            {
                target = normalizedComponent;
            }

            destination[lane] = Math.Min(originalDestination, target);
            if (!double.IsFinite(source[lane]) || !double.IsFinite(destination[lane]))
            {
                return false;
            }
        }

        sourceErrors = source;
        destinationErrors = destination;
        return true;
    }

    /// <summary>Retains numerator and norm cancellation by integrating each normalization derivative row.</summary>
    /// <param name="reference">Already admitted component intervals of the pointwise unit direction q=Q/|Q|.</param>
    /// <param name="rawErrors">Independent absolute deviations of the stored raw quaternion from Q.</param>
    /// <param name="normFloor">The original positive lower bound L=inf|Q|-|e| along every perturbation segment.</param>
    /// <param name="directionRadius">The original Euclidean direction bound |e|/L, valid along the entire segment.</param>
    /// <param name="errors">Receives four absolute component deviations only when the complete optional proof succeeds.</param>
    /// <returns>False when a unit-direction enclosure or finite row bound is unavailable, retaining the original proof.</returns>
    /// <remarks>
    ///     For x(s)=Q+s*e, 0&lt;=s&lt;=1, the norm is at least L and u(s)=x(s)/|x(s)| lies within
    ///     directionRadius of q. The derivative of normalization is (I-u*u^T)/|x|. Each diagonal magnitude is
    ///     1-u_i^2 and each off-diagonal magnitude is |u_i*u_j|, because u is a unit vector. Enclosing these
    ///     coefficients and integrating their independently weighted absolute errors over the unit segment
    ///     bounds the component displacement. This does not require correlated input errors, matching source
    ///     and destination executions, or a constant reference across the playback window. All arithmetic
    ///     rounds outward; source/target normalization arithmetic and final stores remain charged by the caller.
    /// </remarks>
    private static bool TryJacobianErrors(IReadOnlyList<B> reference, ReadOnlySpan<double> rawErrors,
        double normFloor, double directionRadius, Span<double> errors)
    {
        Span<B> directions = stackalloc B[4];
        for (var lane = 0; lane < directions.Length; lane++)
        {
            var expanded = reference[lane] + B.Around(0, directionRadius);
            var low = Math.Max(-1, expanded.Low);
            var high = Math.Min(1, expanded.High);
            if (!double.IsFinite(low) || !double.IsFinite(high) || low > high)
            {
                return false;
            }

            directions[lane] = B.FromBounds(low, high);
        }

        for (var lane = 0; lane < directions.Length; lane++)
        {
            // The pointwise unit premise also bounds this coefficient by one when the interval crosses zero.
            var diagonal = Math.Min(1, Math.Max(0, (B.Exact(1) - directions[lane].Square()).High));
            var row = A.Multiply(diagonal, rawErrors[lane]);
            for (var other = 0; other < directions.Length; other++)
            {
                if (other != lane)
                {
                    row = A.Add(row, A.Multiply(A.Multiply(directions[lane].Magnitude(),
                        directions[other].Magnitude()), rawErrors[other]));
                }
            }

            errors[lane] = (B.Exact(row) / B.Exact(normFloor)).High;
            if (!double.IsFinite(errors[lane]))
            {
                return false;
            }
        }

        return true;
    }
}
