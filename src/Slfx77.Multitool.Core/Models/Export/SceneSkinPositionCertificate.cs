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
    /// <summary>Maximum prepared palette domain; owned scalar arrays, runtime images and bind records remain below 256 MiB.</summary>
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
        Span<double> sourceArithmetic = stackalloc double[16];
        Span<double> destinationArithmetic = stackalloc double[16];
        for (var joint = 0; joint < result.Length; joint++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var evidence = joints[joint] ?? throw new ArgumentException("A joint certificate is null.", nameof(joints));
            SceneHierarchyPositionCertificate.RequireMatchingOutput(evidence, output);
            var bindRuntime = SceneAffineMatrixEnvelope.FromMatrix(inverseBinds[joint]);
            var bind = SceneHierarchyArithmetic.Nodes(bindRuntime);
            var source = SceneHierarchyArithmetic.FloatProduct(bind,
                SceneHierarchyArithmetic.Nodes(evidence.SourceDocumentWorld, evidence.SourceDocumentArithmeticErrors),
                bindRuntime, evidence.SourceDocumentRuntimeWorld, out var sourceRuntime);
            var destination = SceneHierarchyArithmetic.FloatProduct(bind,
                SceneHierarchyArithmetic.Nodes(evidence.ReferenceWorld, evidence.DestinationErrors),
                bindRuntime, evidence.DestinationRuntimeWorld, out var destinationRuntime);
            SceneSkinBindError.TryCreate(bindRuntime, evidence, sourceArithmetic, destinationArithmetic, out var bindError);
            var comparison = SceneSkinPaletteComparison.TryEnclose(bindRuntime, evidence, output,
                sourceArithmetic, destinationArithmetic);
            result[joint] = new SceneSkinPositionJoint(source, destination, sourceRuntime, destinationRuntime, bindError, comparison);
        }
        cancellationToken.ThrowIfCancellationRequested();
        return new SceneSkinPositionPalette(result, output);
    }

    /// <summary>Prepares an immutable complete influence vector for reuse across positions in the same palette phase.</summary>
    /// <param name="palette">Exact phase and output context retained by the prepared owner.</param>
    /// <param name="jointIndices">Ordered identities, including duplicates and zero-weight slots.</param>
    /// <param name="sourceWeights">Finite original weights, without normalization.</param>
    /// <param name="destinationWeights">Finite actual written weights in matching order.</param>
    /// <param name="cancellationToken">Cancels validation, preparation and publication.</param>
    /// <returns>Owned input copies and position-independent matrix evidence.</returns>
    /// <remarks>Preparation takes O(influences) work and storage, bounded by MaximumInfluences.</remarks>
    public static SceneSkinPositionInfluences PrepareInfluences(SceneSkinPositionPalette palette,
        ReadOnlySpan<int> jointIndices, ReadOnlySpan<float> sourceWeights, ReadOnlySpan<float> destinationWeights,
        CancellationToken cancellationToken = default) =>
        SceneSkinInfluencePreparation.Prepare(palette, jointIndices, sourceWeights, destinationWeights, cancellationToken);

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

    /// <summary>Certifies one stored position using retained ordered influences and their exact palette phase.</summary>
    /// <param name="influences">Immutable influence and matrix evidence.</param>
    /// <param name="position">The same finite stored point on both sides.</param>
    /// <param name="cancellationToken">Cancels point-dependent arithmetic and publication.</param>
    /// <returns>Complete displacement, weight conversion and shared linear-map evidence.</returns>
    public static SceneSkinPositionError Enclose(SceneSkinPositionInfluences influences, Vector3 position,
        CancellationToken cancellationToken = default) => EncloseBox(influences, position, position, cancellationToken);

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
    /// <remarks>Work and owned input storage are O(influences). Use PrepareInfluences to amortize preparation across
    /// multiple positions. Input spans must not be concurrently mutated during preparation.</remarks>
    public static SceneSkinPositionError EncloseBox(SceneSkinPositionPalette palette, ReadOnlySpan<int> jointIndices,
        ReadOnlySpan<float> sourceWeights, ReadOnlySpan<float> destinationWeights, Vector3 minimum, Vector3 maximum,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(palette);
        cancellationToken.ThrowIfCancellationRequested();
        RequireBox(minimum, maximum);
        return EncloseBox(PrepareInfluences(palette, jointIndices, sourceWeights, destinationWeights,
            cancellationToken), minimum, maximum, cancellationToken);
    }

    /// <summary>Certifies every stored position in a closed box using a prepared complete influence vector.</summary>
    /// <param name="influences">Immutable input copies and matrix evidence for one exact palette phase.</param>
    /// <param name="minimum">Inclusive finite coordinate minima.</param>
    /// <param name="maximum">Inclusive finite coordinate maxima.</param>
    /// <param name="cancellationToken">Cancels before work, during all slots and before publication.</param>
    /// <returns>A whole-box certificate retaining all point-dependent finite admission and arithmetic.</returns>
    /// <remarks>Point work is O(influences) with fixed temporary scalar storage; no prepared matrix is recomputed.</remarks>
    public static SceneSkinPositionError EncloseBox(SceneSkinPositionInfluences influences,
        Vector3 minimum, Vector3 maximum, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(influences);
        cancellationToken.ThrowIfCancellationRequested();
        RequireBox(minimum, maximum);
        var palette = influences.Palette;
        var jointIndices = influences.JointIndices;
        var sourceWeights = influences.SourceWeights;
        var destinationWeights = influences.DestinationWeights;
        Span<Scalar> point = stackalloc Scalar[4];
        for (var axis = 0; axis < 3; axis++) point[axis] = new Scalar(Scalar.Enclose(minimum[axis], maximum[axis]), default, default, 0);
        point[3] = Scalar.Constant(1);
        Span<Scalar> source = stackalloc Scalar[3];
        Span<Scalar> destination = stackalloc Scalar[3];
        Span<double> pointMagnitudes = stackalloc double[3];
        Span<double> weightErrors = stackalloc double[3];
        source.Clear(); destination.Clear();
        pointMagnitudes.Clear(); weightErrors.Clear();
        var activeCount = 0;
        for (var slot = 0; slot < jointIndices.Length; slot++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var index = jointIndices[slot];
            var sourceWeight = sourceWeights[slot];
            var destinationWeight = destinationWeights[slot];
            if (!destinationWeight.Equals(0f)) activeCount++;
            var joint = palette.Joint(index);
            var delta = Arithmetic.WeightChange(sourceWeight, destinationWeight);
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
        }
        for (var axis = 0; axis < 3; axis++)
        {
            source[axis] = source[axis].StoreFloat32();
            Arithmetic.RequireFloat(source[axis]);
            destination[axis] = Arithmetic.FinishSparseFloatSum(destination[axis], pointMagnitudes[axis], jointIndices.Length, activeCount);
        }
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
            var grouped = Arithmetic.DestinationDot(point, influences.Matrix, axis, 3);
            references[axis] = destination[axis].Value;
            sourceErrors[axis] = original.Error;
            destinationErrors[axis] = Math.Max(destination[axis].Error, grouped.Error);
        }
        cancellationToken.ThrowIfCancellationRequested();
        var comparison = SceneSkinPositionRefinement.Refine(influences,
            point, weightErrors, sourceErrors, destinationErrors, cancellationToken);
        return new SceneSkinPositionError(new SceneHierarchyPositionError(references, sourceErrors, destinationErrors, comparison),
            weightErrors.ToArray(), influences.LinearMap);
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
