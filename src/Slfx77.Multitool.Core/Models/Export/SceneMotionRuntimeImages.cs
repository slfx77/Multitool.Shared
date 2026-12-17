// SPDX-License-Identifier: 0BSD

using Bound = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;
using Scalar = Slfx77.Multitool.Core.Models.Export.SceneScalarTaylorNode;

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Contracts completed stored component images using an independently admitted same-time motion graph.</summary>
internal static class SceneMotionRuntimeImages
{
    /// <summary>Reduces owned phase errors against an independently completed image without changing its reference graph.</summary>
    /// <param name="phase">Sixteen admitted matrix scalars for the whole window or one of its endpoints.</param>
    /// <param name="runtime">The same matrix's completed runtime image over that whole window.</param>
    /// <param name="token">Cancels each lane and atomic publication.</param>
    /// <exception cref="ArgumentException">The phase does not contain sixteen matrix lanes.</exception>
    /// <exception cref="OperationCanceledException">Cancellation leaves every phase lane unchanged.</exception>
    /// <remarks>
    ///     The caller retains exact source, window, factor or joint, bind and output correspondence. A whole-window image
    ///     also encloses endpoint execution, but its values never replace the smooth phase reference or derivatives.
    ///     Inconsistent optional evidence retains the original phase. Work and stack storage are O(1); no image or
    ///     runtime samples are allocated, and original-domain admission remains authoritative.
    /// </remarks>
    internal static void ContractErrors(Span<Scalar> phase, SceneAffineMatrixEnvelope runtime, CancellationToken token)
    {
        ContractErrors(phase, runtime.Components, token);
    }

    /// <summary>Contracts sixteen completed scalar errors against their matching stored component images.</summary>
    /// <param name="phase">Admitted scalar references and derivatives for a full window or one endpoint.</param>
    /// <param name="runtime">Sixteen completed images for the same values over the full window.</param>
    /// <param name="token">Cancels each lane and atomic publication.</param>
    /// <exception cref="ArgumentException">Either collection does not contain sixteen lanes.</exception>
    /// <exception cref="ArgumentNullException">The runtime collection is null.</exception>
    /// <exception cref="OperationCanceledException">Cancellation leaves the phase unchanged.</exception>
    /// <remarks>
    ///     Component order and source/window correspondence belong to the caller. This overload also accepts
    ///     finalized SRT frames; it does not interpret their lanes as affine matrices. The original references,
    ///     derivatives and finite admission remain authoritative. Invalid or inconsistent optional images retain
    ///     every original lane. Work and stack storage are constant.
    /// </remarks>
    internal static void ContractErrors(Span<Scalar> phase, IReadOnlyList<Bound> runtime, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(runtime);
        if (phase.Length != 16)
        {
            throw new ArgumentException("Motion contraction requires sixteen lanes.", nameof(phase));
        }

        if (runtime.Count != 16)
        {
            throw new ArgumentException("Motion contraction requires sixteen runtime lanes.", nameof(runtime));
        }

        try
        {
            Span<Scalar> result = stackalloc Scalar[16];
            for (var lane = 0; lane < result.Length; lane++)
            {
                token.ThrowIfCancellationRequested();
                var original = phase[lane];
                original.RequireFinite();
                var admitted = original.Error <= 0
                    ? original.Value
                    : Bound.FromBounds(original.LowInclusive, original.HighInclusive);
                var candidate = runtime[lane];
                if (!double.IsFinite(candidate.Low) || !double.IsFinite(candidate.High) ||
                    candidate.Low > candidate.High)
                {
                    return;
                }

                var low = candidate.Low > admitted.Low ? candidate.Low : admitted.Low;
                var high = candidate.High < admitted.High ? candidate.High : admitted.High;
                if (low > high)
                {
                    return;
                }

                var error = (Bound.FromBounds(low, high) - original.Value).Magnitude();
                if (!double.IsFinite(error))
                {
                    return;
                }

                result[lane] = new Scalar(original.Value, original.First, original.Second,
                    Math.Min(original.Error, error));
            }

            token.ThrowIfCancellationRequested();
            result.CopyTo(phase);
        }
        catch (NotSupportedException failure) when (!SceneBoundResourceFailure.IsResourceFailure(failure))
        {
            token.ThrowIfCancellationRequested();
        }
        catch (ArithmeticException)
        {
            token.ThrowIfCancellationRequested();
        }
    }

    /// <summary>Intersects all sixteen original lanes with complete Taylor and endpoint-chord runtime images.</summary>
    /// <param name="original">The completed original affine runtime image; its admission remains authoritative.</param>
    /// <param name="whole">Sixteen full-window reference derivatives and independent execution errors.</param>
    /// <param name="first">The same reference graph at the first output second.</param>
    /// <param name="last">The same reference graph at the last output second.</param>
    /// <param name="remainderScale">Squared output duration divided by eight, computed outward.</param>
    /// <param name="token">Cancels each lane and atomic publication.</param>
    /// <returns>A no-wider immutable runtime image, or the original owner if optional evidence is unavailable.</returns>
    /// <remarks>
    ///     Endpoint Value encloses the ideal graph, not sampled stored matrices. Whole-window Error is
    ///     added exactly once. Finite-domain failures and inconsistent intersections retain every original lane;
    ///     cancellation propagates. Work and scratch storage are constant, with at most one fixed-size new image.
    /// </remarks>
    internal static SceneAffineMatrixEnvelope Contract(SceneAffineMatrixEnvelope original,
        ReadOnlySpan<Scalar> whole, ReadOnlySpan<Scalar> first, ReadOnlySpan<Scalar> last,
        Bound remainderScale, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (whole.Length != 16 || first.Length != 16 || last.Length != 16)
        {
            throw new ArgumentException("Matrix motion requires sixteen lanes in every phase.");
        }

        try
        {
            var result = new Bound[16];
            var changed = false;
            for (var lane = 0; lane < result.Length; lane++)
            {
                token.ThrowIfCancellationRequested();
                whole[lane].RequireFinite();
                first[lane].RequireFinite();
                last[lane].RequireFinite();
                var endpoints = Bound.FromBounds(Math.Min(first[lane].Value.Low, last[lane].Value.Low),
                    Math.Max(first[lane].Value.High, last[lane].Value.High));
                var radius = (remainderScale * Bound.Exact(whole[lane].Second.Magnitude()) +
                              Bound.Exact(whole[lane].Error)).High;
                var chord = endpoints + Bound.Around(0, radius);
                var direct = whole[lane].Value + Bound.Around(0, whole[lane].Error);
                if (!double.IsFinite(chord.Low) || !double.IsFinite(chord.High) ||
                    !double.IsFinite(direct.Low) || !double.IsFinite(direct.High))
                {
                    return original;
                }

                var admitted = original.Components[lane];
                // Strict comparisons preserve original endpoint bits on ties, including signed zero.
                var low = chord.Low > admitted.Low ? chord.Low : admitted.Low;
                low = direct.Low > low ? direct.Low : low;
                var high = chord.High < admitted.High ? chord.High : admitted.High;
                high = direct.High < high ? direct.High : high;
                if (low > high)
                {
                    return original;
                }

                changed |= low > admitted.Low || high < admitted.High;
                result[lane] = Bound.FromBounds(low, high);
            }

            token.ThrowIfCancellationRequested();
            return changed ? new SceneAffineMatrixEnvelope(result) : original;
        }
        catch (NotSupportedException failure) when (!SceneBoundResourceFailure.IsResourceFailure(failure))
        {
            token.ThrowIfCancellationRequested();
            return original;
        }
        catch (ArithmeticException)
        {
            token.ThrowIfCancellationRequested();
            return original;
        }
    }
}
