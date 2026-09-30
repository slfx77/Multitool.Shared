// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Bound = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;
using Scalar = Slfx77.Multitool.Core.Models.Export.SceneScalarTaylorNode;
using Arithmetic = Slfx77.Multitool.Core.Models.Export.SceneSkinPositionArithmetic;

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Certifies all-influence linear skin positions using completed joint hierarchy evidence and exact stored binds.</summary>
/// <remarks>
/// Source palettes execute inverseBind * jointWorld in binary32; source points use the maintained pose evaluator's
/// ordered binary64 dot products, weighted accumulation and final Float32 store. Only then is the ideal linear output
/// conversion applied. Destination palettes and linear skin arithmetic are binary32 round-to-nearest, admitting
/// arbitrary association, fused subsets and optional FTZ/DAZ, with both weighted-point and weighted-matrix grouping.
/// Every source/written weight and duplicate slot participates without renormalization or an extra mesh transform.
/// These are explicit arithmetic premises, not qualification of an arbitrary engine or shader. Morphs, directions,
/// constraints, dual-quaternion skinning, vertex decoding and changed joint indices/inverse binds are not covered.
/// </remarks>
public static class SceneSkinPositionCertificate
{
    /// <summary>Maximum prepared palette domain; owned scalar arrays and bind records remain below 192 MiB.</summary>
    /// <remarks>Immutable borrowed hierarchy evidence is accounted separately from these palette allocations.</remarks>
    public const int MaximumJoints = 65_536;
    /// <summary>Maximum ordered influence slots in one request; no slots within that domain are pruned.</summary>
    public const int MaximumInfluences = 65_536;

    /// <summary>Prepares palette arithmetic once for a skin and a common rest or animation phase.</summary>
    /// <param name="joints">Joint-indexed evidence for the same source/destination parameter window.</param>
    /// <param name="inverseBinds">Exact finite affine Float32 matrices used by both executions, in unchanged joint order.</param>
    /// <param name="output">The original hierarchy output context, restricted to a linear transform.</param>
    /// <param name="cancellationToken">Cancels validation and each joint; partial palettes are never published.</param>
    /// <returns>An immutable owner reusable by all position/weight requests in this phase.</returns>
    /// <exception cref="ArgumentException">Cardinality, bind shape, a joint or output context is invalid.</exception>
    /// <exception cref="NotSupportedException">Counts, translated output or finite palette arithmetic are unproved.</exception>
    public static SceneSkinPositionPalette Prepare(IReadOnlyList<SceneHierarchyNodeError> joints,
        IReadOnlyList<Matrix4x4> inverseBinds, SceneHierarchyOutputTransform? output = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(joints);
        ArgumentNullException.ThrowIfNull(inverseBinds);
        cancellationToken.ThrowIfCancellationRequested();
        if (joints.Count is < 1 or > MaximumJoints) throw new NotSupportedException("Skin palette certification requires one to 65,536 joints.");
        if (joints.Count != inverseBinds.Count) throw new ArgumentException("Every joint requires one exact inverse bind.", nameof(inverseBinds));
        if (output is not null)
            for (var axis = 12; axis < 15; axis++)
                if (output.IdealSourceTransform.Components[axis].Magnitude() != 0 ||
                    output.ActualDestinationRoot.Components[axis].Magnitude() != 0 || output.MaximumRootComponentErrors[axis] != 0)
                    throw new NotSupportedException("Skinned output conversion requires a linear root; translated roots need explicit homogeneous-weight evidence.");
        var result = new SceneSkinPositionJoint[joints.Count];
        for (var joint = 0; joint < result.Length; joint++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var evidence = joints[joint] ?? throw new ArgumentException("A joint certificate is null.", nameof(joints));
            SceneHierarchyPositionCertificate.RequireMatchingOutput(evidence, output);
            var bindRuntime = SceneAffineMatrixEnvelope.FromMatrix(inverseBinds[joint]);
            var bind = SceneHierarchyArithmetic.Nodes(bindRuntime);
            var source = SceneHierarchyArithmetic.FloatProduct(bind,
                SceneHierarchyArithmetic.Nodes(evidence.SourceDocumentWorld, evidence.SourceDocumentArithmeticErrors),
                bindRuntime, evidence.SourceDocumentRuntimeWorld, out _);
            var destination = SceneHierarchyArithmetic.FloatProduct(bind,
                SceneHierarchyArithmetic.Nodes(evidence.ReferenceWorld, evidence.DestinationErrors),
                bindRuntime, evidence.DestinationRuntimeWorld, out _);
            SceneSkinBindError.TryCreate(bindRuntime, evidence, out var bindError);
            result[joint] = new SceneSkinPositionJoint(source, destination, bindError);
        }
        cancellationToken.ThrowIfCancellationRequested();
        return new SceneSkinPositionPalette(result, output);
    }

    /// <summary>Certifies one exact Float32 position and its complete source/written influence vector.</summary>
    /// <param name="palette">Prepared joint arithmetic for this phase.</param><param name="jointIndices">Exact shared slot identities.</param>
    /// <param name="sourceWeights">Finite original weights, including negative values and nonunit sums.</param>
    /// <param name="destinationWeights">Finite actual written weights in the same unchanged slots.</param>
    /// <param name="position">The same finite stored point on both sides.</param><param name="cancellationToken">Cancellation per influence.</param>
    /// <returns>Complete displacement and separately inspectable weight conversion bounds.</returns>
    public static SceneSkinPositionError Enclose(SceneSkinPositionPalette palette, ReadOnlySpan<int> jointIndices,
        ReadOnlySpan<float> sourceWeights, ReadOnlySpan<float> destinationWeights, Vector3 position,
        CancellationToken cancellationToken = default) => EncloseBox(palette, jointIndices, sourceWeights,
            destinationWeights, position, position, cancellationToken);

    /// <summary>Certifies every actual stored point in a closed local box under one complete influence vector.</summary>
    /// <param name="palette">Prepared immutable palette, including its validated output context.</param>
    /// <param name="jointIndices">Every source and destination slot, retaining duplicates and zero-weight identities.</param>
    /// <param name="sourceWeights">Exact finite source weights, without an assumed sum or sign.</param>
    /// <param name="destinationWeights">Exact finite written weights; their changes are explicitly bounded.</param>
    /// <param name="minimum">Inclusive finite coordinate minima.</param><param name="maximum">Inclusive finite coordinate maxima.</param>
    /// <param name="cancellationToken">Cancels before work, during all slots and before publication.</param>
    /// <returns>A whole-box, whole-phase certificate with no additional mesh-world application.</returns>
    /// <exception cref="ArgumentException">Lengths, joint identities, finite weights or box ordering are invalid.</exception>
    /// <exception cref="NotSupportedException">The influence budget or arithmetic finite range cannot be certified.</exception>
    /// <remarks>Work is O(influences); temporary scalar storage is fixed size. Input spans are borrowed only during
    /// this call and must not be concurrently mutated. No per-influence matrix arrays are created.</remarks>
    public static SceneSkinPositionError EncloseBox(SceneSkinPositionPalette palette, ReadOnlySpan<int> jointIndices,
        ReadOnlySpan<float> sourceWeights, ReadOnlySpan<float> destinationWeights, Vector3 minimum, Vector3 maximum,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(palette);
        cancellationToken.ThrowIfCancellationRequested();
        if (jointIndices.Length is < 1 or > MaximumInfluences) throw new NotSupportedException("Skin position certification requires one to 65,536 ordered influences.");
        if (sourceWeights.Length != jointIndices.Length || destinationWeights.Length != jointIndices.Length)
            throw new ArgumentException("Source and destination weights must match every joint slot.", nameof(jointIndices));
        RequireBox(minimum, maximum);
        Span<Scalar> point = stackalloc Scalar[4];
        for (var axis = 0; axis < 3; axis++) point[axis] = new Scalar(Scalar.Enclose(minimum[axis], maximum[axis]), default, default, 0);
        point[3] = Scalar.Constant(1);
        Span<Scalar> source = stackalloc Scalar[3];
        Span<Scalar> destination = stackalloc Scalar[3];
        Span<Scalar> matrix = stackalloc Scalar[12];
        Span<Scalar> sourceMap = stackalloc Scalar[9];
        Span<double> pointMagnitudes = stackalloc double[3];
        Span<double> matrixMagnitudes = stackalloc double[12];
        Span<double> weightErrors = stackalloc double[3];
        source.Clear(); destination.Clear(); matrix.Clear(); sourceMap.Clear();
        pointMagnitudes.Clear(); matrixMagnitudes.Clear(); weightErrors.Clear();
        for (var slot = 0; slot < jointIndices.Length; slot++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var index = jointIndices[slot];
            if ((uint)index >= palette.JointCount) throw new ArgumentException("A skin joint slot is outside the prepared palette.", nameof(jointIndices));
            var sourceWeight = sourceWeights[slot];
            var destinationWeight = destinationWeights[slot];
            if (!float.IsFinite(sourceWeight)) throw new ArgumentException("A source skin weight is nonfinite.", nameof(sourceWeights));
            if (!float.IsFinite(destinationWeight)) throw new ArgumentException("A written skin weight is nonfinite.", nameof(destinationWeights));
            var joint = palette.Joint(index);
            var delta = sourceWeight.Equals(destinationWeight) ? 0 :
                (Bound.Exact(destinationWeight) - Bound.Exact(sourceWeight)).Magnitude();
            var weight = new Scalar(Bound.Exact(sourceWeight), default, default, delta);
            for (var axis = 0; axis < 3; axis++)
            {
                if (!sourceWeight.Equals(0f))
                {
                    var value = Arithmetic.SourceDot(point, joint.Source, axis).Multiply(Scalar.Constant(sourceWeight))
                        .Round(Arithmetic.DoubleRoundoff, double.Epsilon);
                    source[axis] = source[axis].Add(value).Round(Arithmetic.DoubleRoundoff, double.Epsilon);
                }
                var target = Arithmetic.DestinationDot(point, joint.Destination, axis);
                weightErrors[axis] = Arithmetic.Sum(weightErrors[axis], Arithmetic.Product(delta, Arithmetic.Magnitude(target)));
                var term = Arithmetic.MultiplyFloat(target, weight);
                destination[axis] = destination[axis].Add(term);
                pointMagnitudes[axis] = Arithmetic.Sum(pointMagnitudes[axis], Arithmetic.Magnitude(term));
            }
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
                        sourceMap[lane] = sourceMap[lane].Add(originalTerm).Round(Arithmetic.DoubleRoundoff, double.Epsilon);
                    }
                }
        }
        for (var axis = 0; axis < 3; axis++)
        {
            source[axis] = source[axis].StoreFloat32();
            Arithmetic.RequireFloat(source[axis]);
            destination[axis] = Arithmetic.FinishFloatSum(destination[axis], pointMagnitudes[axis], jointIndices.Length);
        }
        for (var lane = 0; lane < matrix.Length; lane++)
            matrix[lane] = Arithmetic.FinishFloatSum(matrix[lane], matrixMagnitudes[lane], jointIndices.Length);
        var references = new Bound[3];
        var sourceErrors = new double[3];
        var destinationErrors = new double[3];
        for (var axis = 0; axis < 3; axis++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var original = source[axis];
            if (palette.Output is { } output)
            {
                original = Scalar.Constant(0);
                for (var lane = 0; lane < 3; lane++)
                    original = original.Add(source[lane].Multiply(new Scalar(output.IdealSourceTransform.Components[lane * 4 + axis], default, default, 0)));
            }
            original.RequireFinite();
            var grouped = Arithmetic.DestinationDot(point, matrix, axis, 3);
            references[axis] = destination[axis].Value;
            sourceErrors[axis] = original.Error;
            destinationErrors[axis] = Math.Max(destination[axis].Error, grouped.Error);
        }
        cancellationToken.ThrowIfCancellationRequested();
        var linearMap = LinearMap(sourceMap, matrix, palette.Output, cancellationToken);
        SceneSkinPositionRefinement.Refine(palette, jointIndices, sourceWeights, destinationWeights,
            point, weightErrors, sourceErrors, destinationErrors, cancellationToken);
        return new SceneSkinPositionError(new SceneHierarchyPositionError(references, sourceErrors, destinationErrors),
            weightErrors.ToArray(), linearMap);
    }

    /// <summary>Publishes separate source/destination weighted linear-map errors without moving source direction arithmetic across output conversion.</summary>
    /// <param name="source">Nine ordered binary64 source sums, before output conversion.</param>
    /// <param name="destination">Twelve completed binary32 destination matrix sums.</param>
    /// <param name="output">Optional exact ideal linear conversion.</param><param name="token">Cancellation before publication.</param>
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
                        original = original.Add(source[row * 3 + lane].Multiply(
                            new Scalar(output.IdealSourceTransform.Components[lane * 4 + axis], default, default, 0)));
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
                for (var axis = 0; axis < 3; axis++) reference[row * 4 + axis] = comparison[row * 4 + axis].Value;
            }
        }
        return new SceneSkinLinearMapEvidence(documentReference, documentErrors,
            new SceneAffineMatrixEnvelope(reference), sourceErrors, destinationErrors);
    }

    /// <summary>Rejects nonfinite and reversed closed boxes without changing the stored input domain.</summary>
    private static void RequireBox(Vector3 minimum, Vector3 maximum)
    {
        for (var axis = 0; axis < 3; axis++)
        {
            if (!float.IsFinite(minimum[axis])) throw new ArgumentOutOfRangeException(nameof(minimum));
            if (!float.IsFinite(maximum[axis])) throw new ArgumentOutOfRangeException(nameof(maximum));
            if (minimum[axis] > maximum[axis]) throw new ArgumentException("Skin position box axes must not be reversed.", nameof(maximum));
        }
    }
}
