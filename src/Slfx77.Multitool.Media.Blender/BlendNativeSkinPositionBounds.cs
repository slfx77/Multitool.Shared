// SPDX-License-Identifier: 0BSD

using System.Numerics;
using System.Diagnostics.CodeAnalysis;
using Slfx77.Multitool.Core.Models.Export;
using B = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>Compares original four-byte source skin execution with emitted Blender groups and armature execution.</summary>
/// <remarks>
///     Every palette and output matrix must enclose the same time window, original joint identities and
///     declared coordinate space. This calculation does not establish those upstream correspondences. Positions are
///     constant over the supplied window; animated morph positions require a separate enclosure. Original point/weld
///     correspondence, normals, bone-rest construction and importer readback remain independent obligations.
///     Each query uses fixed stack storage and visits the original four slots and their emitted groups.
///     Original-pose queries may also visit bounded ancestor chains, charged to the supplied persistent work owner.
/// </remarks>
internal static class BlendNativeSkinPositionBounds
{
    /// <summary>Bounds destination-minus-source displacement after each side's own skin and output arithmetic.</summary>
    /// <param name="weights">Exact original raw source and emitted package lane owner.</param>
    /// <param name="vertex">Original vertex identity, before separately qualified point welding.</param>
    /// <param name="sourcePosition">Original finite stored position, constant throughout this comparison window.</param>
    /// <param name="emittedPosition">Actual finite stored Blender mesh position for the corresponding point.</param>
    /// <param name="sourcePalette">Original stored source palette in the retained joint domain.</param>
    /// <param name="destinationPalette">Actual Blender pose channels and modifier-space factors for the same window.</param>
    /// <param name="idealSourceOutput">Exact-real output transform applied after stored native source skin execution.</param>
    /// <param name="destinationMeshWorld">Actual Blender mesh-object world, already including the conversion root.</param>
    /// <param name="differences">Receives three signed displacement intervals atomically; trailing lanes are untouched.</param>
    /// <param name="token">Cancels validation and fixed-size execution before output publication.</param>
    /// <returns>An outward Euclidean displacement bound in the supplied output units.</returns>
    /// <exception cref="ArgumentException">Vertex, lane, palette or output domains do not correspond.</exception>
    /// <exception cref="NotSupportedException">The complete destination execution or displacement cannot remain finite.</exception>
    /// <exception cref="ArithmeticException">The complete source execution or exact-real interval cannot remain finite.</exception>
    [SuppressMessage("Sonar", "S107",
        Justification =
            "Keeps independent original/emitted point, palette and output-space inputs explicit for the conditional comparison.")]
    internal static double Enclose(BlendNativeSkinWeights weights, int vertex, Vector3 sourcePosition,
        Vector3 emittedPosition, IReadOnlyList<SceneAffineMatrixEnvelope> sourcePalette,
        BlendArmatureDestinationPalette destinationPalette, SceneAffineMatrixEnvelope idealSourceOutput,
        SceneAffineMatrixEnvelope destinationMeshWorld, Span<B> differences, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        return Enclose(weights, vertex, sourcePosition, emittedPosition, sourcePalette, destinationPalette,
            idealSourceOutput, BlendMatrixEnvelope.FromAffine(destinationMeshWorld), differences, token);
    }

    /// <summary>Compares complete runtime destination matrices without imposing an ideal homogeneous border.</summary>
    [SuppressMessage("Sonar", "S107",
        Justification = "Keeps original and emitted points, palettes and output spaces independently associated.")]
    internal static double Enclose(BlendNativeSkinWeights weights, int vertex, Vector3 sourcePosition,
        Vector3 emittedPosition, IReadOnlyList<SceneAffineMatrixEnvelope> sourcePalette,
        BlendArmatureDestinationPalette destinationPalette, SceneAffineMatrixEnvelope idealSourceOutput,
        BlendMatrixEnvelope destinationMeshWorld, Span<B> differences, CancellationToken token)
    {
        return Enclose(weights, vertex, sourcePosition, emittedPosition, sourcePalette, destinationPalette,
            idealSourceOutput, destinationMeshWorld, differences, out _, token);
    }

    /// <summary>Copies the dominant comparison-axis operands from this exact query for bounded failure attribution.</summary>
    /// <remarks>
    ///     The diagnostic and differences publish together after cancellation checks. No arithmetic graph,
    ///     admission bound, matrix evaluation or persistent work charge is added by this fixed-size snapshot.
    ///     Optional original-pose context retains inverse-bind and ancestor correlation without substituting destination
    ///     binds. Ancestor visits charge the optional source work owner; callback failures preserve both outputs.
    /// </remarks>
    [SuppressMessage("Sonar", "S107",
        Justification = "Preserves independent comparison inputs and atomically returns their diagnostic operands.")]
    internal static double Enclose(BlendNativeSkinWeights weights, int vertex, Vector3 sourcePosition,
        Vector3 emittedPosition, IReadOnlyList<SceneAffineMatrixEnvelope> sourcePalette,
        BlendArmatureDestinationPalette destinationPalette, SceneAffineMatrixEnvelope idealSourceOutput,
        BlendMatrixEnvelope destinationMeshWorld, Span<B> differences, out BlendNativePositionDiagnostic diagnostic,
        CancellationToken token, SceneSourcePoseEnclosure? sourcePose = null, int sourceSkinIndex = -1,
        Action<int>? chargeSourceWork = null)
    {
        return EncloseCore(weights, vertex, sourcePosition, emittedPosition, sourcePalette, destinationPalette,
            idealSourceOutput, destinationMeshWorld, differences, null, out diagnostic, sourcePose, sourceSkinIndex,
            chargeSourceWork, token);
    }

    /// <summary>Skips optional contractions only when the complete unrefined displacement meets the finite allowance.</summary>
    /// <remarks>
    ///     A complete stored-palette source image is tried before optional ancestor contraction. A failed
    ///     coarse comparison may use a complete retained clock cover before the original fully tightened comparison.
    ///     Only an admitting cover skips that comparison; refusal preserves its failures and diagnostics.
    /// </remarks>
    [SuppressMessage("Sonar", "S107",
        Justification =
            "Adds an explicit admission allowance to the independent original and emitted comparison inputs.")]
    internal static double EncloseForAdmission(BlendNativeSkinWeights weights, int vertex, Vector3 sourcePosition,
        Vector3 emittedPosition, IReadOnlyList<SceneAffineMatrixEnvelope> sourcePalette,
        BlendArmatureDestinationPalette destinationPalette, SceneAffineMatrixEnvelope idealSourceOutput,
        BlendMatrixEnvelope destinationMeshWorld, Span<B> differences, double positionLimit,
        out BlendNativePositionDiagnostic diagnostic, CancellationToken token,
        SceneSourcePoseEnclosure? sourcePose = null, int sourceSkinIndex = -1, Action<int>? chargeSourceWork = null)
    {
        token.ThrowIfCancellationRequested();
        if (!double.IsFinite(positionLimit) || positionLimit < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(positionLimit));
        }

        return EncloseCore(weights, vertex, sourcePosition, emittedPosition, sourcePalette, destinationPalette,
            idealSourceOutput, destinationMeshWorld, differences, positionLimit, out diagnostic, sourcePose,
            sourceSkinIndex,
            chargeSourceWork, token);
    }

    /// <summary>Admits the complete native source graph before optional source and destination tightening.</summary>
    [SuppressMessage("Sonar", "S107",
        Justification =
            "Shares complete original arithmetic and publication for tightened and admission-aware queries.")]
    private static double EncloseCore(BlendNativeSkinWeights weights, int vertex, Vector3 sourcePosition,
        Vector3 emittedPosition, IReadOnlyList<SceneAffineMatrixEnvelope> sourcePalette,
        BlendArmatureDestinationPalette destinationPalette, SceneAffineMatrixEnvelope idealSourceOutput,
        BlendMatrixEnvelope destinationMeshWorld, Span<B> differences, double? positionLimit,
        out BlendNativePositionDiagnostic diagnostic, SceneSourcePoseEnclosure? sourcePose,
        int sourceSkinIndex, Action<int>? chargeSourceWork, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(weights);
        ArgumentNullException.ThrowIfNull(sourcePalette);
        ArgumentNullException.ThrowIfNull(destinationPalette);
        ArgumentNullException.ThrowIfNull(idealSourceOutput);
        token.ThrowIfCancellationRequested();
        if (differences.Length < 3)
        {
            throw new ArgumentException("Skin displacement requires three output lanes.", nameof(differences));
        }

        if (sourcePalette.Count != weights.JointCount || destinationPalette.Channels.Count != weights.JointCount)
        {
            throw new ArgumentException("Both skin palettes must retain the original complete joint domain.");
        }

        if (sourcePose is not null &&
            ((uint)sourceSkinIndex >= (uint)sourcePose.SkinMatrices.Count ||
             !ReferenceEquals(sourcePalette, sourcePose.SkinMatrices[sourceSkinIndex])))
        {
            throw new ArgumentException("Source bind correlation requires this exact original pose palette.",
                nameof(sourcePose));
        }

        BlendArmatureDestinationArithmetic.Validate(destinationMeshWorld, token);

        Span<BlendNativeSkinGroup> groups = stackalloc BlendNativeSkinGroup[4];
        var count = weights.CopyGroups(vertex, groups, token);
        Span<int> joints = stackalloc int[4];
        Span<byte> bytes = stackalloc byte[4];
        for (var lane = 0; lane < 4; lane++)
        {
            joints[lane] = weights.Source.JointIndices[vertex * 4 + lane];
            bytes[lane] = weights.Source.Granny2FourWeightBytes![vertex * 4 + lane];
        }

        Span<B> source = stackalloc B[3];
        Span<B> result = stackalloc B[3];
        if (sourcePose is not null && sourcePose.StartSeconds < sourcePose.StopSeconds &&
            positionLimit is { } coarseLimit && destinationPalette.HasPositionContractions)
        {
            // The pose-aware overload starts with this same complete four-slot kernel. Ancestor images
            // only tighten that proved result, so avoid them when the original palette box already admits
            // the vertex. Failure below retains the complete existing pose-aware path and its charges.
            SceneGranny2SkinBounds.TransformPositionDefined(sourcePosition, joints, bytes, sourcePalette, source,
                token);
            if (TryEncloseUnrefined(vertex, emittedPosition, groups[..count], source, destinationPalette,
                    idealSourceOutput, destinationMeshWorld, result, coarseLimit, out var early,
                    out var earlyDiagnostic, token))
            {
                token.ThrowIfCancellationRequested();
                result.CopyTo(differences);
                diagnostic = earlyDiagnostic;
                return early;
            }

            if (destinationPalette.TryAdmitClockCells(sourcePose, sourceSkinIndex, joints, bytes, groups[..count],
                    sourcePosition, emittedPosition, idealSourceOutput, destinationMeshWorld, vertex, coarseLimit,
                    result, out early, out earlyDiagnostic, token))
            {
                token.ThrowIfCancellationRequested();
                result.CopyTo(differences);
                diagnostic = earlyDiagnostic;
                return early;
            }
        }

        if (sourcePose is null)
        {
            SceneGranny2SkinBounds.TransformPositionDefined(sourcePosition, joints, bytes, sourcePalette, source,
                token);
        }
        else
        {
            SceneGranny2SkinBounds.TransformPositionDefined(sourcePosition, joints, bytes, sourcePose,
                sourceSkinIndex, source, chargeSourceWork, token);
        }

        if (positionLimit is { } limit && destinationPalette.HasPositionContractions &&
            TryEncloseUnrefined(vertex, emittedPosition, groups[..count],
                source, destinationPalette, idealSourceOutput, destinationMeshWorld, result, limit,
                out var coarse, out var coarseDiagnostic, token))
        {
            token.ThrowIfCancellationRequested();
            result.CopyTo(differences);
            diagnostic = coarseDiagnostic;
            return coarse;
        }

        var norm = EncloseDestination(vertex, emittedPosition, groups[..count], source, destinationPalette,
            idealSourceOutput, destinationMeshWorld, result, true, out var context, [], [], token);
        if (positionLimit is { } admission && norm > admission && sourcePose is not null)
        {
            norm = destinationPalette.RefineSameTime(sourcePose, sourceSkinIndex, joints, bytes, groups[..count],
                sourcePosition, emittedPosition, norm, token);
            if (norm > admission)
            {
                norm = destinationPalette.RefineClockCells(sourcePose, sourceSkinIndex, joints, bytes, groups[..count],
                    sourcePosition, emittedPosition, vertex, admission, norm, result, ref context, token);
            }
        }

        token.ThrowIfCancellationRequested();
        result.CopyTo(differences);
        diagnostic = context;
        return norm;
    }

    /// <summary>Only numerical refusal of the uncontracted graph may fall back; this path invokes no proof work owner.</summary>
    [SuppressMessage("Sonar", "S107",
        Justification = "Keeps the same independent source and destination operands in the optional admission probe.")]
    private static bool TryEncloseUnrefined(int vertex, Vector3 emittedPosition,
        ReadOnlySpan<BlendNativeSkinGroup> groups, ReadOnlySpan<B> source,
        BlendArmatureDestinationPalette destinationPalette, SceneAffineMatrixEnvelope idealSourceOutput,
        BlendMatrixEnvelope destinationMeshWorld, Span<B> result, double positionLimit,
        out double norm, out BlendNativePositionDiagnostic diagnostic, CancellationToken token)
    {
        norm = 0;
        diagnostic = default;
        try
        {
            norm = EncloseDestination(vertex, emittedPosition, groups, source, destinationPalette,
                idealSourceOutput, destinationMeshWorld, result, false, out diagnostic, [], [], token);
            return double.IsFinite(norm) && norm <= positionLimit;
        }
        catch (NotSupportedException error) when (!SceneBoundResourceFailure.IsResourceFailure(error))
        {
            token.ThrowIfCancellationRequested();
            return false;
        }
    }

    /// <summary>Compares both complete output positions with the original outward displacement and Euclidean arithmetic.</summary>
    [SuppressMessage("Sonar", "S107",
        Justification = "Selects only optional destination contraction while sharing every comparison operation.")]
    private static double EncloseDestination(int vertex, Vector3 emittedPosition,
        ReadOnlySpan<BlendNativeSkinGroup> groups, ReadOnlySpan<B> source,
        BlendArmatureDestinationPalette destinationPalette, SceneAffineMatrixEnvelope idealSourceOutput,
        BlendMatrixEnvelope destinationMeshWorld, Span<B> result, bool refine,
        out BlendNativePositionDiagnostic diagnostic, Span<B> sourcePositions, Span<B> destinationPositions,
        CancellationToken token)
    {
        Span<B> localDestination = stackalloc B[3];
        BlendArmaturePointDiagnostic? armatureDiagnostic;
        if (refine)
        {
            BlendArmatureDestinationBounds.EnclosePosition(emittedPosition, groups, destinationPalette,
                localDestination, out armatureDiagnostic, token);
        }
        else
        {
            BlendArmatureDestinationBounds.EnclosePositionUnrefined(emittedPosition, groups, destinationPalette,
                localDestination, out armatureDiagnostic, token);
        }

        Span<B> worldDestination = stackalloc B[3];
        BlendArmatureDestinationArithmetic.Transform(destinationMeshWorld, localDestination, worldDestination);

        var maximum = 0d;
        var context = default(BlendNativePositionDiagnostic);
        for (var axis = 0; axis < 3; axis++)
        {
            var original = idealSourceOutput.Components[12 + axis];
            for (var component = 0; component < 3; component++)
            {
                original += source[component] * idealSourceOutput.Components[component * 4 + axis];
            }

            result[axis] = worldDestination[axis] - original;
            if (!sourcePositions.IsEmpty)
            {
                sourcePositions[axis] = original;
                destinationPositions[axis] = worldDestination[axis];
            }

            if (!double.IsFinite(result[axis].Low) || !double.IsFinite(result[axis].High) ||
                result[axis].Low > result[axis].High)
            {
                throw new NotSupportedException("Blender skin displacement has no finite axis bound.");
            }

            if (axis == 0 || result[axis].Magnitude() > maximum)
            {
                context = new BlendNativePositionDiagnostic(vertex, axis, original, worldDestination[axis],
                        result[axis].Magnitude(), false)
                    { Armature = armatureDiagnostic };
            }

            maximum = Math.Max(maximum, result[axis].Magnitude());
        }

        var norm = DisplacementNorm(result);
        token.ThrowIfCancellationRequested();
        diagnostic = context;
        return norm;
    }

    /// <summary>Compares one fully enclosed cell with the same destination contraction and all XYZ output operations.</summary>
    /// <returns>
    ///     The outward Euclidean certificate for this cell. A complete cover takes the maximum of
    ///     these certificates; its diagnostic XYZ hull can have a larger norm because its axis extrema may occur in different
    ///     cells.
    /// </returns>
    [SuppressMessage("Sonar", "S107",
        Justification =
            "Keeps independently admitted cell source/destination operands and atomic diagnostic positions explicit.")]
    internal static double EncloseCell(Vector3 position, ReadOnlySpan<BlendNativeSkinGroup> groups,
        ReadOnlySpan<B> source, BlendArmatureDestinationPalette palette, SceneAffineMatrixEnvelope idealOutput,
        BlendMatrixEnvelope meshWorld, Span<B> differences, Span<B> sourcePositions, Span<B> destinationPositions,
        CancellationToken token)
    {
        return EncloseDestination(-1, position, groups, source, palette, idealOutput, meshWorld, differences, true,
            out _, sourcePositions, destinationPositions, token);
    }

    /// <summary>Uses the unchanged outward Euclidean norm for a complete three-axis displacement box.</summary>
    internal static double DisplacementNorm(ReadOnlySpan<B> result)
    {
        var maximum = 0d;
        foreach (var difference in result)
        {
            maximum = Math.Max(maximum, difference.Magnitude());
        }

        var norm = 0d;
        if (maximum > 0)
        {
            // Scale before squaring so finite large displacement bounds do not overflow intermediate squares.
            var sum = B.Exact(0);
            foreach (var difference in result)
            {
                sum += (B.Exact(difference.Magnitude()) / B.Exact(maximum)).Square();
            }

            norm = (sum.Sqrt() * B.Exact(maximum)).High;
            if (!double.IsFinite(norm))
            {
                throw new NotSupportedException("Blender skin displacement has no finite Euclidean bound.");
            }
        }

        return norm;
    }
}
