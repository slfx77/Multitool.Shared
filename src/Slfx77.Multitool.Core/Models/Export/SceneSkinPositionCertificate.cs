// SPDX-License-Identifier: 0BSD

using System.Diagnostics.CodeAnalysis;
using System.Numerics;
using Bound = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;
using Scalar = Slfx77.Multitool.Core.Models.Export.SceneScalarTaylorNode;
using Arithmetic = Slfx77.Multitool.Core.Models.Export.SceneSkinPositionArithmetic;

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Certifies all-influence linear skin positions using completed joint hierarchy evidence and exact stored binds.</summary>
/// <remarks>
///     Source palettes execute inverseBind * jointWorld in binary32; source points use the maintained pose evaluator's
///     ordered binary64 dot products, weighted accumulation and final Float32 store. Only then is the ideal linear output
///     conversion applied. Destination palettes and linear skin arithmetic are binary32 round-to-nearest, admitting
///     arbitrary association, fused subsets and optional FTZ/DAZ, with both weighted-point and weighted-matrix grouping.
///     Every source/written weight and duplicate slot participates without renormalization or an extra mesh transform.
///     These are explicit arithmetic premises, not qualification of an arbitrary engine or shader. Morphs, directions,
///     constraints, dual-quaternion skinning, vertex decoding and changed joint indices/inverse binds are not covered.
///     PrepareStoredPalettes instead accepts an authoritative stored source palette; it does not reconstruct that
///     palette with ordinary multiplication. Its point and destination arithmetic retain the same stated profile.
///     EncloseGranny2Stored explicitly replaces the generic source point schedule with the qualified four-byte
///     Granny 2 kernel for one exact stored pose, retaining the ordinary destination profile.
///     PrepareSourcePalettes and EncloseGranny2Ranges additionally retain already enclosed native source ranges;
///     their complete source domain and source/destination clock correspondence remain caller premises.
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
        if (joints.Count is < 1 or > MaximumJoints)
        {
            throw new NotSupportedException("Skin palette certification requires one to 65,536 joints.");
        }

        if (joints.Count != inverseBinds.Count)
        {
            throw new ArgumentException("Every joint requires one exact inverse bind.", nameof(inverseBinds));
        }

        if (output is not null)
        {
            for (var axis = 12; axis < 15; axis++)
            {
                if (output.IdealSourceTransform.Components[axis].Magnitude() != 0 ||
                    output.ActualDestinationRoot.Components[axis].Magnitude() != 0 ||
                    output.MaximumRootComponentErrors[axis] != 0)
                {
                    throw new NotSupportedException(
                        "Skinned output conversion requires a linear root; translated roots need explicit homogeneous-weight evidence.");
                }
            }
        }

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
            SceneSkinBindError.TryCreate(bindRuntime, evidence, sourceArithmetic, destinationArithmetic,
                out var bindError);
            var comparison = SceneSkinPaletteComparison.TryEnclose(bindRuntime, evidence, output,
                sourceArithmetic, destinationArithmetic);
            result[joint] = new SceneSkinPositionJoint(source, destination, sourceRuntime, destinationRuntime,
                bindError, comparison);
        }

        cancellationToken.ThrowIfCancellationRequested();
        return new SceneSkinPositionPalette(result, output);
    }

    /// <summary>
    ///     Prepares the ordinary destination witness before optionally retaining qualified native source-reference point
    ///     images.
    /// </summary>
    /// <param name="sourcePalette">Original typed native source palette, whose source pose and skin remain unchanged.</param>
    /// <param name="sourceIndices">Four original ordered source joint slots, including duplicates and zero-weight slots.</param>
    /// <param name="joints">The corresponding four ordinary destination hierarchy entries in the same slot order.</param>
    /// <param name="inverseBinds">Their unchanged actual stored destination inverse binds.</param>
    /// <param name="output">The identical linear output owner used by both palettes.</param>
    /// <param name="cancellationToken">Cancels generic preparation, all-slot qualification and publication.</param>
    /// <returns>The admitted generic palette, or an immutable variant sharing all its original arrays and runtime owners.</returns>
    /// <exception cref="ArgumentNullException">A required owner or list is null.</exception>
    /// <exception cref="ArgumentException">The original generic preparation has invalid inputs.</exception>
    /// <exception cref="NotSupportedException">The original generic preparation cannot establish finite evidence.</exception>
    /// <exception cref="OperationCanceledException">No incomplete optional palette is published.</exception>
    /// <remarks>
    ///     Prepare completes unchanged before optional qualification. Additional evidence requires a typed
    ///     original source owner, identical output ownership and all four exact source-world/bind matches, including
    ///     inactive slots. Missing or mismatched optional evidence returns the completed generic palette. Preparation
    ///     does not traverse source ancestors or change any source palette, generic reference, arithmetic or runtime
    ///     array. Per-point source-image visits must be prepaid using Granny2ReferenceImageWork, including cache hits.
    /// </remarks>
    public static SceneSkinPositionPalette PrepareGranny2ReferenceDestination(SceneSkinPositionPalette sourcePalette,
        ReadOnlySpan<int> sourceIndices, IReadOnlyList<SceneHierarchyNodeError> joints,
        IReadOnlyList<Matrix4x4> inverseBinds, SceneHierarchyOutputTransform? output = null,
        CancellationToken cancellationToken = default)
    {
        var prepared = Prepare(joints, inverseBinds, output, cancellationToken);
        ArgumentNullException.ThrowIfNull(sourcePalette);
        if (sourceIndices.Length != 4 || prepared.JointCount != 4 ||
            sourcePalette.SourcePose is not { } pose || sourcePalette.SourceSkin is not { } skinIndex ||
            !ReferenceEquals(sourcePalette.Output, output))
        {
            return prepared;
        }

        var skin = pose.Document.Skins[skinIndex];
        if (skin.BindMode != SceneSkinBindMode.InverseBind)
        {
            return prepared;
        }

        for (var slot = 0; slot < sourceIndices.Length; slot++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var joint = sourceIndices[slot];
            if ((uint)joint >= (uint)sourcePalette.JointCount ||
                prepared.Joint(slot).BindError is not { } bind ||
                !bind.MatchesNativeReference(pose.WorldMatrices[skin.JointNodeIndices[joint]],
                    skin.InverseBindMatrices[joint]))
            {
                return prepared;
            }
        }

        var result = new SceneSkinPositionJoint[4];
        for (var slot = 0; slot < result.Length; slot++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var original = prepared.Joint(slot);
            var evidence = original.BindError!.WithNativeReference(pose, skin.JointNodeIndices[sourceIndices[slot]]);
            result[slot] = original.WithBindError(evidence);
        }

        cancellationToken.ThrowIfCancellationRequested();
        return new SceneSkinPositionPalette(result, output);
    }

    /// <summary>
    ///     Bounds additional native image and local-defect work for a witness using written weights on both generic
    ///     sides.
    /// </summary>
    /// <param name="sourcePalette">The original immutable source palette supplied to PrepareGranny2ReferenceDestination.</param>
    /// <param name="sourceIndices">Four original ordered source joint slots, including duplicates and inactive slots.</param>
    /// <param name="writtenWeights">Four finite weights used as both source and destination weights of the ordinary witness.</param>
    /// <returns>Zero without typed source ownership; otherwise three times the capped source ancestor count per active slot.</returns>
    /// <exception cref="ArgumentNullException">The source palette is null.</exception>
    /// <exception cref="ArgumentException">Slot counts, a source index or any written weight are invalid.</exception>
    /// <remarks>
    ///     The pure estimator counts the selected source node and at most 255 ancestors per nonzero written
    ///     slot. Its factor of three covers this bounded count, the point-image traversal and the paired native
    ///     local-defect traversal, even when
    ///     optional qualification or dispatch later fails. Persistent callers precharge before numerical catches on
    ///     cache hits and misses alike. It performs no native admission. Generic queries with different source weights
    ///     must also charge slots active only on that side. No source depth is cached or computed during preparation.
    /// </remarks>
    public static int Granny2ReferenceImageWork(SceneSkinPositionPalette sourcePalette, ReadOnlySpan<int> sourceIndices,
        ReadOnlySpan<float> writtenWeights)
    {
        ArgumentNullException.ThrowIfNull(sourcePalette);
        if (sourceIndices.Length != 4 || writtenWeights.Length != 4)
        {
            throw new ArgumentException("Native reference image work requires exactly four complete slots.");
        }

        for (var slot = 0; slot < sourceIndices.Length; slot++)
        {
            if ((uint)sourceIndices[slot] >= (uint)sourcePalette.JointCount)
            {
                throw new ArgumentException("Every source slot must address the original palette.",
                    nameof(sourceIndices));
            }

            if (!float.IsFinite(writtenWeights[slot]))
            {
                throw new ArgumentException("Every written weight must be finite.", nameof(writtenWeights));
            }
        }

        if (sourcePalette.SourcePose is not { } pose || sourcePalette.SourceSkin is not { } skinIndex)
        {
            return 0;
        }

        var skin = pose.Document.Skins[skinIndex];
        var visits = 0;
        for (var slot = 0; slot < sourceIndices.Length; slot++)
        {
            if (writtenWeights[slot].Equals(0f))
            {
                continue;
            }

            var node = skin.JointNodeIndices[sourceIndices[slot]];
            for (var depth = 0; depth < SceneGranny2WorldPointImages.MaximumAncestors && node >= 0; depth++)
            {
                visits++;
                node = pose.GetParentIndex(node);
            }
        }

        return 3 * visits;
    }

    /// <summary>Compares an authoritative stored source palette with ordinary destination inverse-bind products.</summary>
    /// <param name="joints">Destination joint hierarchy evidence in unchanged palette order and output context.</param>
    /// <param name="inverseBinds">The exact finite affine inverse binds that the destination will store.</param>
    /// <param name="sourcePalettes">Actual finite affine Float32 source matrices before ideal output conversion.</param>
    /// <param name="output">The hierarchy's optional linear output conversion.</param>
    /// <param name="cancellationToken">Cancels validation, each joint and publication.</param>
    /// <returns>Owned palette evidence reusable by the existing position and direction certificates.</returns>
    /// <exception cref="ArgumentException">Palette cardinality, a matrix, a joint or the output context is invalid.</exception>
    /// <exception cref="NotSupportedException">Counts, translated output or finite destination arithmetic cannot be certified.</exception>
    /// <exception cref="OperationCanceledException">Cancellation occurs before completed evidence is published.</exception>
    /// <remarks>
    ///     The source matrices are authoritative snapshots, not local transforms or recomputed bind products.
    ///     The caller must establish their correspondence to the selected source pose. Only subsequent source point
    ///     arithmetic is charged; matrix construction is already reflected in those stored values. Destination matrices
    ///     execute inverseBind * destinationWorld in the existing binary32 profile, including the output root. Bind-space
    ///     correlation for ordinary source multiplication is deliberately absent. Work and owned space are O(joints),
    ///     bounded by MaximumJoints. No source matrix, weight or destination inverse bind is changed.
    /// </remarks>
    public static SceneSkinPositionPalette PrepareStoredPalettes(IReadOnlyList<SceneHierarchyNodeError> joints,
        IReadOnlyList<Matrix4x4> inverseBinds, IReadOnlyList<Matrix4x4> sourcePalettes,
        SceneHierarchyOutputTransform? output = null, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(joints);
        ArgumentNullException.ThrowIfNull(inverseBinds);
        ArgumentNullException.ThrowIfNull(sourcePalettes);
        cancellationToken.ThrowIfCancellationRequested();
        if (joints.Count is < 1 or > MaximumJoints)
        {
            throw new NotSupportedException("Stored skin palette certification requires one to 65,536 joints.");
        }

        if (joints.Count != inverseBinds.Count || joints.Count != sourcePalettes.Count)
        {
            throw new ArgumentException(
                "Every joint requires one destination inverse bind and one stored source palette matrix.");
        }

        var ranges = new SceneAffineMatrixEnvelope[sourcePalettes.Count];
        for (var index = 0; index < ranges.Length; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            ranges[index] = SceneAffineMatrixEnvelope.FromMatrix(sourcePalettes[index]);
        }

        return PrepareSourcePalettes(joints, inverseBinds, ranges, output, cancellationToken);
    }

    /// <summary>Compares already enclosed source skin matrices with ordinary destination inverse-bind products.</summary>
    /// <param name="joints">Destination hierarchy evidence in unchanged joint order and the same output context.</param>
    /// <param name="inverseBinds">Actual stored destination inverse binds in unchanged palette order.</param>
    /// <param name="sourcePalettes">Complete source runtime palette ranges before ideal output conversion.</param>
    /// <param name="output">The hierarchy's optional linear output conversion.</param>
    /// <param name="cancellationToken">Cancels each validated joint and publication.</param>
    /// <returns>Owned source and destination palette evidence with no invented bind correlation.</returns>
    /// <exception cref="ArgumentNullException">An input list is null.</exception>
    /// <exception cref="ArgumentException">Counts, matrices, null entries or output correspondence are invalid.</exception>
    /// <exception cref="NotSupportedException">Budgets, Float32 ranges or linear output requirements are not met.</exception>
    /// <exception cref="OperationCanceledException">No partial palette is published.</exception>
    /// <remarks>
    ///     Source ranges must enclose the same synchronized parameter domain as destination evidence.
    ///     Their original arithmetic and whole-domain definedness are caller premises; no generic source bind
    ///     multiplication is substituted. Generic point/direction certificates retain their own source policies.
    ///     Use EncloseGranny2Ranges for the qualified four-byte kernel. Work and owned space are O(joints),
    ///     bounded by MaximumJoints. Lists must not be concurrently mutated during preparation.
    /// </remarks>
    public static SceneSkinPositionPalette PrepareSourcePalettes(IReadOnlyList<SceneHierarchyNodeError> joints,
        IReadOnlyList<Matrix4x4> inverseBinds, IReadOnlyList<SceneAffineMatrixEnvelope> sourcePalettes,
        SceneHierarchyOutputTransform? output = null, CancellationToken cancellationToken = default)
    {
        return PrepareSourcePalettesCore(joints, inverseBinds, sourcePalettes, output, null, null, cancellationToken);
    }

    /// <summary>Prepares matching destination evidence while retaining one exact immutable native source pose and skin.</summary>
    /// <param name="joints">Destination hierarchy evidence in the original joint order and output context.</param>
    /// <param name="inverseBinds">Actual stored destination inverse binds in the same order.</param>
    /// <param name="sourcePose">Completed source enclosure whose frames, worlds and palettes remain owned together.</param>
    /// <param name="sourceSkin">Original skin ordinal within that exact source enclosure.</param>
    /// <param name="output">The same ideal source and actual destination output transformation.</param>
    /// <param name="cancellationToken">Cancels validation and preparation before publication.</param>
    /// <returns>Prepared palette evidence with the source ownership needed for optional native point refinement.</returns>
    /// <exception cref="ArgumentNullException">A required input is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The source skin is outside its owner.</exception>
    /// <exception cref="ArgumentException">Joint counts, matrices or output correspondence are invalid.</exception>
    /// <exception cref="NotSupportedException">Existing palette or output admission fails.</exception>
    /// <exception cref="OperationCanceledException">No partial palette is published.</exception>
    public static SceneSkinPositionPalette PrepareSourcePalettes(IReadOnlyList<SceneHierarchyNodeError> joints,
        IReadOnlyList<Matrix4x4> inverseBinds, SceneSourcePoseEnclosure sourcePose, int sourceSkin,
        SceneHierarchyOutputTransform? output = null, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(sourcePose);
        ArgumentOutOfRangeException.ThrowIfNegative(sourceSkin);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(sourceSkin, sourcePose.SkinMatrices.Count);
        return PrepareSourcePalettesCore(joints, inverseBinds, sourcePose.SkinMatrices[sourceSkin], output,
            sourcePose, sourceSkin, cancellationToken);
    }

    /// <summary>Shares unchanged palette arithmetic while optionally retaining its validated source owner.</summary>
    /// <param name="joints">Admitted destination joint evidence.</param>
    /// <param name="inverseBinds">Actual destination binds.</param>
    /// <param name="sourcePalettes">Original source ranges.</param>
    /// <param name="output">Matching linear output context.</param>
    /// <param name="sourcePose">Optional exact source owner supplied only by typed preparation.</param>
    /// <param name="sourceSkin">Its validated original skin ordinal.</param>
    /// <param name="cancellationToken">Cancels preparation.</param>
    /// <returns>The same completed arithmetic with optional immutable source ownership.</returns>
    private static SceneSkinPositionPalette PrepareSourcePalettesCore(IReadOnlyList<SceneHierarchyNodeError> joints,
        IReadOnlyList<Matrix4x4> inverseBinds, IReadOnlyList<SceneAffineMatrixEnvelope> sourcePalettes,
        SceneHierarchyOutputTransform? output, SceneSourcePoseEnclosure? sourcePose, int? sourceSkin,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(joints);
        ArgumentNullException.ThrowIfNull(inverseBinds);
        ArgumentNullException.ThrowIfNull(sourcePalettes);
        cancellationToken.ThrowIfCancellationRequested();
        if (joints.Count is < 1 or > MaximumJoints)
        {
            throw new NotSupportedException("Stored skin palette certification requires one to 65,536 joints.");
        }

        if (joints.Count != inverseBinds.Count || joints.Count != sourcePalettes.Count)
        {
            throw new ArgumentException(
                "Every joint requires one destination inverse bind and one stored source palette matrix.");
        }

        if (output is not null)
        {
            for (var axis = 12; axis < 15; axis++)
            {
                if (!output.IdealSourceTransform.Components[axis].Magnitude().Equals(0d) ||
                    !output.ActualDestinationRoot.Components[axis].Magnitude().Equals(0d) ||
                    !output.MaximumRootComponentErrors[axis].Equals(0d))
                {
                    throw new NotSupportedException(
                        "Skinned output conversion requires a linear root; translated roots need explicit homogeneous-weight evidence.");
                }
            }
        }

        var result = new SceneSkinPositionJoint[joints.Count];
        for (var joint = 0; joint < result.Length; joint++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var evidence = joints[joint] ?? throw new ArgumentException("A joint certificate is null.", nameof(joints));
            SceneHierarchyPositionCertificate.RequireMatchingOutput(evidence, output);
            var sourceRuntime = sourcePalettes[joint] ??
                                throw new ArgumentException("A source palette range is null.", nameof(sourcePalettes));
            var source = SceneHierarchyArithmetic.Nodes(sourceRuntime);
            SceneHierarchyArithmetic.RequireFloatMatrix(source);
            var reference = output is null
                ? source
                : SceneHierarchyArithmetic.ExactProduct(source,
                    SceneHierarchyArithmetic.Nodes(output.IdealSourceTransform));
            var bindRuntime = SceneAffineMatrixEnvelope.FromMatrix(inverseBinds[joint]);
            var bind = SceneHierarchyArithmetic.Nodes(bindRuntime);
            SceneHierarchyArithmetic.FloatProduct(bind,
                SceneHierarchyArithmetic.Nodes(evidence.ReferenceWorld, evidence.DestinationErrors),
                bindRuntime, evidence.DestinationRuntimeWorld, out var destinationRuntime);
            var destination = new Scalar[16];
            for (var lane = 0; lane < destination.Length; lane++)
            {
                var error = (lane & 3) == 3
                    ? 0
                    : (destinationRuntime.Components[lane] - reference[lane].Value).Magnitude();
                destination[lane] = new Scalar(reference[lane].Value, default, default, error);
                destination[lane].RequireFinite();
            }

            result[joint] = new SceneSkinPositionJoint(source, destination, sourceRuntime, destinationRuntime, null);
        }

        cancellationToken.ThrowIfCancellationRequested();
        return new SceneSkinPositionPalette(result, output, sourcePose, sourceSkin);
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
        CancellationToken cancellationToken = default)
    {
        return SceneSkinInfluencePreparation.Prepare(palette, jointIndices, sourceWeights, destinationWeights,
            cancellationToken);
    }

    /// <summary>Compares qualified Granny 2 four-byte skinning at one stored pose with ordinary destination skinning.</summary>
    /// <param name="palette">Prepared palette evidence whose referenced source matrices are exact stored Float32 singletons.</param>
    /// <param name="jointIndices">Four unchanged ordered palette identities, including duplicate and zero-weight slots.</param>
    /// <param name="sourceWeights">Four original weight bytes for the qualified aligned four-weight SSE kernel.</param>
    /// <param name="destinationWeights">Four actual written finite weights in matching slot order.</param>
    /// <param name="position">The unchanged finite stored local position.</param>
    /// <param name="cancellationToken">Cancels validation, arithmetic and publication.</param>
    /// <returns>Position-only evidence relative to the actual source point after the palette's ideal output conversion.</returns>
    /// <exception cref="ArgumentNullException">The palette is null.</exception>
    /// <exception cref="ArgumentException">Slot counts, a palette identity, position or written weight is invalid.</exception>
    /// <exception cref="ArithmeticException">
    ///     A required source operation overflows, including an operation in a zero-weight
    ///     slot.
    /// </exception>
    /// <exception cref="NotSupportedException">
    ///     A referenced source matrix is not an exact Float32 snapshot or destination
    ///     arithmetic is unbounded.
    /// </exception>
    /// <exception cref="OperationCanceledException">Cancellation is requested before publication.</exception>
    /// <remarks>
    ///     The caller must establish correspondence of the stored palettes to one complete source pose. This method
    ///     invokes SceneGranny2SkinMath, preserving ordered bytes and its independently stored operations. It does not
    ///     substitute generic binary64 source accumulation. Destination weighted-point and weighted-matrix groupings
    ///     use the existing binary32 profile, including fused subsets, arbitrary association and optional FTZ/DAZ.
    ///     No animation interval, direction, changed index, changed local position or source normal policy is certified.
    ///     Work and auxiliary storage are constant for four slots, independent of the total prepared palette size.
    /// </remarks>
    public static SceneHierarchyPositionError EncloseGranny2Stored(SceneSkinPositionPalette palette,
        ReadOnlySpan<int> jointIndices, ReadOnlySpan<byte> sourceWeights, ReadOnlySpan<float> destinationWeights,
        Vector3 position, CancellationToken cancellationToken = default)
    {
        return SceneGranny2SkinPosition.Enclose(palette, jointIndices, sourceWeights, destinationWeights,
            position, cancellationToken);
    }

    /// <summary>Compares original four-byte Granny 2 skinning over source palette ranges with both destination groupings.</summary>
    /// <param name="palette">Prepared synchronized source and destination palette ranges.</param>
    /// <param name="jointIndices">Four unchanged ordered palette indices, retaining duplicates and zero-weight slots.</param>
    /// <param name="sourceWeights">Four original bytes, without normalization or merging.</param>
    /// <param name="destinationWeights">Four actual finite written weights in the same slot order.</param>
    /// <param name="position">The unchanged finite stored local point.</param>
    /// <param name="cancellationToken">Cancels validation, arithmetic and publication.</param>
    /// <returns>Displacement evidence relative to the native runtime point range after ideal output conversion.</returns>
    /// <exception cref="ArgumentException">The source point, slots or written weights are invalid.</exception>
    /// <exception cref="ArithmeticException">A required native endpoint operation cannot remain finite.</exception>
    /// <exception cref="NotSupportedException">Destination or comparison-space arithmetic is unbounded.</exception>
    /// <exception cref="OperationCanceledException">No partial evidence is published.</exception>
    /// <remarks>
    ///     The supplied ranges must enclose the actual matching source and destination parameter window.
    ///     This method bounds successful native evaluations; complete source definedness and clock correspondence
    ///     remain caller premises. Source arithmetic is already inside the reference range, so no additional
    ///     source error is charged. Both ordinary binary32 destination grouping profiles remain included.
    ///     Work and auxiliary storage are constant for four slots; no direction or interpolation proof is inferred.
    /// </remarks>
    public static SceneHierarchyPositionError EncloseGranny2Ranges(SceneSkinPositionPalette palette,
        ReadOnlySpan<int> jointIndices, ReadOnlySpan<byte> sourceWeights, ReadOnlySpan<float> destinationWeights,
        Vector3 position, CancellationToken cancellationToken = default)
    {
        return SceneGranny2SkinPosition.EncloseRanges(palette, jointIndices, sourceWeights, destinationWeights,
            position, cancellationToken);
    }

    /// <summary>Proves finite four-byte native source skin execution and compares its range with both destination groupings.</summary>
    /// <param name="palette">Prepared synchronized source and destination palette ranges.</param>
    /// <param name="jointIndices">Four unchanged ordered palette indices, including duplicates and zero-weight slots.</param>
    /// <param name="sourceWeights">Four original bytes, without normalization or merging.</param>
    /// <param name="destinationWeights">Four actual finite written weights in the same slot order.</param>
    /// <param name="position">The unchanged finite stored local position.</param>
    /// <param name="cancellationToken">Cancels validation, native arithmetic, destination comparison and publication.</param>
    /// <returns>Complete displacement evidence relative to the defined native point range after ideal output conversion.</returns>
    /// <exception cref="ArgumentNullException">The palette is null.</exception>
    /// <exception cref="ArgumentException">The source point, slots or written weights are invalid.</exception>
    /// <exception cref="ArithmeticException">
    ///     Any required native intermediate cannot remain finite, including zero-weight
    ///     slots.
    /// </exception>
    /// <exception cref="NotSupportedException">Destination or comparison-space arithmetic is unbounded.</exception>
    /// <exception cref="OperationCanceledException">No partial evidence is published.</exception>
    /// <remarks>
    ///     The original four-slot kernel is evaluated once through TransformPositionDefined. This proves source
    ///     skin arithmetic over the supplied stored-palette box; upstream palette generation, complete time coverage and
    ///     source/destination clock correspondence remain caller premises. Both ordinary binary32 destination grouping
    ///     profiles and their arithmetic allowances are unchanged. Source arithmetic is already inside the reference
    ///     range, so no additional source error is charged. Work and auxiliary storage are constant for four slots.
    ///     EncloseGranny2Ranges retains its separate successful-output-range contract.
    /// </remarks>
    public static SceneHierarchyPositionError EncloseGranny2DefinedRanges(SceneSkinPositionPalette palette,
        ReadOnlySpan<int> jointIndices, ReadOnlySpan<byte> sourceWeights, ReadOnlySpan<float> destinationWeights,
        Vector3 position, CancellationToken cancellationToken = default)
    {
        return SceneGranny2SkinPosition.EncloseDefinedRanges(palette, jointIndices, sourceWeights, destinationWeights,
            position, cancellationToken);
    }

    /// <summary>Bounds native source execution against the exact common reference of a matching destination skin witness.</summary>
    /// <param name="sourcePalette">Typed source-palette preparation retaining the original native pose and skin.</param>
    /// <param name="destinationPalette">
    ///     An ordinary destination witness prepared from the same authoritative source worlds and
    ///     binds.
    /// </param>
    /// <param name="sourceIndices">Four original ordered source palette indices, including duplicate and zero slots.</param>
    /// <param name="destinationIndices">Four corresponding ordered indices within the destination witness palette.</param>
    /// <param name="sourceWeights">The original four raw bytes without renormalization or merging.</param>
    /// <param name="writtenWeights">Actual finite stored destination weights, retained without renormalization.</param>
    /// <param name="position">The unchanged finite stored local point used by the destination witness.</param>
    /// <param name="errors">
    ///     Exactly three native-versus-written-weight-reference absolute errors after ideal output conversion,
    ///     published together only on success. These are not complete source-versus-destination displacement bounds.
    /// </param>
    /// <param name="cancellationToken">Cancels all-slot admission, provenance checks, arithmetic and final publication.</param>
    /// <returns>
    ///     True when the original native point and all shared-reference premises admit finite errors;
    ///     otherwise false with every output unchanged after any completed original admission.
    /// </returns>
    /// <exception cref="ArgumentNullException">Either palette is null.</exception>
    /// <exception cref="ArgumentException">A point, slot, weight or output cardinality is invalid.</exception>
    /// <exception cref="ArithmeticException">Original native arithmetic cannot be proved finite, including zero-weight slots.</exception>
    /// <exception cref="NotSupportedException">Original native all-slot admission cannot be completed.</exception>
    /// <exception cref="OperationCanceledException">No partial errors are published.</exception>
    /// <remarks>
    ///     Complete TransformPositionDefined admission runs before optional qualification or zero-slot skips.
    ///     Success requires identical actual source-world owners, zero additional source-world error, exact original
    ///     inverse binds and identical output ownership. Native palette, point and paired-reduction arithmetic are
    ///     bounded against that common exact-real reference. When written weights differ from actual stored native
    ///     weights, their signed coefficient difference is bounded over the same original bind/world points and
    ///     ideal output, then added to native arithmetic errors. Neither set of weights changes; generic source errors
    ///     and independent interval-reference subtraction are never used. The caller must separately complete the
    ///     destination witness for these same slots, weights and position and add its destination errors per axis.
    ///     The destination proof is not repeated here. Callers with persistent work accounting precharge the result
    ///     of Granny2ReferenceComparisonWork: nine items for four original-admission slots, four contribution slots
    ///     and one comparison, plus five items for four signed reference contributions and their mapped comparison
    ///     when any stored weight differs. Matching weights retain the original bound and work. Work and auxiliary storage are
    ///     O(1); no hierarchy traversal, source sampling, tuple enumeration or cache is introduced.
    /// </remarks>
    [SuppressMessage("Sonar", "S107", Justification =
        "Preserves both exact palette owners, their ordered slots, original weights and the atomic three-axis result.")]
    public static bool TryEncloseGranny2ReferenceErrors(SceneSkinPositionPalette sourcePalette,
        SceneSkinPositionPalette destinationPalette, ReadOnlySpan<int> sourceIndices,
        ReadOnlySpan<int> destinationIndices, ReadOnlySpan<byte> sourceWeights, ReadOnlySpan<float> writtenWeights,
        Vector3 position, Span<double> errors, CancellationToken cancellationToken = default)
    {
        return SceneGranny2SkinPosition.TryEncloseReferenceErrors(sourcePalette, destinationPalette, sourceIndices,
            destinationIndices, sourceWeights, writtenWeights, position, errors, cancellationToken);
    }

    /// <summary>Reports the fixed work allowance for one optional native reference comparison without admitting its execution.</summary>
    /// <param name="sourceWeights">Exactly four unchanged original native bytes.</param>
    /// <param name="writtenWeights">Exactly four finite actual stored destination weights.</param>
    /// <returns>Nine items when every stored native weight matches, or fourteen when a signed reference correction is needed.</returns>
    /// <exception cref="ArgumentException">Either cardinality differs from four or a written weight is nonfinite.</exception>
    /// <remarks>
    ///     This pure O(1) query shares the exact stored-weight branch with TryEncloseGranny2ReferenceErrors.
    ///     It performs no native arithmetic admission, provenance qualification or destination proof. Persistent callers
    ///     charge its result before entering optional numerical catches, including when destination preparation is cached.
    /// </remarks>
    public static int Granny2ReferenceComparisonWork(ReadOnlySpan<byte> sourceWeights,
        ReadOnlySpan<float> writtenWeights)
    {
        return SceneGranny2SkinPosition.ReferenceComparisonWork(sourceWeights, writtenWeights);
    }

    /// <summary>Optionally retains complete native transform combinations through one original four-slot source point.</summary>
    /// <param name="palette">Typed source-palette preparation retaining the exact pose, skin and output owner.</param>
    /// <param name="jointIndices">Four original ordered slots, including duplicates and zero-weight slots.</param>
    /// <param name="sourceWeights">Four unchanged bytes; optional enumeration requires exactly one 255 and three zeros.</param>
    /// <param name="position">The finite unchanged stored local point.</param>
    /// <param name="sourceReference">
    ///     At least three lanes, changed atomically only on complete strict improvement.
    ///     Successful lanes include this palette's existing ideal output conversion.
    /// </param>
    /// <param name="maximumWorkItems">
    ///     Remaining allowance from zero through MaximumWorkItems. Fixed nine-item
    ///     original admission is always charged; optional enumeration must fit the remaining allowance.
    /// </param>
    /// <param name="chargeWork">
    ///     Optional persistent accounting, invoked before admission and complete enumeration.
    ///     Exceptions propagate and delivered charges survive unsuccessful work.
    /// </param>
    /// <param name="cancellationToken">Cancels original admission, each native tuple and atomic publication.</param>
    /// <returns>True for a completed stricter source point image; otherwise false with the destination unchanged.</returns>
    /// <exception cref="ArgumentNullException">The palette is null.</exception>
    /// <exception cref="ArgumentException">The point, slots or destination length is invalid.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The optional work allowance is outside its supported range.</exception>
    /// <exception cref="ArithmeticException">Original native execution cannot be proved finite, including zero slots.</exception>
    /// <exception cref="OperationCanceledException">No partial image is published.</exception>
    /// <remarks>
    ///     Original all-slot admission precedes no-owner, unsupported-weight and optional-budget fallbacks.
    ///     At most 1,024 complete final-frame tuples traverse at most 64 native ancestors; every tuple executes the
    ///     actual four-slot point kernel before its axes are merged. No source sample or tuple cache is retained.
    ///     Destination comparison, normals, time coverage and whole-clip acceptance remain separate.
    /// </remarks>
    [SuppressMessage("Sonar", "S107", Justification =
        "Keeps original four-slot inputs, atomic output and bounded persistent accounting with the retained palette owner.")]
    public static bool TryRefineGranny2SourcePoint(SceneSkinPositionPalette palette,
        ReadOnlySpan<int> jointIndices, ReadOnlySpan<byte> sourceWeights, Vector3 position,
        Span<SceneClockInterval> sourceReference, int maximumWorkItems = SceneSourcePoseBounds.MaximumWorkItems,
        Action<int>? chargeWork = null, CancellationToken cancellationToken = default)
    {
        return SceneGranny2SkinPosition.TryRefineSourcePoint(palette, jointIndices, sourceWeights, position,
            sourceReference, maximumWorkItems, chargeWork, cancellationToken);
    }

    /// <summary>Certifies one exact Float32 position and its complete source/written influence vector.</summary>
    /// <param name="palette">Prepared joint arithmetic for this phase.</param>
    /// <param name="jointIndices">Exact shared slot identities.</param>
    /// <param name="sourceWeights">Finite original weights, including negative values and nonunit sums.</param>
    /// <param name="destinationWeights">Finite actual written weights in the same unchanged slots.</param>
    /// <param name="position">The same finite stored point on both sides.</param>
    /// <param name="cancellationToken">Cancellation per influence.</param>
    /// <returns>Complete displacement and separately inspectable weight conversion bounds.</returns>
    public static SceneSkinPositionError Enclose(SceneSkinPositionPalette palette, ReadOnlySpan<int> jointIndices,
        ReadOnlySpan<float> sourceWeights, ReadOnlySpan<float> destinationWeights, Vector3 position,
        CancellationToken cancellationToken = default)
    {
        return EncloseBox(palette, jointIndices, sourceWeights,
            destinationWeights, position, position, cancellationToken);
    }

    /// <summary>Certifies one stored position using retained ordered influences and their exact palette phase.</summary>
    /// <param name="influences">Immutable influence and matrix evidence.</param>
    /// <param name="position">The same finite stored point on both sides.</param>
    /// <param name="cancellationToken">Cancels point-dependent arithmetic and publication.</param>
    /// <returns>Complete displacement, weight conversion and shared linear-map evidence.</returns>
    public static SceneSkinPositionError Enclose(SceneSkinPositionInfluences influences, Vector3 position,
        CancellationToken cancellationToken = default)
    {
        return EncloseBox(influences, position, position, cancellationToken);
    }

    /// <summary>Certifies every actual stored point in a closed local box under one complete influence vector.</summary>
    /// <param name="palette">Prepared immutable palette, including its validated output context.</param>
    /// <param name="jointIndices">Every source and destination slot, retaining duplicates and zero-weight identities.</param>
    /// <param name="sourceWeights">Exact finite source weights, without an assumed sum or sign.</param>
    /// <param name="destinationWeights">Exact finite written weights; their changes are explicitly bounded.</param>
    /// <param name="minimum">Inclusive finite coordinate minima.</param>
    /// <param name="maximum">Inclusive finite coordinate maxima.</param>
    /// <param name="cancellationToken">Cancels before work, during all slots and before publication.</param>
    /// <returns>A whole-box, whole-phase certificate with no additional mesh-world application.</returns>
    /// <exception cref="ArgumentException">Lengths, joint identities, finite weights or box ordering are invalid.</exception>
    /// <exception cref="NotSupportedException">The influence budget or arithmetic finite range cannot be certified.</exception>
    /// <remarks>
    ///     Work and owned input storage are O(influences). Use PrepareInfluences to amortize preparation across
    ///     multiple positions. Input spans must not be concurrently mutated during preparation.
    /// </remarks>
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
        for (var axis = 0; axis < 3; axis++)
        {
            point[axis] = new Scalar(Scalar.Enclose(minimum[axis], maximum[axis]), default, default, 0);
        }

        point[3] = Scalar.Constant(1);
        Span<Scalar> source = stackalloc Scalar[3];
        Span<Scalar> destination = stackalloc Scalar[3];
        Span<double> pointMagnitudes = stackalloc double[3];
        Span<double> weightErrors = stackalloc double[3];
        source.Clear();
        destination.Clear();
        pointMagnitudes.Clear();
        weightErrors.Clear();
        var activeCount = 0;
        for (var slot = 0; slot < jointIndices.Length; slot++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var index = jointIndices[slot];
            var sourceWeight = sourceWeights[slot];
            var destinationWeight = destinationWeights[slot];
            if (!destinationWeight.Equals(0f))
            {
                activeCount++;
            }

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
                weightErrors[axis] = Arithmetic.Sum(weightErrors[axis],
                    Arithmetic.Product(delta, Arithmetic.Magnitude(target)));
                var term = Arithmetic.MultiplyFloat(target, weight);
                destination[axis] = destination[axis].Add(term);
                pointMagnitudes[axis] = Arithmetic.Sum(pointMagnitudes[axis], Arithmetic.Magnitude(term));
            }
        }

        for (var axis = 0; axis < 3; axis++)
        {
            source[axis] = source[axis].StoreFloat32();
            Arithmetic.RequireFloat(source[axis]);
            destination[axis] = Arithmetic.FinishSparseFloatSum(destination[axis], pointMagnitudes[axis],
                jointIndices.Length, activeCount);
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
                {
                    original = original.Add(source[lane]
                        .Multiply(new Scalar(output.IdealSourceTransform.Components[lane * 4 + axis], default, default,
                            0)));
                }
            }

            original.RequireFinite();
            var grouped = Arithmetic.DestinationDot(point, influences.Matrix, axis, 3);
            references[axis] = destination[axis].Value;
            sourceErrors[axis] = original.Error;
            destinationErrors[axis] = Math.Max(destination[axis].Error, grouped.Error);
        }

        cancellationToken.ThrowIfCancellationRequested();
        var comparison = SceneSkinPositionRefinement.Refine(influences,
            point, weightErrors, sourceErrors, destinationErrors, out var attribution, cancellationToken);
        return new SceneSkinPositionError(
            new SceneHierarchyPositionError(references, sourceErrors, destinationErrors, comparison),
            weightErrors.ToArray(), influences.LinearMap, attribution);
    }

    /// <summary>Rejects nonfinite and reversed closed boxes without changing the stored input domain.</summary>
    private static void RequireBox(Vector3 minimum, Vector3 maximum)
    {
        for (var axis = 0; axis < 3; axis++)
        {
            if (!float.IsFinite(minimum[axis]))
            {
                throw new ArgumentOutOfRangeException(nameof(minimum));
            }

            if (!float.IsFinite(maximum[axis]))
            {
                throw new ArgumentOutOfRangeException(nameof(maximum));
            }

            if (minimum[axis] > maximum[axis])
            {
                throw new ArgumentException("Skin position box axes must not be reversed.", nameof(maximum));
            }
        }
    }
}
