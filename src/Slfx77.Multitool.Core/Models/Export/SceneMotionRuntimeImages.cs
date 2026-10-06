// SPDX-License-Identifier: 0BSD

using Bound = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;
using Scalar = Slfx77.Multitool.Core.Models.Export.SceneScalarTaylorNode;

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Contracts completed stored matrix images using an independently admitted same-time motion graph.</summary>
internal static class SceneMotionRuntimeImages
{
    /// <summary>Intersects all sixteen original lanes with complete Taylor and endpoint-chord runtime images.</summary>
    /// <param name="original">The completed original affine runtime image; its admission remains authoritative.</param>
    /// <param name="whole">Sixteen full-window reference derivatives and independent execution errors.</param>
    /// <param name="first">The same reference graph at the first output second.</param>
    /// <param name="last">The same reference graph at the last output second.</param>
    /// <param name="remainderScale">Squared output duration divided by eight, computed outward.</param>
    /// <param name="token">Cancels each lane and atomic publication.</param>
    /// <returns>A no-wider immutable runtime image, or the original owner if optional evidence is unavailable.</returns>
    /// <remarks>Endpoint Value encloses the ideal graph, not sampled stored matrices. Whole-window Error is
    /// added exactly once. Finite-domain failures and inconsistent intersections retain every original lane;
    /// cancellation propagates. Work and scratch storage are constant, with at most one fixed-size new image.</remarks>
    internal static SceneAffineMatrixEnvelope Contract(SceneAffineMatrixEnvelope original,
        ReadOnlySpan<Scalar> whole, ReadOnlySpan<Scalar> first, ReadOnlySpan<Scalar> last,
        Bound remainderScale, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (whole.Length != 16 || first.Length != 16 || last.Length != 16)
            throw new ArgumentException("Matrix motion requires sixteen lanes in every phase.");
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
                    !double.IsFinite(direct.Low) || !double.IsFinite(direct.High)) return original;
                var admitted = original.Components[lane];
                // Strict comparisons preserve original endpoint bits on ties, including signed zero.
                var low = chord.Low > admitted.Low ? chord.Low : admitted.Low;
                low = direct.Low > low ? direct.Low : low;
                var high = chord.High < admitted.High ? chord.High : admitted.High;
                high = direct.High < high ? direct.High : high;
                if (low > high) return original;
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
