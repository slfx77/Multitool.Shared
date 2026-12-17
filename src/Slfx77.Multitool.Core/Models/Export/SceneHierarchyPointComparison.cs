// SPDX-License-Identifier: 0BSD

using System.Diagnostics.CodeAnalysis;
using Bound = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Defers a complete parent-error recurrence until an exact-real point can contract its local coefficients.</summary>
/// <remarks>
///     Writing Wd-Ws*O = C + S*(parentWd-parentWs*O), each retained component bounds C, including
///     local conversion times the actual destination parent and independent source and destination node arithmetic.
///     For any point q, the query charges |q|*bound(C) and continues with the interval enclosure of q*S.
///     Separate destination-only records instead use actual destination local factors as coefficients and bound
///     D-S = (L*S_parent-S+destinationRoundoff) + L*(D_parent-S_parent), retaining the exact reference owner.
///     A completed matrix comparison at any node independently bounds the remaining tail before that node's local
///     contribution is charged. The smallest complete cut per axis may refine a successfully completed traversal.
///     Destination cuts may also retain signs from their completed actual world image minus the identical reference
///     owner, intersected with the original component errors before point contraction. Only immutable image owners
///     are borrowed; no additional matrix array or per-query heap storage is retained.
///     Qualified destination records keep executed rounding separately in the existing local-bound array. Their
///     signed local reference defect is reconstructed from immutable owners, preserving cancellation within each
///     point dot while the complete original unsigned traversal remains a mandatory publication guard.
///     A continuous qualified destination path may also telescope its intermediate references: the contracted
///     point through a completed actual ancestor world is compared directly with the initial reference point,
///     adding every strict-descendant execution loss separately. Legacy local records stop only this optional path.
///     This is algebra on exact-real error coefficients, not a reassociated runtime matrix or point execution.
///     Every phase retains at most one immutable fixed-size record per admitted node, O(N) total memory.
///     A query uses fixed stack scratch, no vertex cache or recursion, and at most MaximumDepth iterations;
///     work is O(depth), with cancellation at each iteration and before publishing all three axes together.
/// </remarks>
internal sealed class SceneHierarchyPointComparison
{
    /// <summary>Caps optional query work; deeper hierarchies retain their original matrix comparison unchanged.</summary>
    internal const int MaximumDepth = 256;

    private readonly SceneAffineMatrixEnvelope? _completedDestinationRuntime;
    private readonly double[]? _completedMatrixComparison;
    private readonly bool _destinationLocalRoundoff;
    private readonly SceneAffineMatrixEnvelope? _destinationReference;
    private readonly double[] _localContributions;
    private readonly SceneHierarchyOutputTransform? _output;
    private readonly SceneHierarchyPointComparison? _parent;
    private readonly SceneAffineMatrixEnvelope? _sourceDocumentWorld;

    private readonly SceneAffineMatrixEnvelope _sourceLocal;
    private readonly SceneTrsFactorPointEvidence? _writtenFactorPointEvidence;
    private readonly SceneTrsPointEvidence? _writtenPointEvidence;

    /// <summary>Owns a copy of finite local bounds and shares only immutable evidence from this same phase.</summary>
    /// <param name="sourceLocal">
    ///     Source local image or folded destination-local coefficients for the separate destination
    ///     recurrence.
    /// </param>
    /// <param name="parent">Completed optional parent record, or null only for an original root.</param>
    /// <param name="output">The unchanged phase output context, including root difference bounds.</param>
    /// <param name="localContributions">
    ///     Sixteen finite nonnegative node-local losses, or separately qualified rounding, with
    ///     an exact zero affine border.
    /// </param>
    /// <param name="destinationReference">
    ///     Exact reference owner for destination-only evidence; null for source-runtime
    ///     comparison.
    /// </param>
    /// <param name="destinationLocalRoundoff">
    ///     Whether the existing array contains rounding alone after exact reconstruction of
    ///     the original contributions was checked.
    /// </param>
    /// <param name="writtenPointEvidence">
    ///     Optional actual operands for one factor or ordered owners for exactly two enriched
    ///     factors.
    /// </param>
    private SceneHierarchyPointComparison(SceneAffineMatrixEnvelope sourceLocal, SceneHierarchyPointComparison? parent,
        SceneHierarchyOutputTransform? output, ReadOnlySpan<double> localContributions,
        SceneAffineMatrixEnvelope? destinationReference = null, bool destinationLocalRoundoff = false,
        (SceneTrsPointEvidence? Single, SceneTrsFactorPointEvidence? Pair) writtenPointEvidence = default)
    {
        _sourceLocal = sourceLocal;
        _parent = parent;
        _output = output;
        _localContributions = localContributions.ToArray();
        Depth = (parent?.Depth ?? 0) + 1;
        _destinationReference = destinationReference;
        _destinationLocalRoundoff = destinationLocalRoundoff;
        _writtenPointEvidence = writtenPointEvidence.Single;
        _writtenFactorPointEvidence = writtenPointEvidence.Pair;
    }

    /// <summary>Shares existing immutable recurrence evidence and owns the completed matrix comparison snapshot.</summary>
    /// <param name="source">The unchanged local recurrence and completed parent chain for this phase.</param>
    /// <param name="comparison">Sixteen admitted finite nonnegative complete comparison-space matrix errors.</param>
    /// <param name="destinationRuntime">
    ///     Optional completed actual destination image matched to the retained reference and
    ///     output owners.
    /// </param>
    /// <param name="sourceDocumentWorld">
    ///     Optional original authoritative world before ideal output mapping, retained only by
    ///     its producer.
    /// </param>
    private SceneHierarchyPointComparison(SceneHierarchyPointComparison source, ReadOnlySpan<double> comparison,
        SceneAffineMatrixEnvelope? destinationRuntime = null, SceneAffineMatrixEnvelope? sourceDocumentWorld = null)
    {
        _sourceLocal = source._sourceLocal;
        _parent = source._parent;
        _output = source._output;
        _localContributions = source._localContributions;
        _completedMatrixComparison = comparison.ToArray();
        Depth = source.Depth;
        _destinationReference = source._destinationReference;
        _completedDestinationRuntime = destinationRuntime;
        _sourceDocumentWorld = sourceDocumentWorld ?? source._sourceDocumentWorld;
        _destinationLocalRoundoff = source._destinationLocalRoundoff;
        _writtenPointEvidence = source._writtenPointEvidence;
        _writtenFactorPointEvidence = source._writtenFactorPointEvidence;
    }

    /// <summary>Maximum node visits in one complete optional query, prepaid by callers with persistent work budgets.</summary>
    internal int Depth { get; }

    /// <summary>Creates optional phase evidence only for a complete bounded chain with finite local contributions.</summary>
    /// <param name="sourceLocal">Actual source local matrix already admitted by the original hierarchy proof.</param>
    /// <param name="parent">Original parent evidence; an absent parent refinement must never be treated as a root.</param>
    /// <param name="output">The same output context used for the entire hierarchy phase.</param>
    /// <param name="localContributions">Bounds on local conversion and independently executed node rounding only.</param>
    /// <returns>A privately owned immutable record, or null without altering the original matrix proof.</returns>
    internal static SceneHierarchyPointComparison? TryCreate(SceneAffineMatrixEnvelope sourceLocal,
        SceneHierarchyNodeError? parent, SceneHierarchyOutputTransform? output, ReadOnlySpan<double> localContributions)
    {
        var previous = parent?.PointComparison;
        if (parent is not null && (previous is null || previous.Depth >= MaximumDepth ||
                                   !ReferenceEquals(previous._output, output)))
        {
            return null;
        }

        if (localContributions.Length != 16)
        {
            return null;
        }

        for (var index = 0; index < localContributions.Length; index++)
        {
            if (!double.IsFinite(localContributions[index]) || localContributions[index] < 0 ||
                ((index & 3) == 3 && !localContributions[index].Equals(0d)))
            {
                return null;
            }
        }

        return new SceneHierarchyPointComparison(sourceLocal, previous, output, localContributions);
    }

    /// <summary>Retains a destination-minus-authoritative-reference recurrence without inferring source local arithmetic.</summary>
    /// <param name="reference">The exact current node's authoritative comparison reference owner.</param>
    /// <param name="local">Exact-real product of the actual destination local factor images.</param>
    /// <param name="parent">Matching completed parent evidence, or null for an actual root.</param>
    /// <param name="output">The identical output owner, including actual-minus-ideal root error.</param>
    /// <param name="contributions">Finite bounds on local reference defect plus independently executed destination rounding.</param>
    /// <returns>A bounded destination-only recurrence, or null when its complete parent chain is unavailable.</returns>
    internal static SceneHierarchyPointComparison? TryCreateDestination(SceneAffineMatrixEnvelope reference,
        SceneAffineMatrixEnvelope local, SceneHierarchyNodeError? parent, SceneHierarchyOutputTransform? output,
        ReadOnlySpan<double> contributions)
    {
        return TryCreateDestination(reference, local, parent, output, contributions, []);
    }

    /// <summary>Optionally separates executed rounding from a destination's signed local reference defect.</summary>
    /// <param name="reference">The unchanged authoritative comparison reference owner.</param>
    /// <param name="local">The exact-real folded product of the admitted actual destination factors.</param>
    /// <param name="parent">Matching completed destination-parent evidence, or null only for a root.</param>
    /// <param name="output">The identical ideal-source and actual-destination output owner.</param>
    /// <param name="contributions">The original complete component contributions, admitted before optional separation.</param>
    /// <param name="roundoff">
    ///     Empty, or sixteen independently proved errors of the completed factor execution relative to its
    ///     exact product over actual parent operands.
    /// </param>
    /// <param name="writtenPointEvidence">
    ///     Actual-operand evidence for one factor or original ordered owners for precisely two
    ///     factors.
    /// </param>
    /// <returns>
    ///     The original recurrence, optionally retaining only rounding in its existing array when every original
    ///     contribution reconstructs exactly.
    /// </returns>
    /// <remarks>
    ///     Parent identities, depth and all original contribution checks remain mandatory. Invalid separate
    ///     rounding or a reconstruction mismatch retains the original array meaning. No error is obtained by subtracting
    ///     bounds. The qualified form uses one mode flag and the same sixteen-double allocation; reference owners are
    ///     already retained. Preparation takes constant work after the caller's bounded factor folding.
    /// </remarks>
    internal static SceneHierarchyPointComparison? TryCreateDestination(SceneAffineMatrixEnvelope reference,
        SceneAffineMatrixEnvelope local, SceneHierarchyNodeError? parent, SceneHierarchyOutputTransform? output,
        ReadOnlySpan<double> contributions, ReadOnlySpan<double> roundoff,
        (SceneTrsPointEvidence? Single, SceneTrsFactorPointEvidence? Pair) writtenPointEvidence = default)
    {
        var previous = parent?.DestinationPointComparison;
        if (parent is not null && (previous is null || previous.Depth >= MaximumDepth ||
                                   !previous.MatchesDestinationReference(parent.ReferenceWorld, output)))
        {
            return null;
        }

        if (contributions.Length != 16)
        {
            return null;
        }

        for (var lane = 0; lane < contributions.Length; lane++)
        {
            if (!double.IsFinite(contributions[lane]) || contributions[lane] < 0 ||
                ((lane & 3) == 3 && !contributions[lane].Equals(0d)))
            {
                return null;
            }
        }

        var separate = QualifiesLocalRoundoff(reference, local, parent?.ReferenceWorld ?? output?.IdealSourceTransform,
            contributions, roundoff);
        return new SceneHierarchyPointComparison(local, previous, output, separate ? roundoff : contributions,
            reference, separate,
            writtenPointEvidence);
    }

    /// <summary>Requires exact reconstruction of every admitted original component contribution.</summary>
    /// <param name="reference">The unchanged destination comparison reference.</param>
    /// <param name="local">Folded actual local coefficients.</param>
    /// <param name="parentReference">The exact parent reference or ideal output root, absent only for an untransformed root.</param>
    /// <param name="contributions">The original finite admitted local contributions.</param>
    /// <param name="roundoff">Optional separately proved executed rounding.</param>
    /// <returns>Whether replacing the array payload by rounding preserves the entire original unsigned proof exactly.</returns>
    private static bool QualifiesLocalRoundoff(SceneAffineMatrixEnvelope reference, SceneAffineMatrixEnvelope local,
        SceneAffineMatrixEnvelope? parentReference, ReadOnlySpan<double> contributions, ReadOnlySpan<double> roundoff)
    {
        if (!ValidComparison(roundoff))
        {
            return false;
        }

        for (var lane = 0; lane < roundoff.Length; lane++)
        {
            if ((lane & 3) == 3)
            {
                if (!roundoff[lane].Equals(0d))
                {
                    return false;
                }

                continue;
            }

            var defect = LocalReferenceDefect(local, reference, parentReference, lane / 4, lane & 3);
#pragma warning disable S1244 // Exact reconstruction preserves the original proof; a tolerance could admit a smaller bound.
            if (!double.IsFinite(defect.Low) || !double.IsFinite(defect.High) ||
                !SceneHierarchyArithmetic.Sum(defect.Magnitude(), roundoff[lane]).Equals(contributions[lane]))
            {
                return false;
            }
#pragma warning restore S1244
        }

        return true;
    }

    /// <summary>Reconstructs the original local reference defect with exactly the admitted matrix-product interval order.</summary>
    /// <param name="local">Actual folded local coefficients.</param>
    /// <param name="reference">Unchanged current authoritative reference.</param>
    /// <param name="parentReference">Matching parent reference or ideal output root, or null for a root with no output.</param>
    /// <param name="row">Local row.</param>
    /// <param name="axis">Comparison-space column.</param>
    /// <returns>The same signed interval used by the original component contribution, without allocating matrix nodes.</returns>
    /// <remarks>
    ///     All four products and ascending additions, including zero terms, match ExactProduct. A root
    ///     without output uses the local component directly instead of introducing an identity multiplication.
    /// </remarks>
    private static Bound LocalReferenceDefect(SceneAffineMatrixEnvelope local, SceneAffineMatrixEnvelope reference,
        SceneAffineMatrixEnvelope? parentReference, int row, int axis)
    {
        var value = local.Components[row * 4 + axis];
        if (parentReference is not null)
        {
            value = local.Components[row * 4] * parentReference.Components[axis];
            for (var lane = 1; lane < 4; lane++)
            {
                value += local.Components[row * 4 + lane] * parentReference.Components[lane * 4 + axis];
            }
        }

        return value - reference.Components[row * 4 + axis];
    }

    /// <summary>Checks both immutable owners before treating a recurrence as destination error relative to a reference.</summary>
    internal bool MatchesDestinationReference(SceneAffineMatrixEnvelope reference,
        SceneHierarchyOutputTransform? output)
    {
        return ReferenceEquals(_destinationReference, reference) && ReferenceEquals(_output, output);
    }

    /// <summary>Attaches privately owned final matrix bounds without changing the original recurrence or its admission.</summary>
    /// <param name="comparison">
    ///     This node's completed actual destination-minus-source comparison-space bounds,
    ///     including all ancestor and output-root losses, after the original finite admission and optional minima.
    /// </param>
    /// <returns>A new immutable record with sixteen copied bounds, or this unchanged record for invalid optional data.</returns>
    /// <remarks>
    ///     Fixed-size validation and copying take O(1) work and storage. Chains without these snapshots retain
    ///     their original full-contraction behavior; no matrix error replaces a prefix or a separately executed loss.
    /// </remarks>
    internal SceneHierarchyPointComparison WithCompletedMatrixComparison(ReadOnlySpan<double> comparison)
    {
        if (!ValidComparison(comparison))
        {
            return this;
        }

        return new SceneHierarchyPointComparison(this, comparison);
    }

    /// <summary>Retains signed destination deviations from an already completed same-reference world image.</summary>
    /// <param name="reference">The identical authoritative reference owner used when creating this destination recurrence.</param>
    /// <param name="runtime">The complete actual destination world image from that same node, window and output execution.</param>
    /// <param name="output">The identical output owner used by the recurrence.</param>
    /// <param name="comparison">
    ///     Sixteen completed destination-versus-reference component bounds, including every ancestor and
    ///     root loss.
    /// </param>
    /// <param name="sourceDocumentWorld">
    ///     The producer's exact authoritative source owner before output mapping, or null
    ///     without native provenance.
    /// </param>
    /// <returns>
    ///     A record with the existing copied bounds and a borrowed runtime owner, or the original record for invalid
    ///     owners or bounds.
    /// </returns>
    /// <remarks>
    ///     The caller must complete original matrix admission before attachment. A nonfinite or disjoint
    ///     image difference disables only the signed candidate; the independently certified unsigned comparison remains.
    ///     Validation takes constant work. Storage adds one immutable owner reference to the existing bound snapshot,
    ///     and each query uses fixed scratch within its unchanged bounded ancestor traversal.
    /// </remarks>
    internal SceneHierarchyPointComparison WithCompletedDestinationComparison(SceneAffineMatrixEnvelope reference,
        SceneAffineMatrixEnvelope runtime, SceneHierarchyOutputTransform? output, ReadOnlySpan<double> comparison,
        SceneAffineMatrixEnvelope? sourceDocumentWorld = null)
    {
        if (_destinationReference is null || runtime is null || !MatchesDestinationReference(reference, output) ||
            !ValidComparison(comparison))
        {
            return this;
        }

        for (var lane = 0; lane < comparison.Length; lane++)
        {
            if (!TrySignedDifference(runtime.Components[lane], reference.Components[lane], comparison[lane], out _))
            {
                return new SceneHierarchyPointComparison(this, comparison, sourceDocumentWorld: sourceDocumentWorld);
            }
        }

        return new SceneHierarchyPointComparison(this, comparison, runtime, sourceDocumentWorld);
    }

    /// <summary>Requires a complete finite nonnegative component snapshot before retaining any optional cut.</summary>
    /// <param name="comparison">Candidate whole-matrix error bounds.</param>
    /// <returns>Whether all sixteen independent bounds are admissible.</returns>
    private static bool ValidComparison(ReadOnlySpan<double> comparison)
    {
        if (comparison.Length != 16)
        {
            return false;
        }

        foreach (var error in comparison)
        {
            if (!double.IsFinite(error) || error < 0)
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Bounds all three exact-real point-world differences in one iterative parent traversal.</summary>
    /// <param name="point">Four finite exact-real point intervals; the homogeneous lane must be exactly one.</param>
    /// <param name="output">The phase output identity; mismatched contexts cannot borrow this evidence.</param>
    /// <param name="errors">Exactly three caller-owned result lanes, left untouched unless the entire query succeeds.</param>
    /// <param name="token">Cancellation before traversal, at every bounded step and before publication.</param>
    /// <returns>Whether all three finite nonnegative bounds were published; failure preserves the caller's fallback.</returns>
    /// <exception cref="OperationCanceledException">Cancellation is requested before publication.</exception>
    internal bool TryEnclose(ReadOnlySpan<Bound> point, SceneHierarchyOutputTransform? output, Span<double> errors,
        CancellationToken token)
    {
        return TryEnclose(point, output, errors, [], token);
    }

    /// <summary>Bounds all three axes and reports which complete cut, if any, won each published lane.</summary>
    /// <param name="point">Four finite exact-real point intervals; the homogeneous lane must be exactly one.</param>
    /// <param name="output">The phase output identity; mismatched contexts cannot borrow this evidence.</param>
    /// <param name="errors">Exactly three caller-owned result lanes, left untouched unless the entire query succeeds.</param>
    /// <param name="cutDepths">
    ///     Empty, or three diagnostic lanes receiving the winning cut's traversal step per axis, or minus
    ///     one when the full traversal won.
    /// </param>
    /// <param name="token">Cancellation before traversal, at every bounded step and before publication.</param>
    /// <returns>Whether all three finite nonnegative bounds were published; failure preserves the caller's fallback.</returns>
    /// <exception cref="ArgumentException">The cut-depth lanes are neither empty nor three.</exception>
    /// <exception cref="OperationCanceledException">Cancellation is requested before publication.</exception>
    /// <remarks>
    ///     The published lanes are identical to the lane-only overload; the cut depths add no arithmetic and are
    ///     written together with the lanes.
    /// </remarks>
    internal bool TryEnclose(ReadOnlySpan<Bound> point, SceneHierarchyOutputTransform? output, Span<double> errors,
        Span<int> cutDepths, CancellationToken token)
    {
        return TryEnclose(point, output, errors, cutDepths, [], token);
    }

    /// <summary>Copies the evaluated winning proof terms without changing any bound or publication gate.</summary>
    /// <param name="point">Four finite exact-real point intervals with homogeneous one.</param>
    /// <param name="output">The identical phase output owner.</param>
    /// <param name="errors">Exactly three fallback lanes, unchanged unless the entire query completes.</param>
    /// <param name="cutDepths">Empty, or three winning cut depths, with minus one for a full traversal.</param>
    /// <param name="diagnostics">Empty, or three attribution lanes, unchanged on failed or canceled queries.</param>
    /// <param name="token">Cancellation before work, at each ancestor and immediately before publication.</param>
    /// <returns>Whether all three original finite traversals and their optional refinements completed.</returns>
    /// <exception cref="ArgumentException">Either optional diagnostic span is neither empty nor three.</exception>
    /// <exception cref="OperationCanceledException">Cancellation is requested before publication.</exception>
    /// <remarks>
    ///     Attribution uses fixed private stack scratch in the same traversal. Additional descriptive sums
    ///     never feed a bound; the original arithmetic order, strict cut improvements and full-traversal tie precedence
    ///     are unchanged. Separately qualified local rounding excludes the output-root charge and legacy contributions
    ///     whose rounding was not separated. Full traversal diagnostics put the complete selected bound in Prefix.
    /// </remarks>
    internal bool TryEnclose(ReadOnlySpan<Bound> point, SceneHierarchyOutputTransform? output, Span<double> errors,
        Span<int> cutDepths, Span<SceneHierarchyPointAxisAttribution> diagnostics, CancellationToken token)
    {
        return TryEnclose(point, output, errors, cutDepths, diagnostics, [], token);
    }

    /// <summary>Optionally intersects the initial destination-reference point with a separately qualified complete image.</summary>
    /// <param name="point">Four finite exact-real point lanes with homogeneous one.</param>
    /// <param name="output">The identical phase output owner.</param>
    /// <param name="errors">Three output allowances, unchanged unless the complete original traversal succeeds.</param>
    /// <param name="cutDepths">Empty or three winning-cut diagnostics.</param>
    /// <param name="diagnostics">Empty or three detailed attribution lanes.</param>
    /// <param name="sourceReferenceImage">
    ///     Empty or three complete images of this same point times the exact
    ///     destination-reference owner.
    /// </param>
    /// <param name="token">Cancels the original traversal and atomic publication.</param>
    /// <returns>Whether every original finite traversal completed; unavailable optional images retain the old proof.</returns>
    /// <remarks>
    ///     The caller establishes image provenance. The original TransformPoint must succeed before all
    ///     three finite intersections can replace only initialReference. Disjoint or nonfinite optional lanes retain
    ///     every original reference lane. No traversal, cut, composition loss or finite-admission gate is removed.
    /// </remarks>
    [SuppressMessage("Sonar", "S1244", Justification =
        "Exact homogeneous one is a structural proof premise; approximate equality would omit real coordinate uncertainty.")]
    internal bool TryEnclose(ReadOnlySpan<Bound> point, SceneHierarchyOutputTransform? output, Span<double> errors,
        Span<int> cutDepths, Span<SceneHierarchyPointAxisAttribution> diagnostics,
        ReadOnlySpan<Bound> sourceReferenceImage, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (sourceReferenceImage.Length is not (0 or 3))
        {
            throw new ArgumentException("A source reference image requires zero or three lanes.",
                nameof(sourceReferenceImage));
        }

        if (cutDepths.Length is not (0 or 3))
        {
            throw new ArgumentException("Cut depths require zero or three diagnostic lanes.", nameof(cutDepths));
        }

        if (diagnostics.Length is not (0 or 3))
        {
            throw new ArgumentException("Hierarchy attribution requires zero or three diagnostic lanes.",
                nameof(diagnostics));
        }

        if (point.Length != 4 || errors.Length != 3 || !ReferenceEquals(_output, output) ||
            !point[3].Low.Equals(1d) || !point[3].High.Equals(1d))
        {
            return false;
        }

        foreach (var value in point)
        {
            if (!double.IsFinite(value.Low) || !double.IsFinite(value.High) || value.Low > value.High)
            {
                return false;
            }
        }

        Span<Bound> current = stackalloc Bound[4];
        Span<Bound> next = stackalloc Bound[4];
        Span<double> result = stackalloc double[3];
        Span<double> refined = stackalloc double[3];
        Span<Bound> initialReference = stackalloc Bound[4];
        Span<double> pathRoundoff = stackalloc double[3];
        Span<double> best = stackalloc double[3];
        Span<int> bestSteps = stackalloc int[3];
        var prefixDiagnostics = diagnostics.IsEmpty
            ? Span<SceneHierarchyPointAxisAttribution>.Empty
            : stackalloc SceneHierarchyPointAxisAttribution[3];
        var bestDiagnostics = diagnostics.IsEmpty
            ? Span<SceneHierarchyPointAxisAttribution>.Empty
            : stackalloc SceneHierarchyPointAxisAttribution[3];
        result.Clear();
        refined.Clear();
        pathRoundoff.Clear();
        best.Fill(double.PositiveInfinity);
        bestSteps.Fill(-1);
        prefixDiagnostics.Fill(new SceneHierarchyPointAxisAttribution { LargestLocalRoundoffDepth = -1 });
        bestDiagnostics.Clear();
        point.CopyTo(current);
        var destinationPath =
            _destinationReference is { } reference && TransformPoint(point, reference, initialReference);
        if (destinationPath && !sourceReferenceImage.IsEmpty)
        {
            IntersectInitialReference(initialReference, sourceReferenceImage);
        }

        var cursor = this;
        for (var step = 0; step < MaximumDepth; step++)
        {
            token.ThrowIfCancellationRequested();
            cursor.RefineCompletedCut(current, refined, best, bestSteps, step, prefixDiagnostics, bestDiagnostics);
            if (destinationPath && cursor._completedDestinationRuntime is { } runtime)
            {
                RefineDestinationPath(current, runtime, initialReference, pathRoundoff, best, bestSteps, step,
                    prefixDiagnostics, bestDiagnostics);
            }

            cursor.AccumulateLocal(current, result, refined, destinationPath ? pathRoundoff : Span<double>.Empty,
                prefixDiagnostics, step);
            destinationPath &= cursor._destinationLocalRoundoff;
            if (cursor._parent is null && output is null)
            {
                // This extra final coefficient fold is optional; the original root traversal did not require it.
                if (destinationPath && TransformPoint(current, cursor._sourceLocal, next))
                {
                    RefineDestinationPath(next, null, initialReference, pathRoundoff, best, bestSteps, -1,
                        prefixDiagnostics, bestDiagnostics);
                }

                return Publish(result, refined, best, bestSteps, errors, cutDepths,
                    prefixDiagnostics, bestDiagnostics, diagnostics, token);
            }

            if (!TransformPoint(current, cursor._sourceLocal, next))
            {
                return false;
            }

            if (cursor._parent is null)
            {
                // The root recurrence ends at actualDestinationRoot - idealSourceTransform.
                for (var axis = 0; axis < 3; axis++)
                for (var row = 0; row < 4; row++)
                {
                    var loss = SceneHierarchyArithmetic.Product(next[row].Magnitude(),
                        output!.MaximumRootComponentErrors[row * 4 + axis]);
                    result[axis] = SceneHierarchyArithmetic.Sum(result[axis], loss);
                    refined[axis] = SceneHierarchyArithmetic.Sum(refined[axis], loss);
                    if (destinationPath)
                    {
                        pathRoundoff[axis] = SceneHierarchyArithmetic.Sum(pathRoundoff[axis], loss);
                    }
                }

                if (destinationPath)
                {
                    RefineDestinationPath(next, output!.IdealSourceTransform, initialReference, pathRoundoff, best,
                        bestSteps, -1,
                        prefixDiagnostics, bestDiagnostics);
                }

                return Publish(result, refined, best, bestSteps, errors, cutDepths,
                    prefixDiagnostics, bestDiagnostics, diagnostics, token);
            }

            next.CopyTo(current);
            cursor = cursor._parent;
        }

        return false;
    }

    /// <summary>Optionally compares qualified native and destination edges before their common parent dependence is lost.</summary>
    /// <param name="pose">The exact source pose whose immutable worlds were retained by the completed destination proof.</param>
    /// <param name="node">Its original source node; destination compaction is never inferred from array positions.</param>
    /// <param name="point">Four finite exact-real coefficient intervals with homogeneous one.</param>
    /// <param name="output">The identical output owner used by every retained destination edge.</param>
    /// <param name="completedErrors">Three finite original query bounds; only strict complete minima replace them.</param>
    /// <param name="cutDepths">Empty or three original diagnostic lanes, updated only with a winning error.</param>
    /// <param name="diagnostics">Empty or three original attribution lanes, published with the same strict minima.</param>
    /// <param name="token">Cancels every bounded edge and immediately before atomic publication.</param>
    /// <returns>Whether at least one complete native candidate strictly improves the admitted original proof.</returns>
    /// <remarks>
    ///     The caller completes the original traversal first. With actual native coefficients N, destination
    ///     coefficients L and ideal output O, D-S*O = L*(Dp-Sp*O)+(L-N)*Sp*O+ed-es*O. Signed point contraction
    ///     precedes each local magnitude; a separate optional prefix retains signed final-axis defects through
    ///     a completed signed cut or the full root. Both independently executed world errors remain charged. Native basis
    ///     uncertainty belongs to N, while native world rounding is mapped only once through O. Unsupported native
    ///     edges stop at an already completed ancestor cut. Wrong provenance discards this entire optional query.
    ///     Fixed scratch and at most MaximumDepth visits require a separately prepaid walk; no point result is cached.
    /// </remarks>
    [SuppressMessage("Sonar", "S107", Justification =
        "Explicit source provenance and fixed proof/diagnostic spans preserve atomic optional publication.")]
    [SuppressMessage("Sonar", "S1244", Justification =
        "Exact homogeneous one is a structural premise; a tolerance would discard real coordinate uncertainty.")]
    internal bool TryContractNative(SceneSourcePoseEnclosure pose, int node, ReadOnlySpan<Bound> point,
        SceneHierarchyOutputTransform? output, Span<double> completedErrors, Span<int> cutDepths,
        Span<SceneHierarchyPointAxisAttribution> diagnostics, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(pose);
        ArgumentOutOfRangeException.ThrowIfNegative(node);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(node, pose.WorldMatrices.Count);
        if (completedErrors.Length != 3 || cutDepths.Length is not (0 or 3) || diagnostics.Length is not (0 or 3))
        {
            throw new ArgumentException(
                "A native point comparison requires three errors and zero or three diagnostic lanes.");
        }

        if (point.Length != 4 || !point[3].Low.Equals(1d) || !point[3].High.Equals(1d))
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

        foreach (var error in completedErrors)
        {
            if (!double.IsFinite(error) || error < 0)
            {
                return false;
            }
        }

        Span<Bound> current = stackalloc Bound[4];
        Span<Bound> next = stackalloc Bound[4];
        Span<Bound> nativeLocal = stackalloc Bound[16];
        Span<double> nativeRoundoff = stackalloc double[16];
        Span<double> prefix = stackalloc double[3];
        Span<Bound> signedPrefix = stackalloc Bound[3];
        Span<double> prefixRoundoff = stackalloc double[3];
        Span<double> best = stackalloc double[3];
        Span<int> bestSteps = stackalloc int[3];
        var prefixDiagnostics = diagnostics.IsEmpty
            ? Span<SceneHierarchyPointAxisAttribution>.Empty
            : stackalloc SceneHierarchyPointAxisAttribution[3];
        var bestDiagnostics = diagnostics.IsEmpty
            ? Span<SceneHierarchyPointAxisAttribution>.Empty
            : stackalloc SceneHierarchyPointAxisAttribution[3];
        prefix.Clear();
        signedPrefix.Clear();
        prefixRoundoff.Clear();
        best.Fill(double.PositiveInfinity);
        bestSteps.Fill(-1);
        prefixDiagnostics.Fill(new SceneHierarchyPointAxisAttribution { LargestLocalRoundoffDepth = -1 });
        bestDiagnostics.Clear();
        Span<Bound> precedingPoint = stackalloc Bound[4];
        Span<Bound> precedingNative = stackalloc Bound[16];
        Span<Bound> precedingPrefix = stackalloc Bound[3];
        scoped NativePredecessorCapture predecessor = default;
        point.CopyTo(current);
        var cursor = this;
        for (var step = 0; step < MaximumDepth; step++)
        {
            token.ThrowIfCancellationRequested();
            if (!ReferenceEquals(cursor._output, output) ||
                !ReferenceEquals(cursor._sourceDocumentWorld, pose.WorldMatrices[node]))
            {
                return false;
            }

            cursor.RefineCompletedCut(current, prefix, best, bestSteps, step, prefixDiagnostics, bestDiagnostics,
                signedPrefix, prefixRoundoff, predecessor);
            var parent = pose.GetParentIndex(node);
            if (parent < 0
                    ? cursor._parent is not null
                    : cursor._parent is null ||
                      !ReferenceEquals(cursor._parent._sourceDocumentWorld, pose.WorldMatrices[parent]))
            {
                return false;
            }

            if (!cursor._destinationLocalRoundoff ||
                !SceneGranny2WorldPointImages.TryPrepareLocal(pose, node, nativeLocal, nativeRoundoff, token))
            {
                break;
            }

            predecessor = default;
            if (!diagnostics.IsEmpty && cursor._parent is
                    { _destinationReference: { } reference, _completedDestinationRuntime: { } runtime } owner)
            {
                current.CopyTo(precedingPoint);
                nativeLocal.CopyTo(precedingNative);
                signedPrefix.CopyTo(precedingPrefix);
                predecessor = new NativePredecessorCapture(precedingPoint, precedingNative, precedingPrefix)
                {
                    Pose = pose, Node = node, ParentNode = parent, Depth = step, Parent = owner,
                    Output = output, Frame = pose.NativeFrames[node], Written = cursor._sourceLocal,
                    Runtime = runtime, Reference = reference,
                    HasWrittenPointEvidence = cursor._writtenPointEvidence is not null,
                    HasWrittenFactorEvidence = cursor._writtenFactorPointEvidence is not null
                };
            }

            if (!cursor.AccumulateNative(current, nativeLocal, nativeRoundoff, prefix, prefixDiagnostics, step,
                    pose.NativeFrames[node]!, signedPrefix, prefixRoundoff, token) ||
                !TransformPoint(current, cursor._sourceLocal, next))
            {
                break;
            }

            if (parent < 0)
            {
                for (var axis = 0; axis < 3; axis++)
                {
                    var full = prefix[axis];
                    var signedFull = Finite(signedPrefix[axis])
                        ? SceneHierarchyArithmetic.Sum(signedPrefix[axis].Magnitude(), prefixRoundoff[axis])
                        : double.PositiveInfinity;
                    if (output is not null)
                    {
                        for (var row = 0; row < 4; row++)
                        {
                            var rootLoss = SceneHierarchyArithmetic.Product(
                                next[row].Magnitude(), output.MaximumRootComponentErrors[row * 4 + axis]);
                            full = SceneHierarchyArithmetic.Sum(full, rootLoss);
                            signedFull = SceneHierarchyArithmetic.Sum(signedFull, rootLoss);
                        }
                    }

                    if (double.IsFinite(full) && double.IsFinite(signedFull))
                    {
                        full = Math.Min(full, signedFull);
                    }

                    if (!double.IsFinite(full) || full >= best[axis])
                    {
                        continue;
                    }

                    best[axis] = full;
                    bestSteps[axis] = -1;
                    if (!bestDiagnostics.IsEmpty)
                    {
                        bestDiagnostics[axis] = Describe(prefixDiagnostics[axis],
                            SceneHierarchyPointBoundKind.SignedLocalTraversal, -1, full, 0);
                    }
                }

                break;
            }

            next.CopyTo(current);
            cursor = cursor._parent!;
            node = parent;
        }

        token.ThrowIfCancellationRequested();
        var changed = false;
        for (var axis = 0; axis < 3; axis++)
        {
            if (!double.IsFinite(best[axis]) || best[axis] >= completedErrors[axis])
            {
                continue;
            }

            completedErrors[axis] = best[axis];
            if (!cutDepths.IsEmpty)
            {
                cutDepths[axis] = bestSteps[axis];
            }

            if (!diagnostics.IsEmpty)
            {
                diagnostics[axis] = bestDiagnostics[axis];
            }

            changed = true;
        }

        return changed;
    }

    /// <summary>Contracts one signed native local defect and charges both original world executions in comparison axes.</summary>
    /// <param name="point">Exact-real descendant point coefficients.</param>
    /// <param name="nativeLocal">Actual stored native basis and translation, with exact affine border.</param>
    /// <param name="nativeRoundoff">Native world-operation errors over the actual stored source parent.</param>
    /// <param name="prefix">Private accumulated complete local-defect magnitudes and execution losses.</param>
    /// <param name="diagnostics">Private running execution-loss attribution.</param>
    /// <param name="step">The current original ancestor depth.</param>
    /// <param name="frame">The same source owner's admitted frame used to prepare the native local coefficients.</param>
    /// <param name="token">Cancels optional point contraction before any completed result is published.</param>
    /// <param name="signedPrefix">Private sum of complete local defects already mapped into final comparison axes.</param>
    /// <param name="prefixRoundoff">Private sum of the same independent world losses charged to the unsigned prefix.</param>
    /// <returns>Whether every updated private axis remains finite.</returns>
    [SuppressMessage("Sonar", "S107", Justification =
        "The exact admitted native frame and cancellation token accompany the existing explicit proof and diagnostic spans.")]
    private bool AccumulateNative(ReadOnlySpan<Bound> point, ReadOnlySpan<Bound> nativeLocal,
        ReadOnlySpan<double> nativeRoundoff, Span<double> prefix,
        Span<SceneHierarchyPointAxisAttribution> diagnostics, int step, SceneGranny2FrameBounds frame,
        Span<Bound> signedPrefix, Span<double> prefixRoundoff, CancellationToken token)
    {
        Span<Bound> localDifference = stackalloc Bound[4];
        Span<Bound> difference = stackalloc Bound[4];
        localDifference.Clear();
        for (var axis = 0; axis < 3; axis++)
        {
            var sum = Bound.Exact(0);
            for (var row = 0; row < 4; row++)
            {
                if (point[row].Magnitude().Equals(0d))
                {
                    continue;
                }

                var delta = _sourceLocal.Components[row * 4 + axis] - nativeLocal[row * 4 + axis];
                if (!delta.Magnitude().Equals(0d))
                {
                    sum += point[row] * delta;
                }
            }

            if (!Finite(sum))
            {
                return false;
            }

            localDifference[axis] = sum;
        }

        RefineNativeLocalDifference(frame, point, nativeLocal, localDifference, token);
        var parentReference = _parent?._destinationReference ?? _output?.IdealSourceTransform;
        if (parentReference is null)
        {
            localDifference.CopyTo(difference);
        }
        else if (!TransformPoint(localDifference, parentReference, difference))
        {
            return false;
        }
        else
        {
            RefineNativeProjectedDifference(frame, point, nativeLocal, parentReference, difference, token);
            RefineNativeCenteredDifference(frame, point, nativeLocal, parentReference, localDifference, difference,
                token);
        }

        for (var axis = 0; axis < 3; axis++)
        {
            var rounding = 0d;
            for (var row = 0; row < 4; row++)
            {
                var source = nativeRoundoff[row * 4 + axis];
                if (_output is not null)
                {
                    source = 0;
                    for (var lane = 0; lane < 3; lane++)
                    {
                        source = SceneHierarchyArithmetic.Sum(source, SceneHierarchyArithmetic.Product(
                            nativeRoundoff[row * 4 + lane],
                            _output.IdealSourceTransform.Components[lane * 4 + axis].Magnitude()));
                    }
                }

                var loss = SceneHierarchyArithmetic.Product(point[row].Magnitude(),
                    SceneHierarchyArithmetic.Sum(_localContributions[row * 4 + axis], source));
                rounding = SceneHierarchyArithmetic.Sum(rounding, loss);
                if (!diagnostics.IsEmpty && loss > diagnostics[axis].LargestLocalRoundoff)
                {
                    diagnostics[axis] = diagnostics[axis] with
                    {
                        LargestLocalRoundoff = loss, LargestLocalRoundoffDepth = step
                    };
                }
            }

            prefix[axis] = SceneHierarchyArithmetic.Sum(prefix[axis],
                SceneHierarchyArithmetic.Sum(difference[axis].Magnitude(), rounding));
            if (!double.IsFinite(prefix[axis]))
            {
                return false;
            }

            signedPrefix[axis] += difference[axis];
            prefixRoundoff[axis] = SceneHierarchyArithmetic.Sum(prefixRoundoff[axis], rounding);
            if (!diagnostics.IsEmpty)
            {
                diagnostics[axis] = diagnostics[axis] with
                {
                    DescendantRoundoff = SceneHierarchyArithmetic.Sum(diagnostics[axis].DescendantRoundoff, rounding)
                };
            }
        }

        return true;
    }

    /// <summary>
    ///     Intersects a completed local defect with the difference of complete written and correlated native point
    ///     images.
    /// </summary>
    /// <param name="frame">The unchanged admitted source frame that supplied the native stored basis and translation.</param>
    /// <param name="point">Four exact-real descendant coefficients with homogeneous one.</param>
    /// <param name="nativeLocal">Sixteen already admitted actual stored native local coefficients.</param>
    /// <param name="localDifference">The complete original q*(L-N) image; its homogeneous zero remains unchanged.</param>
    /// <param name="token">Cancels before arithmetic, native contraction and atomic publication.</param>
    /// <remarks>
    ///     The native point proof retains quaternion and normalization dependence across basis rows.
    ///     Written quaternion/factor evidence contracts the same local point through an identity projection before
    ///     subtraction, retaining its dependence in the uncertain-parent remainder. Both point images include their
    ///     stored-basis uncertainty, while original world-operation losses remain separate in AccumulateNative.
    ///     No shared source/written time relation is assumed. The old coefficient-wise defect
    ///     retains its shared-point cancellation whenever this optional image is wider or unavailable. Fixed scratch
    ///     and constant work stay within the existing ancestor visit; no point store or retained owner is introduced.
    /// </remarks>
    [SuppressMessage("Sonar", "S1244", Justification =
        "Exact homogeneous one is required to include the native translation once without discarding coordinate uncertainty.")]
    private void RefineNativeLocalDifference(SceneGranny2FrameBounds frame, ReadOnlySpan<Bound> point,
        ReadOnlySpan<Bound> nativeLocal, Span<Bound> localDifference, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (!point[3].Low.Equals(1d) || !point[3].High.Equals(1d))
        {
            return;
        }

        Span<Bound> nativePoint = stackalloc Bound[3];
        for (var axis = 0; axis < nativePoint.Length; axis++)
        {
            var value = nativeLocal[12 + axis];
            for (var row = 0; row < 3; row++)
            {
                value += point[row] * nativeLocal[row * 4 + axis];
            }

            if (!Finite(value))
            {
                return;
            }

            nativePoint[axis] = value;
        }

        if (!SceneGranny2SsePointImages.TryContract(frame, point[..3], nativePoint, token))
        {
            return;
        }

        Span<Bound> writtenPoint = stackalloc Bound[4];
        if (!TransformPoint(point, _sourceLocal, writtenPoint))
        {
            return;
        }

        ReadOnlySpan<Bound> identity =
        [
            Bound.Exact(1), Bound.Exact(0), Bound.Exact(0),
            Bound.Exact(0), Bound.Exact(1), Bound.Exact(0),
            Bound.Exact(0), Bound.Exact(0), Bound.Exact(1)
        ];
        _writtenPointEvidence?.TryContractProjected(point[..3], identity, writtenPoint[..3], token);
        _writtenFactorPointEvidence?.TryContractProjected(point[..3], identity, writtenPoint[..3], token);
        Span<Bound> completed = stackalloc Bound[3];
        for (var axis = 0; axis < completed.Length; axis++)
        {
            var candidate = writtenPoint[axis] - nativePoint[axis];
            if (!Finite(candidate))
            {
                return;
            }

            var low = Math.Max(localDifference[axis].Low, candidate.Low);
            var high = Math.Min(localDifference[axis].High, candidate.High);
            if (low > high)
            {
                return;
            }

            completed[axis] = Bound.FromBounds(low, high);
        }

        token.ThrowIfCancellationRequested();
        completed.CopyTo(localDifference);
    }

    /// <summary>Retains quaternion correlation through the complete parent projection of a native local defect.</summary>
    /// <param name="frame">The same admitted source frame that supplied the stored native local.</param>
    /// <param name="point">Four descendant coefficient ranges with exact homogeneous one.</param>
    /// <param name="nativeLocal">Sixteen already admitted native local coefficients.</param>
    /// <param name="parentReference">The qualified source parent in final axes, or the identical ideal output root.</param>
    /// <param name="difference">The completed mapped written-minus-native defect, with homogeneous zero.</param>
    /// <param name="token">Cancels arithmetic and atomic publication.</param>
    /// <remarks>
    ///     Only the parent's linear part acts on a local difference. The native point retains its original
    ///     local translation, while the identical parent translation cancels algebraically before either image is
    ///     enclosed. Independent point, parent and written coefficients acquire no assumed relationship to the native
    ///     quaternion. Stored-basis losses remain inside the native point image; both world-operation losses remain
    ///     unchanged in AccumulateNative. An unavailable, nonfinite or disjoint candidate retains all completed lanes.
    /// </remarks>
    [SuppressMessage("Sonar", "S1244", Justification =
        "Exact homogeneous one includes the native local translation once without discarding coordinate uncertainty.")]
    private void RefineNativeProjectedDifference(SceneGranny2FrameBounds frame, ReadOnlySpan<Bound> point,
        ReadOnlySpan<Bound> nativeLocal, SceneAffineMatrixEnvelope parentReference, Span<Bound> difference,
        CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (!point[3].Low.Equals(1d) || !point[3].High.Equals(1d))
        {
            return;
        }

        Span<Bound> nativePoint = stackalloc Bound[4];
        Span<Bound> projectedNative = stackalloc Bound[4];
        Span<Bound> projection = stackalloc Bound[9];
        for (var axis = 0; axis < 3; axis++)
        {
            var value = nativeLocal[12 + axis];
            for (var row = 0; row < 3; row++)
            {
                value += point[row] * nativeLocal[row * 4 + axis];
                projection[row * 3 + axis] = parentReference.Components[row * 4 + axis];
            }

            if (!Finite(value))
            {
                return;
            }

            nativePoint[axis] = value;
        }

        nativePoint[3] = Bound.Exact(0);
        if (!TransformPoint(nativePoint, parentReference, projectedNative) ||
            !SceneGranny2SsePointImages.TryContractProjected(frame, point[..3], projection, projectedNative[..3],
                token))
        {
            return;
        }

        Span<Bound> writtenPoint = stackalloc Bound[4];
        Span<Bound> projectedWritten = stackalloc Bound[4];
        if (!TransformPoint(point, _sourceLocal, writtenPoint))
        {
            return;
        }

        writtenPoint[3] = Bound.Exact(0);
        if (!TransformPoint(writtenPoint, parentReference, projectedWritten))
        {
            return;
        }

        _writtenPointEvidence?.TryContractProjected(point[..3], projection, projectedWritten[..3], token);
        _writtenFactorPointEvidence?.TryContractProjected(point[..3], projection, projectedWritten[..3], token);
        Span<Bound> completed = stackalloc Bound[3];
        for (var axis = 0; axis < 3; axis++)
        {
            var candidate = projectedWritten[axis] - projectedNative[axis];
            if (!Finite(candidate))
            {
                return;
            }

            var low = Math.Max(difference[axis].Low, candidate.Low);
            var high = Math.Min(difference[axis].High, candidate.High);
            if (low > high)
            {
                return;
            }

            completed[axis] = Bound.FromBounds(low, high);
        }

        token.ThrowIfCancellationRequested();
        completed.CopyTo(difference);
    }

    /// <summary>Preserves shared point and parent coefficients by centering a complete projected native defect.</summary>
    /// <param name="frame">The admitted source frame behind the actual native local coefficients.</param>
    /// <param name="point">Four descendant coefficients with exact homogeneous one.</param>
    /// <param name="nativeLocal">Sixteen admitted actual stored native local coefficients.</param>
    /// <param name="parentReference">The qualified parent whose linear part maps the local defect into final axes.</param>
    /// <param name="localDifference">The completed enclosure E = p*(L-N), including local translation.</param>
    /// <param name="difference">The completed mapped defect, including any prior independent-image intersection.</param>
    /// <param name="token">Cancels before arithmetic, the native query and atomic four-lane publication.</param>
    /// <remarks>
    ///     For finite chosen centers p0 and C0, dp = p-p0 and dC = C-C0 give the exact identity
    ///     p*(L-N)*C = (p0*L-p0*N)*C0 + dp*(L-N)*C0 + E*dC. Only the first term subtracts full images;
    ///     its native image retains quaternion dependence at constant point and parent coefficients. The remainders
    ///     retain the original coefficient-wise defect and completed E, so common point and parent uncertainty is
    ///     not charged independently to the full written and native images. No time correlation is assumed.
    ///     The homogeneous point remainder is zero; parent translation cancels, while native local translation
    ///     remains in the center and E. Original world-operation losses stay outside this exact-real identity.
    ///     Every lane must be finite and intersect the completed bound before any lane is replaced. Exact point
    ///     and parent coefficients reuse the preceding projected query without a duplicate native contraction.
    ///     The first-order remainder retains both (dp*D)*C0 and sum_i dp_i*(D_i*C0), where D=L-N;
    ///     their intersection preserves each shared point coefficient through the fixed projection.
    /// </remarks>
    private void RefineNativeCenteredDifference(SceneGranny2FrameBounds frame, ReadOnlySpan<Bound> point,
        ReadOnlySpan<Bound> nativeLocal, SceneAffineMatrixEnvelope parentReference, ReadOnlySpan<Bound> localDifference,
        Span<Bound> difference, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (BitConverter.DoubleToInt64Bits(point[3].Low) != BitConverter.DoubleToInt64Bits(1d) ||
            BitConverter.DoubleToInt64Bits(point[3].High) != BitConverter.DoubleToInt64Bits(1d) ||
            !Finite(difference[3]))
        {
            return;
        }

        Span<Bound> pointCenter = stackalloc Bound[4];
        Span<Bound> pointRemainder = stackalloc Bound[3];
        if (!TryCenterNativeCoefficients(point[..3], pointCenter[..3], pointRemainder, out var exactPoint))
        {
            return;
        }

        pointCenter[3] = Bound.Exact(1);
        Span<Bound> projection = stackalloc Bound[9];
        Span<Bound> projectionCenter = stackalloc Bound[9];
        Span<Bound> projectionRemainder = stackalloc Bound[9];
        for (var row = 0; row < 3; row++)
        for (var axis = 0; axis < 3; axis++)
        {
            projection[row * 3 + axis] = parentReference.Components[row * 4 + axis];
        }

        Span<Bound> centeredDifference = stackalloc Bound[3];
        if (!TryCenterNativeCoefficients(projection, projectionCenter, projectionRemainder, out var exactProjection) ||
            (exactPoint && exactProjection))
        {
            return;
        }

        if (!TryCenteredNativeProjection(frame, pointCenter, nativeLocal, projectionCenter, centeredDifference,
                token))
        {
            return;
        }

        Span<Bound> localRemainder = stackalloc Bound[3];
        if (!TryNativeLinearRemainder(pointRemainder, nativeLocal, localRemainder))
        {
            return;
        }

        Span<Bound> completed = stackalloc Bound[4];
        for (var axis = 0; axis < 3; axis++)
        {
            var candidate = centeredDifference[axis];
            for (var row = 0; row < 3; row++)
            {
                candidate += localRemainder[row] * projectionCenter[row * 3 + axis] +
                             localDifference[row] * projectionRemainder[row * 3 + axis];
            }

            if (!Finite(candidate) || !Finite(difference[axis]))
            {
                return;
            }

            var low = Math.Max(difference[axis].Low, candidate.Low);
            var high = Math.Min(difference[axis].High, candidate.High);
            if (low > high)
            {
                return;
            }

            completed[axis] = Bound.FromBounds(low, high);
        }

        completed[3] = difference[3];
        RefineNativeProjectedRemainder(pointRemainder, nativeLocal, projectionCenter, projectionRemainder,
            centeredDifference, localDifference, completed, token);
        token.ThrowIfCancellationRequested();
        completed.CopyTo(difference);
    }

    /// <summary>Optionally tightens a completed centered defect without reducing the preceding candidate's availability.</summary>
    /// <param name="pointRemainder">Three original point offsets.</param>
    /// <param name="nativeLocal">The same admitted native local coefficients.</param>
    /// <param name="projectionCenter">Nine fixed parent-linear centers.</param>
    /// <param name="projectionRemainder">Nine complete parent-linear offsets.</param>
    /// <param name="centeredDifference">Three completed constant-point, constant-projection defects.</param>
    /// <param name="localDifference">The full original local defect E, including translation.</param>
    /// <param name="completed">The preceding complete centered candidate, retained if any new lane is unavailable.</param>
    /// <param name="token">Cancels optional arithmetic and atomic publication.</param>
    [SuppressMessage("Sonar", "S107", Justification =
        "The optional algebra retains the existing centered proof's complete point, coefficient, translation and publication spans.")]
    private void RefineNativeProjectedRemainder(ReadOnlySpan<Bound> pointRemainder, ReadOnlySpan<Bound> nativeLocal,
        ReadOnlySpan<Bound> projectionCenter, ReadOnlySpan<Bound> projectionRemainder,
        ReadOnlySpan<Bound> centeredDifference, ReadOnlySpan<Bound> localDifference, Span<Bound> completed,
        CancellationToken token)
    {
        Span<Bound> projectedRemainder = stackalloc Bound[3];
        if (!TryNativeProjectedRemainder(pointRemainder, nativeLocal, projectionCenter, projectedRemainder,
                token))
        {
            return;
        }

        Span<Bound> refined = stackalloc Bound[3];
        for (var axis = 0; axis < 3; axis++)
        {
            var candidate = centeredDifference[axis] + projectedRemainder[axis];
            for (var row = 0; row < 3; row++)
            {
                candidate += localDifference[row] * projectionRemainder[row * 3 + axis];
            }

            if (!Finite(candidate))
            {
                return;
            }

            var low = Math.Max(completed[axis].Low, candidate.Low);
            var high = Math.Min(completed[axis].High, candidate.High);
            if (low > high)
            {
                return;
            }

            refined[axis] = Bound.FromBounds(low, high);
        }

        token.ThrowIfCancellationRequested();
        refined.CopyTo(completed);
    }

    /// <summary>Splits three or nine finite independent coefficients into fixed constants and outward remainders.</summary>
    /// <param name="values">The original point or linear-projection intervals.</param>
    /// <param name="centers">Separate scratch receiving finite binary64 constants.</param>
    /// <param name="remainders">Separate scratch enclosing each original value minus its chosen constant.</param>
    /// <param name="allExact">Whether every successfully split interval had bit-identical endpoints.</param>
    /// <returns>Whether all private coefficients completed finitely.</returns>
    /// <remarks>
    ///     The chosen center need not equal an exact source value. Bit-identical endpoints retain an exact zero
    ///     remainder; halving before addition avoids overflowing a finite midpoint.
    /// </remarks>
    private static bool TryCenterNativeCoefficients(ReadOnlySpan<Bound> values, Span<Bound> centers,
        Span<Bound> remainders, out bool allExact)
    {
        allExact = true;
        for (var lane = 0; lane < values.Length; lane++)
        {
            var value = values[lane];
            if (!Finite(value))
            {
                return false;
            }

            var exact = BitConverter.DoubleToInt64Bits(value.Low) == BitConverter.DoubleToInt64Bits(value.High);
            allExact &= exact;
            var center = Bound.Exact(exact ? value.Low : value.Low * .5 + value.High * .5);
            var remainder = exact ? Bound.Exact(0) : value - center;
            if (!Finite(center) || !Finite(remainder))
            {
                return false;
            }

            centers[lane] = center;
            remainders[lane] = remainder;
        }

        return true;
    }

    /// <summary>Contracts the signed written-minus-native image at fixed point and parent-linear centers.</summary>
    /// <param name="frame">The admitted frame supplying native quaternion and normalization evidence.</param>
    /// <param name="point">Four constant point lanes, including exact homogeneous one.</param>
    /// <param name="nativeLocal">Sixteen actual stored native local coefficient enclosures.</param>
    /// <param name="projection">Nine constant row-major parent-linear coefficients.</param>
    /// <param name="difference">Three private scratch lanes receiving the complete centered defect.</param>
    /// <param name="token">Cancels the existing native projected query.</param>
    /// <returns>Whether all centered images and their signed difference completed finitely.</returns>
    private bool TryCenteredNativeProjection(SceneGranny2FrameBounds frame, ReadOnlySpan<Bound> point,
        ReadOnlySpan<Bound> nativeLocal, ReadOnlySpan<Bound> projection, Span<Bound> difference,
        CancellationToken token)
    {
        Span<Bound> nativePoint = stackalloc Bound[3];
        for (var axis = 0; axis < 3; axis++)
        {
            var value = nativeLocal[12 + axis];
            for (var row = 0; row < 3; row++)
            {
                value += point[row] * nativeLocal[row * 4 + axis];
            }

            if (!Finite(value))
            {
                return false;
            }

            nativePoint[axis] = value;
        }

        Span<Bound> projectedNative = stackalloc Bound[3];
        if (!TryNativeLinearProjection(nativePoint, projection, projectedNative) ||
            !SceneGranny2SsePointImages.TryContractProjected(frame, point[..3], projection, projectedNative, token))
        {
            return false;
        }

        Span<Bound> writtenPoint = stackalloc Bound[4];
        if (!TransformPoint(point, _sourceLocal, writtenPoint) ||
            !TryNativeLinearProjection(writtenPoint, projection, difference))
        {
            return false;
        }

        _writtenPointEvidence?.TryContractProjected(point[..3], projection, difference, token);
        _writtenFactorPointEvidence?.TryContractProjected(point[..3], projection, difference, token);
        for (var axis = 0; axis < 3; axis++)
        {
            difference[axis] -= projectedNative[axis];
            if (!Finite(difference[axis]))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Contracts the point remainder against the original written-minus-native linear coefficients.</summary>
    /// <param name="pointRemainder">Three point offsets whose homogeneous lane is structurally zero.</param>
    /// <param name="nativeLocal">Sixteen admitted native coefficients; translation is excluded by the zero homogeneous lane.</param>
    /// <param name="result">Three private scratch lanes receiving dp*(L-N).</param>
    /// <returns>Whether every complete local remainder is finite.</returns>
    private bool TryNativeLinearRemainder(ReadOnlySpan<Bound> pointRemainder, ReadOnlySpan<Bound> nativeLocal,
        Span<Bound> result)
    {
        for (var axis = 0; axis < 3; axis++)
        {
            var sum = Bound.Exact(0);
            for (var row = 0; row < 3; row++)
            {
                sum += pointRemainder[row] * (_sourceLocal.Components[row * 4 + axis] - nativeLocal[row * 4 + axis]);
            }

            if (!Finite(sum))
            {
                return false;
            }

            result[axis] = sum;
        }

        return true;
    }

    /// <summary>Preserves the shared point offsets through the original local defect and fixed parent projection.</summary>
    /// <param name="pointRemainder">Three point offsets with a structurally zero homogeneous lane.</param>
    /// <param name="nativeLocal">The same sixteen admitted native local coefficients used by the original remainder.</param>
    /// <param name="projection">Nine chosen parent-linear center coefficients; no translation is included.</param>
    /// <param name="result">Three private output lanes, changed only after both complete associations intersect.</param>
    /// <param name="token">Cancels arithmetic and atomic publication.</param>
    /// <returns>Whether the complete projected remainder was enclosed finitely.</returns>
    private bool TryNativeProjectedRemainder(ReadOnlySpan<Bound> pointRemainder, ReadOnlySpan<Bound> nativeLocal,
        ReadOnlySpan<Bound> projection, Span<Bound> result, CancellationToken token)
    {
        Span<Bound> defect = stackalloc Bound[9];
        for (var row = 0; row < 3; row++)
        for (var axis = 0; axis < 3; axis++)
        {
            defect[row * 3 + axis] = _sourceLocal.Components[row * 4 + axis] - nativeLocal[row * 4 + axis];
        }

        return TryEncloseProjectedRemainder(pointRemainder, defect, projection, result, token);
    }

    /// <summary>Intersects both exact-real associations of a three-lane point remainder through two linear maps.</summary>
    /// <param name="point">Three finite point offsets, with no homogeneous translation.</param>
    /// <param name="defect">Nine row-major local-defect coefficients from the original admitted owners.</param>
    /// <param name="projection">Nine finite row-major projection coefficients, normally fixed chosen centers.</param>
    /// <param name="result">Three output lanes, changed atomically only after all intersections complete.</param>
    /// <param name="token">Cancels before arithmetic, each output axis and publication.</param>
    /// <returns>False without publication for nonfinite or disjoint optional enclosures.</returns>
    /// <exception cref="ArgumentException">The point, matrices or output have unsupported shapes.</exception>
    /// <exception cref="OperationCanceledException">Cancellation leaves every output lane unchanged.</exception>
    /// <remarks>
    ///     For every realized u, D and C, (u*D)*C = sum_i u_i*(sum_j D_ij*C_ja).
    ///     Both interval evaluations include all coefficients independently; no covariance, clock relation or
    ///     polynomial truncation is assumed. This fixed-size arithmetic helper supplies no source provenance.
    /// </remarks>
    internal static bool TryEncloseProjectedRemainder(ReadOnlySpan<Bound> point, ReadOnlySpan<Bound> defect,
        ReadOnlySpan<Bound> projection, Span<Bound> result, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (point.Length != 3 || defect.Length != 9 || projection.Length != 9 || result.Length != 3)
        {
            throw new ArgumentException(
                "A projected remainder requires three point/output lanes and nine coefficients per matrix.");
        }

        if (!AllFinite(point) || !AllFinite(defect) || !AllFinite(projection))
        {
            return false;
        }

        Span<Bound> local = stackalloc Bound[3];
        Span<Bound> original = stackalloc Bound[3];
        if (!TryNativeLinearProjection(point, defect, local) ||
            !TryNativeLinearProjection(local, projection, original))
        {
            return false;
        }

        Span<Bound> completed = stackalloc Bound[3];
        for (var axis = 0; axis < 3; axis++)
        {
            token.ThrowIfCancellationRequested();
            var regrouped = Bound.Exact(0);
            for (var row = 0; row < 3; row++)
            {
                var coefficient = Bound.Exact(0);
                for (var lane = 0; lane < 3; lane++)
                {
                    coefficient += defect[row * 3 + lane] * projection[lane * 3 + axis];
                }

                regrouped += point[row] * coefficient;
            }

            if (!Finite(regrouped))
            {
                return false;
            }

            var low = Math.Max(original[axis].Low, regrouped.Low);
            var high = Math.Min(original[axis].High, regrouped.High);
            if (low > high)
            {
                return false;
            }

            completed[axis] = Bound.FromBounds(low, high);
        }

        token.ThrowIfCancellationRequested();
        completed.CopyTo(result);
        return true;
    }

    /// <summary>Rejects nonfinite or unordered fixed-size coefficient domains before optional arithmetic.</summary>
    /// <param name="values">Three point lanes or nine matrix coefficients.</param>
    /// <returns>Whether every supplied interval is finite and ordered.</returns>
    private static bool AllFinite(ReadOnlySpan<Bound> values)
    {
        foreach (var value in values)
        {
            if (!Finite(value))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Maps three private exact-real lanes through a fixed-size parent-linear enclosure.</summary>
    /// <param name="point">At least three spatial lanes; any homogeneous lane is excluded.</param>
    /// <param name="projection">Nine row-major linear coefficients, with no parent translation.</param>
    /// <param name="result">Three separate scratch lanes; partial results are discarded on failure.</param>
    /// <returns>Whether all three projected dots completed finitely.</returns>
    private static bool TryNativeLinearProjection(ReadOnlySpan<Bound> point, ReadOnlySpan<Bound> projection,
        Span<Bound> result)
    {
        for (var axis = 0; axis < 3; axis++)
        {
            var sum = Bound.Exact(0);
            for (var row = 0; row < 3; row++)
            {
                sum += point[row] * projection[row * 3 + axis];
            }

            if (!Finite(sum))
            {
                return false;
            }

            result[axis] = sum;
        }

        return true;
    }

    /// <summary>Rejects nonfinite or unordered optional exact-real coefficient images.</summary>
    /// <param name="value">A candidate interval before optional publication.</param>
    /// <returns>Whether both ordered endpoints are finite.</returns>
    private static bool Finite(Bound value)
    {
        return double.IsFinite(value.Low) && double.IsFinite(value.High) && value.Low <= value.High;
    }

    /// <summary>Intersects only a complete existing point reference, retaining it atomically on any invalid optional lane.</summary>
    /// <param name="original">Four finite original lanes; homogeneous one remains unchanged.</param>
    /// <param name="image">Three separately qualified complete spatial intervals.</param>
    private static void IntersectInitialReference(Span<Bound> original, ReadOnlySpan<Bound> image)
    {
        Span<Bound> completed = stackalloc Bound[3];
        for (var axis = 0; axis < completed.Length; axis++)
        {
            var candidate = image[axis];
            if (!double.IsFinite(candidate.Low) || !double.IsFinite(candidate.High) ||
                candidate.Low > candidate.High)
            {
                return;
            }

            var low = candidate.Low > original[axis].Low ? candidate.Low : original[axis].Low;
            var high = candidate.High < original[axis].High ? candidate.High : original[axis].High;
            if (low > high)
            {
                return;
            }

            completed[axis] = Bound.FromBounds(low, high);
        }

        completed.CopyTo(original);
    }

    /// <summary>Runs every original row charge and optionally contracts only the signed local reference defect.</summary>
    /// <param name="point">Current point intervals after descendant coefficient contractions.</param>
    /// <param name="original">The mandatory unsigned traversal, accumulated in its original row order.</param>
    /// <param name="refined">The independently refined prefix, never used to waive original finite admission.</param>
    /// <param name="pathRoundoff">
    ///     Empty, or the qualified path's three separate execution-loss lanes, updated only for
    ///     qualified locals.
    /// </param>
    /// <param name="diagnostics">Empty, or private running sums and maxima of separately qualified local rounding.</param>
    /// <param name="step">The current ancestor depth for the largest-row diagnostic.</param>
    /// <remarks>
    ///     Executed rounding remains a separate nonnegative sum. Each refined axis first receives all old
    ///     row charges before taking a smaller complete local candidate. Nonfinite signed arithmetic retains those
    ///     old charges. Fixed scalar scratch adds no matrix array or per-point heap allocation.
    /// </remarks>
    private void AccumulateLocal(ReadOnlySpan<Bound> point, Span<double> original, Span<double> refined,
        Span<double> pathRoundoff,
        Span<SceneHierarchyPointAxisAttribution> diagnostics, int step)
    {
        var parentReference = _parent?._destinationReference ?? _output?.IdealSourceTransform;
        for (var axis = 0; axis < 3; axis++)
        {
            var prefix = refined[axis];
            var signed = Bound.Exact(0);
            var initialized = false;
            var rounding = 0d;
            for (var row = 0; row < 4; row++)
            {
                var contribution = _localContributions[row * 4 + axis];
                var magnitude = point[row].Magnitude();
                if (_destinationLocalRoundoff)
                {
                    var defect = LocalReferenceDefect(_sourceLocal, _destinationReference!, parentReference, row, axis);
                    var rowRoundoff = SceneHierarchyArithmetic.Product(magnitude, contribution);
                    rounding = SceneHierarchyArithmetic.Sum(rounding, rowRoundoff);
                    if (!diagnostics.IsEmpty && rowRoundoff > diagnostics[axis].LargestLocalRoundoff)
                    {
                        diagnostics[axis] = diagnostics[axis] with
                        {
                            LargestLocalRoundoff = rowRoundoff,
                            LargestLocalRoundoffDepth = step
                        };
                    }

                    contribution = SceneHierarchyArithmetic.Sum(defect.Magnitude(), contribution);
                    if (!magnitude.Equals(0d) && !defect.Magnitude().Equals(0d))
                    {
                        var term = point[row] * defect;
                        signed = initialized ? signed + term : term;
                        initialized = true;
                    }
                }

                var loss = SceneHierarchyArithmetic.Product(magnitude, contribution);
                original[axis] = SceneHierarchyArithmetic.Sum(original[axis], loss);
                refined[axis] = SceneHierarchyArithmetic.Sum(refined[axis], loss);
            }

            if (_destinationLocalRoundoff && !pathRoundoff.IsEmpty)
            {
                pathRoundoff[axis] = SceneHierarchyArithmetic.Sum(pathRoundoff[axis], rounding);
            }

            if (_destinationLocalRoundoff && !diagnostics.IsEmpty)
            {
                diagnostics[axis] = diagnostics[axis] with
                {
                    DescendantRoundoff = SceneHierarchyArithmetic.Sum(diagnostics[axis].DescendantRoundoff, rounding)
                };
            }

            if (!_destinationLocalRoundoff || !double.IsFinite(signed.Low) || !double.IsFinite(signed.High))
            {
                continue;
            }

            var candidate =
                SceneHierarchyArithmetic.Sum(prefix, SceneHierarchyArithmetic.Sum(signed.Magnitude(), rounding));
            if (double.IsFinite(candidate))
            {
                refined[axis] = Math.Min(refined[axis], candidate);
            }
        }
    }

    /// <summary>Telescopes a qualified destination path against the original query reference without subtracting error bounds.</summary>
    /// <param name="point">Exact-real descendant-contracted point intervals at this cut, or after the final root local.</param>
    /// <param name="matrix">Completed actual cut world, ideal output at the full root, or null for an untransformed full root.</param>
    /// <param name="initialReference">The unchanged initial point times its exact authoritative reference owner.</param>
    /// <param name="roundoff">
    ///     Every strict-descendant execution loss; at the full root, all local losses and the separate
    ///     output-root loss.
    /// </param>
    /// <param name="best">Existing complete minima; an unsupported direct candidate leaves them untouched.</param>
    /// <param name="bestSteps">Winning cut depths, with minus one denoting the completed full-root path.</param>
    /// <param name="step">The current cut depth or minus one for the full root.</param>
    /// <param name="prefixDiagnostics">Empty, or completed descendant-local rounding descriptions.</param>
    /// <param name="bestDiagnostics">Empty, or private winner descriptions updated only with the corresponding cut minimum.</param>
    /// <remarks>
    ///     For actual worlds D and qualified local errors E, q0*D0 = qcut*Dcut + sum(qi*Ei).
    ///     Thus intermediate authoritative references cancel algebraically; only completed value intervals are
    ///     subtracted. The cut is evaluated before charging its own node, whose losses already belong to Dcut.
    ///     Caller-owned original admission and full traversal remain mandatory. Work and stack storage are constant
    ///     per existing node visit, and failed optional transforms or nonfinite differences discard only this candidate.
    /// </remarks>
    [SuppressMessage("Sonar", "S107", Justification =
        "Explicit fixed-size proof and diagnostic spans preserve separate ownership; diagnostic terms never replace arithmetic state.")]
    private static void RefineDestinationPath(ReadOnlySpan<Bound> point, SceneAffineMatrixEnvelope? matrix,
        ReadOnlySpan<Bound> initialReference, ReadOnlySpan<double> roundoff, Span<double> best, Span<int> bestSteps,
        int step,
        ReadOnlySpan<SceneHierarchyPointAxisAttribution> prefixDiagnostics,
        Span<SceneHierarchyPointAxisAttribution> bestDiagnostics)
    {
        Span<Bound> image = stackalloc Bound[4];
        if (matrix is null)
        {
            point.CopyTo(image);
        }
        else if (!TransformPoint(point, matrix, image))
        {
            return;
        }

        for (var axis = 0; axis < 3; axis++)
        {
            var difference = image[axis] - initialReference[axis];
            if (!double.IsFinite(difference.Low) || !double.IsFinite(difference.High))
            {
                continue;
            }

            var tail = difference.Magnitude();
            var candidate = SceneHierarchyArithmetic.Sum(tail, roundoff[axis]);
            if (!double.IsFinite(candidate) || candidate >= best[axis])
            {
                continue;
            }

            best[axis] = candidate;
            bestSteps[axis] = step;
            if (!bestDiagnostics.IsEmpty)
            {
                bestDiagnostics[axis] = Describe(prefixDiagnostics[axis],
                    step < 0
                        ? SceneHierarchyPointBoundKind.DestinationRoot
                        : SceneHierarchyPointBoundKind.DestinationPath,
                    step, roundoff[axis], tail, difference);
            }
        }
    }

    /// <summary>Independently caps the complete remaining hierarchy tail without altering its accumulated prefix.</summary>
    /// <param name="point">The interval point after contraction through strict descendants of this node.</param>
    /// <param name="prefix">Only the already charged strict-descendant local contributions.</param>
    /// <param name="best">Three private minima of complete cut candidates; nonfinite candidates leave them unchanged.</param>
    /// <param name="bestSteps">The traversal step that produced each minimum, for diagnostics only.</param>
    /// <param name="step">The current traversal step, zero at the queried node.</param>
    /// <param name="prefixDiagnostics">Empty, or the existing prefix's qualified local-rounding descriptions.</param>
    /// <param name="bestDiagnostics">Empty, or private descriptions for the same complete cut minima.</param>
    /// <param name="signedPrefix">Empty, or native strict-descendant defects summed in the same final axes as the signed cut.</param>
    /// <param name="prefixRoundoff">
    ///     Empty, or only those descendants' unchanged independent source and destination world
    ///     losses.
    /// </param>
    /// <param name="predecessor">
    ///     Optional value-capture context for the immediately preceding native edge; never used by proof
    ///     arithmetic.
    /// </param>
    /// <remarks>
    ///     The current node's complete matrix comparison already includes its local, ancestor and output-root
    ///     losses. Each cut is evaluated before its local charge, and is published only if the original traversal succeeds.
    ///     The original signed cut charges the complete unsigned descendant prefix. A separately qualified native
    ///     prefix may instead add its signed defects to the signed cut before taking a magnitude, with every
    ///     descendant world loss still charged separately. No relationship between interval operands is inferred.
    ///     A strictly smaller finite candidate replaces the minimum; all original candidates remain available.
    ///     The descriptive component tail is summed separately from zero; its different addition order never changes
    ///     the original bound's row-by-row accumulation onto the prefix.
    /// </remarks>
    [SuppressMessage("Sonar", "S107", Justification =
        "Optional fixed-size signed proof spans accompany the unchanged unsigned proof and attribution without retained storage.")]
    private void RefineCompletedCut(ReadOnlySpan<Bound> point, ReadOnlySpan<double> prefix, Span<double> best,
        Span<int> bestSteps, int step, ReadOnlySpan<SceneHierarchyPointAxisAttribution> prefixDiagnostics,
        Span<SceneHierarchyPointAxisAttribution> bestDiagnostics, ReadOnlySpan<Bound> signedPrefix = default,
        ReadOnlySpan<double> prefixRoundoff = default, NativePredecessorCapture predecessor = default)
    {
        if (_completedMatrixComparison is not { } comparison)
        {
            return;
        }

        for (var axis = 0; axis < 3; axis++)
        {
            var candidate = prefix[axis];
            var diagnosticPrefix = prefix[axis];
            var tail = 0d;
            var kind = SceneHierarchyPointBoundKind.ComponentCut;
            Bound? signedDifference = null;
            Bound cutDifference = default;
            for (var row = 0; row < 4; row++)
            {
                var loss = SceneHierarchyArithmetic.Product(point[row].Magnitude(), comparison[row * 4 + axis]);
                candidate = SceneHierarchyArithmetic.Sum(candidate, loss);
                if (!bestDiagnostics.IsEmpty)
                {
                    tail = SceneHierarchyArithmetic.Sum(tail, loss);
                }
            }

            if (_completedDestinationRuntime is { } runtime)
            {
                var signedTail = SignedCut(point, runtime, comparison, axis, out var difference);
                if (!bestDiagnostics.IsEmpty)
                {
                    cutDifference = difference;
                }

                var signedCandidate = SceneHierarchyArithmetic.Sum(prefix[axis], signedTail);
                if (!bestDiagnostics.IsEmpty && signedCandidate < candidate)
                {
                    kind = SceneHierarchyPointBoundKind.SignedCut;
                    tail = signedTail;
                    signedDifference = difference;
                }

                candidate = Math.Min(candidate, signedCandidate);
                if (!signedPrefix.IsEmpty && Finite(signedPrefix[axis]) &&
                    double.IsFinite(candidate) && double.IsFinite(signedTail))
                {
                    var combined = signedPrefix[axis] + difference;
                    var combinedCandidate = SceneHierarchyArithmetic.Sum(prefixRoundoff[axis], combined.Magnitude());
                    if (Finite(combined) && double.IsFinite(combinedCandidate) && combinedCandidate < candidate)
                    {
                        candidate = combinedCandidate;
                        kind = SceneHierarchyPointBoundKind.NativeSignedPrefixCut;
                        diagnosticPrefix = prefixRoundoff[axis];
                        tail = combined.Magnitude();
                        signedDifference = combined;
                    }
                }
            }

            if (!double.IsFinite(candidate) || candidate >= best[axis])
            {
                continue;
            }

            best[axis] = candidate;
            bestSteps[axis] = step;
            if (!bestDiagnostics.IsEmpty)
            {
                var selected = Describe(prefixDiagnostics[axis], kind, step, diagnosticPrefix, tail, signedDifference);
                if (_completedDestinationRuntime is { } completedRuntime &&
                    kind is SceneHierarchyPointBoundKind.SignedCut
                        or SceneHierarchyPointBoundKind.NativeSignedPrefixCut)
                {
                    selected = selected with
                    {
                        CutOperands = CaptureSignedCutOperands(point, completedRuntime, comparison, axis, cutDifference,
                            kind == SceneHierarchyPointBoundKind.NativeSignedPrefixCut
                                ? signedPrefix[axis]
                                : Bound.Exact(0),
                            kind == SceneHierarchyPointBoundKind.NativeSignedPrefixCut ? predecessor : default)
                    };
                }

                bestDiagnostics[axis] = selected;
            }
        }
    }

    /// <summary>Copies a winner and its existing prefix description without performing proof arithmetic.</summary>
    /// <param name="accumulated">Qualified local-rounding sums and maxima at this cut.</param>
    /// <param name="kind">The selected complete candidate.</param>
    /// <param name="step">Its cut depth or minus one.</param>
    /// <param name="prefix">Its already evaluated prefix.</param>
    /// <param name="tail">Its tail magnitude.</param>
    /// <param name="difference">The finite signed tail interval when the selected candidate retained one.</param>
    /// <returns>A fixed-size value describing only this candidate.</returns>
    private static SceneHierarchyPointAxisAttribution Describe(SceneHierarchyPointAxisAttribution accumulated,
        SceneHierarchyPointBoundKind kind, int step, double prefix, double tail, Bound? difference = null)
    {
        return accumulated with
        {
            Kind = kind,
            CutDepth = step,
            Prefix = prefix,
            Tail = tail,
            HasSignedDifference = difference.HasValue,
            SignedDifferenceLow = difference?.Low ?? 0,
            SignedDifferenceHigh = difference?.High ?? 0,
            CutOperands = default
        };
    }

    /// <summary>Copies only a strictly winning signed cut's existing operands without performing proof arithmetic.</summary>
    /// <param name="point">The same four descendant coefficients supplied to the completed cut.</param>
    /// <param name="runtime">The cut's admitted actual destination-world owner.</param>
    /// <param name="comparison">Its original sixteen symmetric component bounds.</param>
    /// <param name="axis">The winning comparison-space column.</param>
    /// <param name="signedCut">The already evaluated signed ancestor dot before prefix combination.</param>
    /// <param name="signedPrefix">The already evaluated native signed prefix, or exact zero for an ordinary signed cut.</param>
    /// <param name="predecessor">The same traversal's preceding edge, copied only if exact owner checks still hold.</param>
    /// <returns>Fixed value fields with no owner references, heap allocation or additional charged proof work.</returns>
    private SceneHierarchyPointCutOperands CaptureSignedCutOperands(ReadOnlySpan<Bound> point,
        SceneAffineMatrixEnvelope runtime, ReadOnlySpan<double> comparison, int axis, Bound signedCut,
        Bound signedPrefix,
        NativePredecessorCapture predecessor)
    {
        return new SceneHierarchyPointCutOperands
        {
            Available = true,
            NativePredecessor = predecessor.Capture(this, axis),
            SignedPrefix = signedPrefix,
            SignedCut = signedCut,
            Row0 = new SceneHierarchyPointCutRow(point[0], runtime.Components[axis],
                _destinationReference!.Components[axis], comparison[axis]),
            Row1 = new SceneHierarchyPointCutRow(point[1], runtime.Components[4 + axis],
                _destinationReference.Components[4 + axis],
                comparison[4 + axis]),
            Row2 = new SceneHierarchyPointCutRow(point[2], runtime.Components[8 + axis],
                _destinationReference.Components[8 + axis],
                comparison[8 + axis]),
            Row3 = new SceneHierarchyPointCutRow(point[3], runtime.Components[12 + axis],
                _destinationReference.Components[12 + axis],
                comparison[12 + axis])
        };
    }

    /// <summary>Contracts complete signed component deviations before taking their final magnitude.</summary>
    /// <param name="point">Point intervals after all strict-descendant local contractions.</param>
    /// <param name="runtime">The completed immutable actual world image qualified during attachment.</param>
    /// <param name="comparison">The independently certified symmetric component bounds.</param>
    /// <param name="axis">Comparison-space output column.</param>
    /// <param name="signedDifference">Receives the finite completed dot interval, or default when the cut is unsupported.</param>
    /// <returns>A complete finite tail bound, or infinity preserving every preexisting candidate.</returns>
    private double SignedCut(ReadOnlySpan<Bound> point, SceneAffineMatrixEnvelope runtime,
        ReadOnlySpan<double> comparison, int axis, out Bound signedDifference)
    {
        signedDifference = default;
        var sum = Bound.Exact(0);
        var initialized = false;
        for (var row = 0; row < 4; row++)
        {
            var lane = row * 4 + axis;
            if (!TrySignedDifference(runtime.Components[lane], _destinationReference!.Components[lane],
                    comparison[lane], out var difference))
            {
                return double.PositiveInfinity;
            }

            if (point[row].Magnitude().Equals(0d) || difference.Magnitude().Equals(0d))
            {
                continue;
            }

            var term = point[row] * difference;
            sum = initialized ? sum + term : term;
            initialized = true;
        }

        if (!double.IsFinite(sum.Low) || !double.IsFinite(sum.High))
        {
            return double.PositiveInfinity;
        }

        signedDifference = sum;
        return sum.Magnitude();
    }

    /// <summary>Intersects independently proved image and symmetric deviations without inventing a value on disagreement.</summary>
    /// <param name="runtime">Complete actual destination component image.</param>
    /// <param name="reference">Its unchanged reference interval.</param>
    /// <param name="error">Admitted nonnegative finite component bound.</param>
    /// <param name="difference">Receives their signed common deviation interval only when nonempty and finite.</param>
    /// <returns>Whether the optional signed component has a valid intersection.</returns>
    private static bool TrySignedDifference(Bound runtime, Bound reference, double error, out Bound difference)
    {
        difference = default;
        var image = runtime - reference;
        if (!double.IsFinite(image.Low) || !double.IsFinite(image.High))
        {
            return false;
        }

        var low = Math.Max(image.Low, -error);
        var high = Math.Min(image.High, error);
        if (low > high)
        {
            return false;
        }

        difference = Bound.FromBounds(low, high);
        return true;
    }

    /// <summary>Contracts one affine matrix as exact-real interval algebra, retaining signs until after each complete dot.</summary>
    /// <param name="point">Four finite coefficient intervals, with homogeneous one.</param>
    /// <param name="matrix">Immutable local coefficients or exact inverse-bind matrix.</param>
    /// <param name="result">Four separate scratch lanes; a failed query must discard their partial contents.</param>
    /// <returns>Whether all transformed intervals are finite; no runtime rounding allowance or store is introduced.</returns>
    internal static bool TransformPoint(ReadOnlySpan<Bound> point, SceneAffineMatrixEnvelope matrix, Span<Bound> result)
    {
        for (var axis = 0; axis < 3; axis++)
        {
            var sum = Bound.Exact(0);
            var initialized = false;
            for (var row = 0; row < 4; row++)
            {
                var coefficient = matrix.Components[row * 4 + axis];
                if (point[row].Magnitude().Equals(0d) || coefficient.Magnitude().Equals(0d))
                {
                    continue;
                }

                var term = point[row] * coefficient;
                sum = initialized ? sum + term : term;
                initialized = true;
            }

            if (!double.IsFinite(sum.Low) || !double.IsFinite(sum.High))
            {
                return false;
            }

            result[axis] = sum;
        }

        result[3] = point[3];
        return true;
    }

    /// <summary>Publishes a complete finite optional result without exposing partial or canceled scratch.</summary>
    /// <param name="result">Three completed private accumulation lanes.</param>
    /// <param name="refined">Three complete prefixes whose signed local candidates preserve all executed rounding.</param>
    /// <param name="best">Independent complete cut minima, or positive infinity when no finite cut is available.</param>
    /// <param name="bestSteps">The traversal step behind each cut minimum.</param>
    /// <param name="errors">The caller's original fallback lanes.</param>
    /// <param name="cutDepths">Empty, or three lanes receiving the winning cut step, or minus one for the full traversal.</param>
    /// <param name="prefixDiagnostics">Empty, or complete traversal descriptions of separately qualified local rounding.</param>
    /// <param name="bestDiagnostics">Empty, or the private description behind each complete cut minimum.</param>
    /// <param name="diagnostics">
    ///     Empty, or caller-owned lanes published only after original finite admission and cancellation
    ///     checks.
    /// </param>
    /// <param name="token">Cancellation checked immediately before copying.</param>
    /// <returns>Whether every lane is finite and publication completed.</returns>
    /// <exception cref="OperationCanceledException">Cancellation is requested before publication.</exception>
    [SuppressMessage("Sonar", "S107", Justification =
        "The fixed-size proof, fallback and diagnostic spans remain explicit until their shared atomic publication gate.")]
    private static bool Publish(ReadOnlySpan<double> result, ReadOnlySpan<double> refined, ReadOnlySpan<double> best,
        ReadOnlySpan<int> bestSteps,
        Span<double> errors, Span<int> cutDepths, ReadOnlySpan<SceneHierarchyPointAxisAttribution> prefixDiagnostics,
        ReadOnlySpan<SceneHierarchyPointAxisAttribution> bestDiagnostics,
        Span<SceneHierarchyPointAxisAttribution> diagnostics,
        CancellationToken token)
    {
        foreach (var error in result)
        {
            if (!double.IsFinite(error))
            {
                return false;
            }
        }

        token.ThrowIfCancellationRequested();
        for (var axis = 0; axis < 3; axis++)
        {
            var full = Math.Min(result[axis], refined[axis]);
            errors[axis] = Math.Min(full, best[axis]);
            if (!cutDepths.IsEmpty)
            {
                cutDepths[axis] = best[axis] < full ? bestSteps[axis] : -1;
            }

            if (!diagnostics.IsEmpty)
            {
                var fullKind = refined[axis] < result[axis]
                    ? SceneHierarchyPointBoundKind.SignedLocalTraversal
                    : SceneHierarchyPointBoundKind.OriginalTraversal;
                diagnostics[axis] = best[axis] < full
                    ? bestDiagnostics[axis]
                    : Describe(prefixDiagnostics[axis],
                        fullKind, -1, full, 0);
            }
        }

        return true;
    }

    /// <summary>Borrows only the previous visit's fixed scratch until the next cut copies a winning diagnostic.</summary>
    private readonly ref struct NativePredecessorCapture
    {
        /// <summary>Bounds all borrowed lanes to the caller's existing fixed stack scratch.</summary>
        public NativePredecessorCapture(ReadOnlySpan<Bound> point, ReadOnlySpan<Bound> native,
            ReadOnlySpan<Bound> signedPrefix)
        {
            Point = point;
            Native = native;
            SignedPrefix = signedPrefix;
        }

        public SceneSourcePoseEnclosure? Pose { get; init; }
        public int Node { get; init; }
        public int ParentNode { get; init; }
        public int Depth { get; init; }
        public SceneHierarchyPointComparison? Parent { get; init; }
        public SceneHierarchyOutputTransform? Output { get; init; }
        public SceneGranny2FrameBounds? Frame { get; init; }
        public SceneAffineMatrixEnvelope? Written { get; init; }
        public SceneAffineMatrixEnvelope? Runtime { get; init; }
        public SceneAffineMatrixEnvelope? Reference { get; init; }
        public ReadOnlySpan<Bound> Point { get; }
        public ReadOnlySpan<Bound> Native { get; }
        public ReadOnlySpan<Bound> SignedPrefix { get; }
        public bool HasWrittenPointEvidence { get; init; }
        public bool HasWrittenFactorEvidence { get; init; }

        /// <summary>Copies predecessor diagnostic values only when their shapes and exact proof owners match the selected cut.</summary>
        /// <param name="cut">The current parent cut whose output, source-world and completed destination owners must match.</param>
        /// <param name="axis">The selected output axis, from zero through two.</param>
        /// <returns>A value-only diagnostic, or its unavailable default when the required shape or owner checks fail.</returns>
        /// <remarks>
        ///     Copies fixed borrowed scratch before it is reused; the result retains no spans, mutable buffers or proof
        ///     owners.
        /// </remarks>
        public SceneHierarchyPointNativePredecessor Capture(SceneHierarchyPointComparison cut, int axis)
        {
            if (Pose is not { } pose || Frame is null || Written is null || Runtime is null || Reference is null ||
                Point.Length != 4 || Native.Length != 16 || SignedPrefix.Length != 3 ||
                !ReferenceEquals(Parent, cut) || !ReferenceEquals(Output, cut._output) ||
                pose.GetParentIndex(Node) != ParentNode || !ReferenceEquals(Frame, pose.NativeFrames[Node]) ||
                !ReferenceEquals(cut._sourceDocumentWorld, pose.WorldMatrices[ParentNode]) ||
                !ReferenceEquals(Runtime, cut._completedDestinationRuntime) ||
                !ReferenceEquals(Reference, cut._destinationReference))
            {
                return default;
            }

            return new SceneHierarchyPointNativePredecessor
            {
                Available = true, Node = Node, ParentNode = ParentNode, Depth = Depth,
                AnimationIndex = pose.AnimationIndex ?? -1, StartSeconds = pose.StartSeconds,
                StopSeconds = pose.StopSeconds,
                HasOutputTransform = Output is not null, FramePrecision = Frame.Precision,
                FrameComponents = Frame.Components,
                FrameRotationSigns = Frame.RotationSigns,
                HasNormalizedRotationEvidence = Frame.NormalizedRotationEvidence is not null,
                HasWrittenPointEvidence = HasWrittenPointEvidence, HasWrittenFactorEvidence = HasWrittenFactorEvidence,
                SignedPrefixBefore = SignedPrefix[axis],
                Row0 = Row(0, axis), Row1 = Row(1, axis), Row2 = Row(2, axis), Row3 = Row(3, axis)
            };
        }

        /// <summary>Copies one original point/local/native row and the selected parent output-column bounds.</summary>
        /// <param name="row">The homogeneous matrix row, from zero through three.</param>
        /// <param name="axis">The selected output column, from zero through two.</param>
        /// <returns>A value-only row without retaining its borrowed buffers or proof owners.</returns>
        /// <remarks>Called only after Capture has checked the required buffer shapes and exact owner identities.</remarks>
        private SceneHierarchyPointNativePredecessorRow Row(int row, int axis)
        {
            return new SceneHierarchyPointNativePredecessorRow(Point[row],
                Written!.Components[row * 4], Written.Components[row * 4 + 1], Written.Components[row * 4 + 2],
                Written.Components[row * 4 + 3],
                Native[row * 4], Native[row * 4 + 1], Native[row * 4 + 2], Native[row * 4 + 3],
                Runtime!.Components[row * 4 + axis], Reference!.Components[row * 4 + axis]);
        }
    }
}
