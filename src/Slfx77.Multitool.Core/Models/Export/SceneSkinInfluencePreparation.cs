// SPDX-License-Identifier: 0BSD

using Bound = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;
using Scalar = Slfx77.Multitool.Core.Models.Export.SceneScalarTaylorNode;
using Arithmetic = Slfx77.Multitool.Core.Models.Export.SceneSkinPositionArithmetic;

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Prepares unchanged position-independent skin arithmetic once for reusable ordered influences.</summary>
/// <remarks>
///     Work and owned input storage are O(influences). All slots are validated and copied, including zero
///     weights; matrix accumulation retains slot order, full-count admission and every flushing allowance.
///     Normal reduction rounding counts only proven nonzero written weights. Optional refinement failure
///     preserves the original matrix and linear-map evidence.
/// </remarks>
internal static class SceneSkinInfluencePreparation
{
    /// <summary>Copies a complete influence vector and prepares its original and optional weighted matrices.</summary>
    /// <param name="palette">Immutable palette for one exact hierarchy phase and output context.</param>
    /// <param name="jointIndices">Ordered identities, including duplicates and zero-weight slots.</param>
    /// <param name="sourceWeights">Finite source weights, without an assumed sum or sign.</param>
    /// <param name="destinationWeights">Finite written weights in the same unchanged slots.</param>
    /// <param name="token">Cancellation before copying, per influence and before publication.</param>
    /// <returns>An immutable owner that may be reused for positions and boxes in this palette phase.</returns>
    /// <exception cref="ArgumentNullException">The palette is null.</exception>
    /// <exception cref="ArgumentException">Lengths, palette identities or finite weights are invalid.</exception>
    /// <exception cref="NotSupportedException">The count or original matrix arithmetic exceeds its supported finite domain.</exception>
    /// <exception cref="OperationCanceledException">Cancellation is requested before publication.</exception>
    /// <remarks>Input spans are borrowed only during this call and must not be concurrently mutated.</remarks>
    internal static SceneSkinPositionInfluences Prepare(SceneSkinPositionPalette palette,
        ReadOnlySpan<int> jointIndices, ReadOnlySpan<float> sourceWeights, ReadOnlySpan<float> destinationWeights,
        CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(palette);
        token.ThrowIfCancellationRequested();
        if (jointIndices.Length is < 1 or > SceneSkinPositionCertificate.MaximumInfluences)
        {
            throw new NotSupportedException("Skin position certification requires one to 65,536 ordered influences.");
        }

        if (sourceWeights.Length != jointIndices.Length || destinationWeights.Length != jointIndices.Length)
        {
            throw new ArgumentException("Source and destination weights must match every joint slot.",
                nameof(jointIndices));
        }

        var indices = jointIndices.ToArray();
        var source = sourceWeights.ToArray();
        var destination = destinationWeights.ToArray();
        Validate(palette, indices, source, destination, token);
        palette.SealMotionImages();

        var matrix = new Scalar[12];
        Span<Scalar> sourceMap = stackalloc Scalar[9];
        Span<double> matrixMagnitudes = stackalloc double[12];
        sourceMap.Clear();
        matrixMagnitudes.Clear();
        var activeCount = 0;
        for (var slot = 0; slot < indices.Length; slot++)
        {
            token.ThrowIfCancellationRequested();
            var sourceWeight = source[slot];
            var destinationWeight = destination[slot];
            if (!destinationWeight.Equals(0f))
            {
                activeCount++;
            }

            var joint = palette.Joint(indices[slot]);
            var delta = Arithmetic.WeightChange(sourceWeight, destinationWeight);
            var weight = new Scalar(Bound.Exact(sourceWeight), default, default, delta);
            for (var row = 0; row < 4; row++)
            for (var axis = 0; axis < 3; axis++)
            {
                var lane = row * 3 + axis;
                var term = Arithmetic.MultiplyStoredFloat(joint.Destination[row * 4 + axis], weight);
                matrix[lane] = matrix[lane].Add(term);
                matrixMagnitudes[lane] = Arithmetic.Sum(matrixMagnitudes[lane], Arithmetic.Magnitude(term));
                if (row < 3 && !sourceWeight.Equals(0f))
                {
                    // Both actual operands are Float32, so their binary64 product is exact. Source normal
                    // preparation stores only the ordered binary64 sum, not a Float32 blended matrix.
                    var originalTerm = joint.Source[row * 4 + axis].Multiply(Scalar.Constant(sourceWeight));
                    sourceMap[lane] = sourceMap[lane].Add(originalTerm)
                        .Round(Arithmetic.DoubleRoundoff, double.Epsilon);
                }
            }
        }

        for (var lane = 0; lane < matrix.Length; lane++)
        {
            matrix[lane] =
                Arithmetic.FinishSparseFloatSum(matrix[lane], matrixMagnitudes[lane], indices.Length, activeCount);
        }

        var linearMap = LinearMap(sourceMap, matrix, palette.Output, token);
        var refinement = RefinementMatrix(palette, indices, source, destination, token);
        var destinationRuntime = DestinationRuntimeLinearMap(palette, indices, destination, token);
        token.ThrowIfCancellationRequested();
        return new SceneSkinPositionInfluences(palette, indices, source, destination, matrix, refinement, linearMap,
            destinationRuntime);
    }

    /// <summary>Encloses the completed destination weighted linear map directly from its actual stored palette inputs.</summary>
    /// <param name="palette">The validated phase owner, whose destination images already contain hierarchy, binds and output.</param>
    /// <param name="indices">Every copied joint slot, including duplicate identities and zero contributions.</param>
    /// <param name="weights">Actual copied written weights, without normalization or source-weight substitution.</param>
    /// <param name="token">Cancels each slot and completed publication.</param>
    /// <returns>An immutable completed-input hull, or null if this optional arithmetic cannot be admitted.</returns>
    /// <remarks>
    ///     Each stored-palette image is authoritative for this destination phase: prior hierarchy and
    ///     inverse-bind rounding is already inside it. Products and reduction retain the existing binary32,
    ///     fused-subset and FTZ/DAZ allowances. The resulting hull includes their error, so subsequent normal
    ///     transport must not add that matrix error again. This does not replace any source-relative position
    ///     or map evidence. O(slots) work and constant temporary/retained storage; no source box is consulted.
    /// </remarks>
    private static SceneAffineMatrixEnvelope? DestinationRuntimeLinearMap(SceneSkinPositionPalette palette,
        ReadOnlySpan<int> indices, ReadOnlySpan<float> weights, CancellationToken token)
    {
        var original = DestinationRuntimeLinearMap(palette, indices, weights, false, token);
        if (original is null)
        {
            return null;
        }

        // Finish the original arithmetic before using independently qualified, narrower input images.
        // Every slot participates in both passes, including duplicate identities and zero weights.
        if (indices.Length == 0 || palette.MotionDestinationRuntime(indices[0]) is null)
        {
            return original;
        }

        var refined = DestinationRuntimeLinearMap(palette, indices, weights, true, token);
        if (refined is null)
        {
            return original;
        }

        var components = new Bound[16];
        for (var lane = 0; lane < components.Length; lane++)
        {
            token.ThrowIfCancellationRequested();
            var low = Math.Max(original.Components[lane].Low, refined.Components[lane].Low);
            var high = Math.Min(original.Components[lane].High, refined.Components[lane].High);
            if (low > high)
            {
                return original;
            }

            components[lane] = Bound.FromBounds(low, high);
        }

        return new SceneAffineMatrixEnvelope(components);
    }

    /// <summary>Executes the unchanged weighted-map arithmetic on original or completed motion images.</summary>
    /// <param name="palette">Exact palette owner whose original proof precedes optional contraction.</param>
    /// <param name="indices">All ordered joint slots.</param>
    /// <param name="weights">Actual written weights.</param>
    /// <param name="useMotion">Selects only independently qualified images attached to this owner.</param>
    /// <param name="token">Cancels each slot and publication.</param>
    /// <returns>The complete runtime map, or null for unavailable images or unsupported arithmetic.</returns>
    private static SceneAffineMatrixEnvelope? DestinationRuntimeLinearMap(SceneSkinPositionPalette palette,
        ReadOnlySpan<int> indices, ReadOnlySpan<float> weights, bool useMotion, CancellationToken token)
    {
        var matrix = new Scalar[16];
        Span<double> magnitudes = stackalloc double[9];
        magnitudes.Clear();
        var activeCount = 0;
        try
        {
            for (var slot = 0; slot < indices.Length; slot++)
            {
                token.ThrowIfCancellationRequested();
                var image = useMotion
                    ? palette.MotionDestinationRuntime(indices[slot])
                    : palette.Joint(indices[slot]).DestinationRuntime;
                if (image is null)
                {
                    return null;
                }

                var weight = Scalar.Constant(weights[slot]);
                if (!weights[slot].Equals(0f))
                {
                    activeCount++;
                }

                for (var row = 0; row < 3; row++)
                {
                    for (var axis = 0; axis < 3; axis++)
                    {
                        var lane = row * 4 + axis;
                        var operand = new Scalar(image.Components[lane], default, default, 0);
                        var term = Arithmetic.MultiplyStoredFloat(operand, weight);
                        matrix[lane] = matrix[lane].Add(term);
                        magnitudes[row * 3 + axis] =
                            Arithmetic.Sum(magnitudes[row * 3 + axis], Arithmetic.Magnitude(term));
                    }
                }
            }

            for (var row = 0; row < 3; row++)
            {
                for (var axis = 0; axis < 3; axis++)
                {
                    var lane = row * 4 + axis;
                    matrix[lane] = Arithmetic.FinishSparseFloatSum(matrix[lane], magnitudes[row * 3 + axis],
                        indices.Length, activeCount);
                }
            }

            matrix[15] = Scalar.Constant(1);
            token.ThrowIfCancellationRequested();
            return SceneHierarchyArithmetic.RuntimeEnvelope(matrix);
        }
        catch (NotSupportedException)
        {
            token.ThrowIfCancellationRequested();
            return null;
        }
    }

    /// <summary>Validates every copied identity and weight before any zero slot may be skipped by optional work.</summary>
    /// <param name="palette">Exact retained joint palette.</param>
    /// <param name="jointIndices">Copied ordered identities.</param>
    /// <param name="sourceWeights">Copied source weights.</param>
    /// <param name="destinationWeights">Copied written weights.</param>
    /// <param name="token">Cancellation once per slot.</param>
    /// <exception cref="ArgumentException">A palette index or finite weight is invalid.</exception>
    /// <exception cref="OperationCanceledException">Cancellation is requested during validation.</exception>
    private static void Validate(SceneSkinPositionPalette palette, ReadOnlySpan<int> jointIndices,
        ReadOnlySpan<float> sourceWeights, ReadOnlySpan<float> destinationWeights, CancellationToken token)
    {
        for (var slot = 0; slot < jointIndices.Length; slot++)
        {
            token.ThrowIfCancellationRequested();
            if ((uint)jointIndices[slot] >= palette.JointCount)
            {
                throw new ArgumentException("A skin joint slot is outside the prepared palette.", nameof(jointIndices));
            }

            if (!float.IsFinite(sourceWeights[slot]))
            {
                throw new ArgumentException("A source skin weight is nonfinite.", nameof(sourceWeights));
            }

            if (!float.IsFinite(destinationWeights[slot]))
            {
                throw new ArgumentException("A written skin weight is nonfinite.", nameof(destinationWeights));
            }
        }
    }

    /// <summary>Prepares the optional arithmetic-only matrix without replacing original reference or admission evidence.</summary>
    /// <param name="palette">Validated original palette, including optional per-joint bind evidence.</param>
    /// <param name="indices">Validated ordered identities, including duplicates.</param>
    /// <param name="sourceWeights">Validated source weights used to identify unchanged zero slots.</param>
    /// <param name="writtenWeights">Actual written weights used for arithmetic.</param>
    /// <param name="token">Cancellation per influence and before return.</param>
    /// <returns>Twelve completed lanes, or null if any active joint or optional arithmetic is unsupported.</returns>
    /// <exception cref="OperationCanceledException">Cancellation is requested before completion.</exception>
    private static Scalar[]? RefinementMatrix(SceneSkinPositionPalette palette, ReadOnlySpan<int> indices,
        ReadOnlySpan<float> sourceWeights, ReadOnlySpan<float> writtenWeights, CancellationToken token)
    {
        var matrix = new Scalar[12];
        Span<double> magnitudes = stackalloc double[12];
        Span<Scalar> runtimePalette = stackalloc Scalar[16];
        magnitudes.Clear();
        var activeCount = 0;
        try
        {
            for (var slot = 0; slot < indices.Length; slot++)
            {
                token.ThrowIfCancellationRequested();
                if (sourceWeights[slot].Equals(0f) && writtenWeights[slot].Equals(0f))
                {
                    continue;
                }

                if (!writtenWeights[slot].Equals(0f))
                {
                    activeCount++;
                }

                var joint = palette.Joint(indices[slot]);
                if (joint.BindError is null)
                {
                    return null;
                }

                RuntimeOperands(joint.DestinationRuntime, runtimePalette);
                var weight = Scalar.Constant(writtenWeights[slot]);
                for (var row = 0; row < 4; row++)
                for (var axis = 0; axis < 3; axis++)
                {
                    var lane = row * 3 + axis;
                    var term = Arithmetic.MultiplyStoredFloat(runtimePalette[row * 4 + axis], weight);
                    matrix[lane] = matrix[lane].Add(term);
                    magnitudes[lane] = Arithmetic.Sum(magnitudes[lane], Arithmetic.Magnitude(term));
                }
            }

            for (var lane = 0; lane < matrix.Length; lane++)
            {
                matrix[lane] =
                    Arithmetic.FinishSparseFloatSum(matrix[lane], magnitudes[lane], indices.Length, activeCount);
            }

            token.ThrowIfCancellationRequested();
            return matrix;
        }
        catch (NotSupportedException)
        {
            return null;
        }
    }

    /// <summary>Uses the full actual palette domain as the reference for an arithmetic-only pass.</summary>
    /// <param name="image">Independently qualified actual stored palette image after the original finite admission.</param>
    /// <param name="runtime">Sixteen reused stack lanes receiving actual envelopes with zero carried error.</param>
    /// <remarks>
    ///     Inherited and palette error remain separately charged. This image preserves actual operand
    ///     asymmetry rather than rebuilding a symmetric reference/error box. It is never published as a
    ///     replacement for the original exact-real comparison reference.
    /// </remarks>
    internal static void RuntimeOperands(SceneAffineMatrixEnvelope image, Span<Scalar> runtime)
    {
        for (var lane = 0; lane < image.Components.Count; lane++)
        {
            runtime[lane] = new Scalar(image.Components[lane], default, default, 0);
        }
    }

    /// <summary>
    ///     Publishes separate source/destination weighted linear-map errors without moving source direction arithmetic
    ///     across output conversion.
    /// </summary>
    /// <param name="source">Nine ordered binary64 source sums, before output conversion.</param>
    /// <param name="destination">Twelve completed binary32 destination matrix sums.</param>
    /// <param name="output">Optional exact ideal linear conversion.</param>
    /// <param name="token">Cancellation before publication.</param>
    /// <returns>Immutable map evidence with exact affine structural constants and no direction claim.</returns>
    private static SceneSkinLinearMapEvidence LinearMap(ReadOnlySpan<Scalar> source, ReadOnlySpan<Scalar> destination,
        SceneHierarchyOutputTransform? output, CancellationToken token)
    {
        var document = new Bound[16];
        var reference = new Bound[16];
        var documentErrors = new double[16];
        var sourceErrors = new double[16];
        var destinationErrors = new double[16];
        document[15] = reference[15] = Bound.Exact(1);
        for (var row = 0; row < 3; row++)
        for (var axis = 0; axis < 3; axis++)
        {
            token.ThrowIfCancellationRequested();
            var original = source[row * 3 + axis];
            original.RequireFinite();
            var index = row * 4 + axis;
            document[index] = original.Value;
            documentErrors[index] = original.Error;
            if (output is not null)
            {
                original = Scalar.Constant(0);
                for (var lane = 0; lane < 3; lane++)
                {
                    original = original.Add(source[row * 3 + lane].Multiply(
                        new Scalar(output.IdealSourceTransform.Components[lane * 4 + axis], default, default, 0)));
                }
            }

            original.RequireFinite();
            reference[index] = original.Value;
            sourceErrors[index] = original.Error;
            destinationErrors[index] = destination[row * 3 + axis].Error;
        }

        var documentReference = new SceneAffineMatrixEnvelope(document);
        if (output is not null)
        {
            // Use the hierarchy's exact construction order for the same mathematical comparison map. This
            // retains interval provenance for downstream direction validation; source runtime errors above
            // still belong to its original ordered binary64 accumulation, before ideal output conversion.
            var comparison = SceneHierarchyArithmetic.ExactProduct(SceneHierarchyArithmetic.Nodes(documentReference),
                SceneHierarchyArithmetic.Nodes(output.IdealSourceTransform));
            for (var row = 0; row < 3; row++)
            {
                for (var axis = 0; axis < 3; axis++)
                {
                    reference[row * 4 + axis] = comparison[row * 4 + axis].Value;
                }
            }
        }

        return new SceneSkinLinearMapEvidence(documentReference, documentErrors,
            new SceneAffineMatrixEnvelope(reference), sourceErrors, destinationErrors);
    }
}
