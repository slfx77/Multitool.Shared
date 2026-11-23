// SPDX-License-Identifier: 0BSD

using System.Diagnostics.CodeAnalysis;
using System.Numerics;
using Arithmetic = Slfx77.Multitool.Core.Models.Export.SceneSkinPositionArithmetic;
using Bound = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;
using Scalar = Slfx77.Multitool.Core.Models.Export.SceneScalarTaylorNode;

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Compares qualified four-slot native source points or ranges with both destination grouping profiles.</summary>
internal static class SceneGranny2SkinPosition
{
    /// <summary>Validates four complete slots and publishes finite position evidence for one stored source pose.</summary>
    /// <param name="palette">Completed palette and output evidence.</param>
    /// <param name="indices">Four ordered palette identities.</param>
    /// <param name="sourceWeights">Four original weight bytes.</param>
    /// <param name="writtenWeights">Four finite written weights.</param>
    /// <param name="position">The unchanged stored local position.</param>
    /// <param name="token">Cancellation before publication.</param>
    /// <returns>Position evidence without a generic source linear-map or direction claim.</returns>
    /// <exception cref="ArgumentException">An input does not match the finite four-slot domain.</exception>
    /// <exception cref="NotSupportedException">A source snapshot or finite destination bound cannot be established.</exception>
    internal static SceneHierarchyPositionError Enclose(SceneSkinPositionPalette palette,
        ReadOnlySpan<int> indices, ReadOnlySpan<byte> sourceWeights, ReadOnlySpan<float> writtenWeights,
        Vector3 position, CancellationToken token)
    {
        Validate(palette, indices, sourceWeights, writtenWeights, position, token);
        Span<Matrix4x4> sourceMatrices = stackalloc Matrix4x4[4];
        for (var slot = 0; slot < 4; slot++)
        {
            token.ThrowIfCancellationRequested();
            sourceMatrices[slot] = StoredMatrix(palette.Joint(indices[slot]).SourceRuntime);
        }

        // Duplicate identities intentionally become separate identical matrices; their four contribution slots
        // and byte values retain the original order, including required arithmetic for zero-weight slots.
        var sourcePoint =
            SceneGranny2SkinMath.TransformPosition(position, [0, 1, 2, 3], sourceWeights, sourceMatrices, token);
        var reference =
            SourceReference([Bound.Exact(sourcePoint.X), Bound.Exact(sourcePoint.Y), Bound.Exact(sourcePoint.Z)],
                palette.Output);
        var destinationErrors = DestinationErrors(palette, indices, writtenWeights, position, reference, token);
        token.ThrowIfCancellationRequested();
        return new SceneHierarchyPositionError(reference, new double[3], destinationErrors);
    }

    /// <summary>Compares native successful-output ranges with the unchanged destination arithmetic profiles.</summary>
    /// <param name="palette">Synchronized source and destination palette ranges.</param>
    /// <param name="indices">Four original slots.</param>
    /// <param name="sourceWeights">Four original bytes.</param>
    /// <param name="writtenWeights">Four stored destination weights.</param>
    /// <param name="position">The unchanged finite local point.</param>
    /// <param name="token">Cancellation before publication.</param>
    /// <returns>Complete position displacement ranges, subject to caller-established source-domain and clock premises.</returns>
    /// <exception cref="ArgumentException">Slot or point inputs are invalid.</exception>
    /// <exception cref="ArithmeticException">Native endpoint arithmetic cannot remain finite.</exception>
    /// <exception cref="NotSupportedException">Destination or output arithmetic cannot be enclosed finitely.</exception>
    internal static SceneHierarchyPositionError EncloseRanges(SceneSkinPositionPalette palette,
        ReadOnlySpan<int> indices, ReadOnlySpan<byte> sourceWeights, ReadOnlySpan<float> writtenWeights,
        Vector3 position, CancellationToken token)
    {
        return EncloseRanges(palette, indices, sourceWeights, writtenWeights, position, false, token);
    }

    /// <summary>Shares unchanged slot validation and destination comparison while preserving each source-range contract.</summary>
    /// <param name="palette">Prepared original and destination images.</param>
    /// <param name="indices">Four unchanged slots.</param>
    /// <param name="sourceWeights">Original bytes.</param>
    /// <param name="writtenWeights">Actual destination weights.</param>
    /// <param name="position">Original stored point.</param>
    /// <param name="requireDefined">Whether every reached source operation must be finite.</param>
    /// <param name="token">Cancels source evaluation and result publication.</param>
    /// <returns>The completed position comparison.</returns>
    private static SceneHierarchyPositionError EncloseRanges(SceneSkinPositionPalette palette,
        ReadOnlySpan<int> indices, ReadOnlySpan<byte> sourceWeights, ReadOnlySpan<float> writtenWeights,
        Vector3 position, bool requireDefined, CancellationToken token)
    {
        Validate(palette, indices, sourceWeights, writtenWeights, position, token);
        var sourceMatrices = new SceneAffineMatrixEnvelope[4];
        for (var slot = 0; slot < sourceMatrices.Length; slot++)
        {
            sourceMatrices[slot] = palette.Joint(indices[slot]).SourceRuntime;
        }

        Span<Bound> sourcePoint = stackalloc Bound[3];
        if (requireDefined)
        {
            SceneGranny2SkinBounds.TransformPositionDefined(position, [0, 1, 2, 3], sourceWeights, sourceMatrices,
                sourcePoint, token);
        }
        else
        {
            SceneGranny2SkinBounds.TransformPosition(position, [0, 1, 2, 3], sourceWeights, sourceMatrices, sourcePoint,
                token);
        }

        var reference = SourceReference(sourcePoint, palette.Output);
        var destinationErrors = DestinationErrors(palette, indices, writtenWeights, position, reference, token);
        token.ThrowIfCancellationRequested();
        return new SceneHierarchyPositionError(reference, new double[3], destinationErrors);
    }

    /// <summary>
    ///     Admits every native source intermediate once before comparing the completed range with both destination
    ///     profiles.
    /// </summary>
    /// <param name="palette">Synchronized source and destination palette ranges.</param>
    /// <param name="indices">Four original ordered slots.</param>
    /// <param name="sourceWeights">Four original bytes.</param>
    /// <param name="writtenWeights">Four finite destination weights.</param>
    /// <param name="position">The unchanged stored source point.</param>
    /// <param name="token">Cancels validation and publication.</param>
    /// <returns>
    ///     Complete displacement evidence including definedness of the source skin execution over its supplied palette
    ///     box.
    /// </returns>
    internal static SceneHierarchyPositionError EncloseDefinedRanges(SceneSkinPositionPalette palette,
        ReadOnlySpan<int> indices, ReadOnlySpan<byte> sourceWeights, ReadOnlySpan<float> writtenWeights,
        Vector3 position, CancellationToken token)
    {
        return EncloseRanges(palette, indices, sourceWeights, writtenWeights, position, true, token);
    }

    /// <summary>Bounds native execution against a destination witness's qualified common source-world reference.</summary>
    /// <param name="sourcePalette">Typed original source-pose and skin owner.</param>
    /// <param name="destinationPalette">Completed destination witness retaining original bind and hierarchy evidence.</param>
    /// <param name="sourceIndices">Four original ordered palette indices.</param>
    /// <param name="destinationIndices">Their matching ordered witness indices, including duplicate and zero slots.</param>
    /// <param name="sourceWeights">Original four bytes.</param>
    /// <param name="writtenWeights">Actual finite stored destination weights.</param>
    /// <param name="position">The unchanged stored source point.</param>
    /// <param name="errors">
    ///     Exactly three output-space native arithmetic plus reference-weight errors, changed only on
    ///     success.
    /// </param>
    /// <param name="token">Cancels original admission, qualification, arithmetic and publication.</param>
    /// <returns>Whether every shared-reference premise and optional arithmetic bound completed.</returns>
    /// <remarks>
    ///     The complete original native point admission precedes optional provenance, weight and dispatch
    ///     checks. The caller separately completes the destination witness and charges nine fixed work items:
    ///     four admission slots, four contribution slots and one comparison. Changed stored weights require five
    ///     additional items for four signed reference contributions and their mapped comparison. The signed
    ///     written-minus-native coefficient difference is bounded over the same original bind and actual world,
    ///     then mapped through ideal output before taking magnitudes. No destination execution is repeated.
    ///     Work and auxiliary storage are O(1), independent of hierarchy depth or source-domain cardinality.
    /// </remarks>
    [SuppressMessage("Sonar", "S107", Justification =
        "Keeps two exact palette owners, ordered source and witness slots, original weights and atomic errors together.")]
    internal static bool TryEncloseReferenceErrors(SceneSkinPositionPalette sourcePalette,
        SceneSkinPositionPalette destinationPalette, ReadOnlySpan<int> sourceIndices,
        ReadOnlySpan<int> destinationIndices, ReadOnlySpan<byte> sourceWeights, ReadOnlySpan<float> writtenWeights,
        Vector3 position, Span<double> errors, CancellationToken token)
    {
        Validate(sourcePalette, sourceIndices, sourceWeights, writtenWeights, position, token);
        Validate(destinationPalette, destinationIndices, sourceWeights, writtenWeights, position, token);
        if (errors.Length != 3)
        {
            throw new ArgumentException("Native reference error requires exactly three destination lanes.",
                nameof(errors));
        }

        var matrices = new SceneAffineMatrixEnvelope[4];
        for (var slot = 0; slot < matrices.Length; slot++)
        {
            matrices[slot] = sourcePalette.Joint(sourceIndices[slot]).SourceRuntime;
        }

        Span<Bound> admitted = stackalloc Bound[3];
        SceneGranny2SkinBounds.TransformPositionDefined(position, [0, 1, 2, 3], sourceWeights, matrices, admitted,
            token);

        if (sourcePalette.SourcePose is not { } pose || sourcePalette.SourceSkin is not { } skinIndex ||
            !ReferenceEquals(sourcePalette.Output, destinationPalette.Output))
        {
            return false;
        }

        var skin = pose.Document.Skins[skinIndex];
        if (skin.BindMode != SceneSkinBindMode.InverseBind)
        {
            return false;
        }

        for (var slot = 0; slot < sourceIndices.Length; slot++)
        {
            token.ThrowIfCancellationRequested();
            var joint = sourceIndices[slot];
            if (destinationPalette.Joint(destinationIndices[slot]).BindError is not { } bind ||
                !bind.MatchesNativeReference(pose.WorldMatrices[skin.JointNodeIndices[joint]],
                    skin.InverseBindMatrices[joint]))
            {
                return false;
            }
        }

        Span<double> documentErrors = stackalloc double[3];
        if (!SceneGranny2SkinImages.TryEncloseReferenceErrors(position, sourceIndices, sourceWeights, pose,
                skinIndex, documentErrors, token))
        {
            return false;
        }

        if (!HasChangedNativeWeights(sourceWeights, writtenWeights))
        {
            return MapReferenceErrors(documentErrors, sourcePalette.Output, errors, token);
        }

        Span<Bound> difference = stackalloc Bound[3];
        if (!TryEncloseWeightReferenceDifference(pose, skin, sourceIndices, sourceWeights, writtenWeights,
                position, difference, token))
        {
            return false;
        }

        return MapChangedReferenceErrors(documentErrors, difference, sourcePalette.Output, errors, token);
    }

    /// <summary>Adds a complete signed weight-reference difference to the separately mapped native arithmetic allowance.</summary>
    /// <param name="documentErrors">Three completed native arithmetic bounds before output conversion.</param>
    /// <param name="difference">Three signed written-minus-native reference intervals before output conversion.</param>
    /// <param name="output">The already qualified ideal linear output owner, or null.</param>
    /// <param name="errors">Three caller-owned lanes, changed together only on success.</param>
    /// <param name="token">Cancels each mapped axis and final publication.</param>
    /// <returns>False when the optional exact-real mapping or combined allowance is nonfinite.</returns>
    private static bool MapChangedReferenceErrors(ReadOnlySpan<double> documentErrors, ReadOnlySpan<Bound> difference,
        SceneHierarchyOutputTransform? output, Span<double> errors, CancellationToken token)
    {
        try
        {
            // The existing exact-real source mapping introduces no executed source operation or store.
            var mappedDifference = SourceReference(difference, output);
            Span<double> completed = stackalloc double[3];
            if (!MapReferenceErrors(documentErrors, output, completed, token))
            {
                return false;
            }

            for (var axis = 0; axis < completed.Length; axis++)
            {
                token.ThrowIfCancellationRequested();
                completed[axis] = Arithmetic.Sum(completed[axis], mappedDifference[axis].Magnitude());
                if (!double.IsFinite(completed[axis]))
                {
                    return false;
                }
            }

            token.ThrowIfCancellationRequested();
            completed.CopyTo(errors);
            return true;
        }
        catch (NotSupportedException)
        {
            token.ThrowIfCancellationRequested();
            return false;
        }
    }

    /// <summary>Computes the fixed optional work charge without claiming any source or destination admission.</summary>
    /// <param name="sourceWeights">Exactly four unchanged native bytes.</param>
    /// <param name="writtenWeights">Exactly four finite actual stored destination weights.</param>
    /// <returns>Nine items for matching stored weights, or fourteen when any signed reference correction is needed.</returns>
    /// <exception cref="ArgumentException">Weight cardinality or a written weight is invalid.</exception>
    internal static int ReferenceComparisonWork(ReadOnlySpan<byte> sourceWeights, ReadOnlySpan<float> writtenWeights)
    {
        if (sourceWeights.Length != 4 || writtenWeights.Length != 4)
        {
            throw new ArgumentException("Granny 2 reference comparison requires exactly four complete weight slots.");
        }

        foreach (var weight in writtenWeights)
        {
            if (!float.IsFinite(weight))
            {
                throw new ArgumentException("Every written weight must be finite.", nameof(writtenWeights));
            }
        }

        return HasChangedNativeWeights(sourceWeights, writtenWeights) ? 14 : 9;
    }

    /// <summary>Shares the exact stored-weight branch between admitted queries and their pure work estimator.</summary>
    /// <param name="sourceWeights">Four validated original bytes.</param>
    /// <param name="writtenWeights">Four validated stored weights.</param>
    /// <returns>Whether any numerical stored coefficient changes; equal signed zeros need no correction.</returns>
    [SuppressMessage("Sonar", "S1244", Justification =
        "Exact finite stored-weight equality controls a mathematical zero term; a tolerance would erase real conversion error.")]
    private static bool HasChangedNativeWeights(ReadOnlySpan<byte> sourceWeights, ReadOnlySpan<float> writtenWeights)
    {
        for (var slot = 0; slot < sourceWeights.Length; slot++)
        {
            if (!SceneGranny2SkinImages.StoredWeight(sourceWeights[slot]).Equals(writtenWeights[slot]))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    ///     Encloses the signed written-minus-native reference difference over already qualified original worlds and
    ///     binds.
    /// </summary>
    /// <param name="pose">The exact admitted source-world owner.</param>
    /// <param name="skin">Its qualified original inverse-bind skin.</param>
    /// <param name="indices">Four original ordered slots, including duplicates and native zero weights.</param>
    /// <param name="sourceWeights">Unchanged source bytes.</param>
    /// <param name="writtenWeights">Unchanged finite written weights.</param>
    /// <param name="position">The admitted finite stored point.</param>
    /// <param name="difference">Three private document-space scratch lanes; discard them on failure.</param>
    /// <param name="token">Cancels each slot and completion.</param>
    /// <returns>Whether every exact-real transformed contribution and the complete signed sum are finite.</returns>
    /// <remarks>
    ///     Each coefficient multiplies (position * inverseBind) * actualWorld before slot accumulation.
    ///     This is an algebraic reference, so its operations add no native execution rounding. The caller retains
    ///     the complete native palette, point and reduction allowance and maps this signed sum before its magnitude.
    /// </remarks>
    [SuppressMessage("Sonar", "S107", Justification =
        "Keeps the qualified source owner, original ordered weights and private signed reference result explicit.")]
    private static bool TryEncloseWeightReferenceDifference(SceneSourcePoseEnclosure pose, SceneSkin skin,
        ReadOnlySpan<int> indices, ReadOnlySpan<byte> sourceWeights, ReadOnlySpan<float> writtenWeights,
        Vector3 position, Span<Bound> difference, CancellationToken token)
    {
        Span<Bound> point = stackalloc Bound[4];
        for (var axis = 0; axis < 3; axis++)
        {
            point[axis] = Bound.Exact(position[axis]);
        }

        point[3] = Bound.Exact(1);
        Span<Bound> bindPoint = stackalloc Bound[4];
        Span<Bound> worldPoint = stackalloc Bound[4];
        difference.Clear();
        for (var slot = 0; slot < indices.Length; slot++)
        {
            token.ThrowIfCancellationRequested();
            var weight = Arithmetic.SignedWeightChange((float)SceneGranny2SkinImages.StoredWeight(sourceWeights[slot]),
                writtenWeights[slot]);
            if (weight.Magnitude().Equals(0d))
            {
                continue;
            }

            var joint = indices[slot];
            var inverseBind = SceneAffineMatrixEnvelope.FromMatrix(skin.InverseBindMatrices[joint]);
            if (!SceneHierarchyPointComparison.TransformPoint(point, inverseBind, bindPoint) ||
                !SceneHierarchyPointComparison.TransformPoint(bindPoint,
                    pose.WorldMatrices[skin.JointNodeIndices[joint]], worldPoint))
            {
                return false;
            }

            for (var axis = 0; axis < difference.Length; axis++)
            {
                difference[axis] += worldPoint[axis] * weight;
                if (!double.IsFinite(difference[axis].Low) || !double.IsFinite(difference[axis].High))
                {
                    return false;
                }
            }
        }

        token.ThrowIfCancellationRequested();
        return true;
    }

    /// <summary>Maps native arithmetic errors through the same ideal linear source output without adding an executed store.</summary>
    /// <param name="documentErrors">Three completed nonnegative native document-space errors.</param>
    /// <param name="output">The already matched optional ideal output owner.</param>
    /// <param name="errors">Three output-space bounds, published together only when all are finite.</param>
    /// <param name="token">Cancels each axis and atomic publication.</param>
    /// <returns>False if optional amplification is nonfinite; the caller's errors remain unchanged.</returns>
    private static bool MapReferenceErrors(ReadOnlySpan<double> documentErrors, SceneHierarchyOutputTransform? output,
        Span<double> errors, CancellationToken token)
    {
        Span<double> completed = stackalloc double[3];
        for (var axis = 0; axis < completed.Length; axis++)
        {
            token.ThrowIfCancellationRequested();
            var error = documentErrors[axis];
            if (output is not null)
            {
                error = 0;
                for (var lane = 0; lane < documentErrors.Length; lane++)
                {
                    error = Arithmetic.Sum(error, Arithmetic.Product(documentErrors[lane],
                        output.IdealSourceTransform.Components[lane * 4 + axis].Magnitude()));
                }
            }

            if (!double.IsFinite(error))
            {
                return false;
            }

            completed[axis] = error;
        }

        token.ThrowIfCancellationRequested();
        completed.CopyTo(errors);
        return true;
    }

    /// <summary>
    ///     Admits the original source point before optionally retaining native tuple correlation through its final
    ///     stores.
    /// </summary>
    /// <param name="palette">Exact retained source and output owner.</param>
    /// <param name="indices">Four original ordered slots.</param>
    /// <param name="weights">Four unchanged source bytes.</param>
    /// <param name="position">Finite original stored point.</param>
    /// <param name="sourceReference">Three output-space lanes published only after complete strict improvement.</param>
    /// <param name="maximumWorkItems">Remaining bounded work allowance, including the fixed admission charge.</param>
    /// <param name="chargeWork">Persistent accounting, always invoked outside optional arithmetic catches.</param>
    /// <param name="token">Cancels all admission, tuple and publication stages.</param>
    /// <returns>Whether a complete no-wider output-space image strictly improves at least one lane.</returns>
    [SuppressMessage("Sonar", "S107", Justification =
        "Retains the original four-slot point, atomic result and persistent bounded work with its exact source owner.")]
    internal static bool TryRefineSourcePoint(SceneSkinPositionPalette palette, ReadOnlySpan<int> indices,
        ReadOnlySpan<byte> weights, Vector3 position, Span<Bound> sourceReference, int maximumWorkItems,
        Action<int>? chargeWork, CancellationToken token)
    {
        // Validation is shared; these finite placeholders are not evaluated or used as destination weights.
        Validate(palette, indices, weights, [0f, 0f, 0f, 0f], position, token);
        if (sourceReference.Length < 3)
        {
            throw new ArgumentException("The source point image requires three destination lanes.",
                nameof(sourceReference));
        }

        if (maximumWorkItems is < 0 or > SceneSourcePoseBounds.MaximumWorkItems)
        {
            throw new ArgumentOutOfRangeException(nameof(maximumWorkItems));
        }

        chargeWork?.Invoke(9);
        var matrices = new SceneAffineMatrixEnvelope[4];
        for (var slot = 0; slot < matrices.Length; slot++)
        {
            matrices[slot] = palette.Joint(indices[slot]).SourceRuntime;
        }

        Span<Bound> point = stackalloc Bound[3];
        SceneGranny2SkinBounds.TransformPositionDefined(position, [0, 1, 2, 3], weights, matrices, point, token);
        var originalReference = SourceReference(point, palette.Output);
        if (palette.SourcePose is not { } pose || palette.SourceSkin is not { } skin ||
            maximumWorkItems <= 9 || !(pose.StartSeconds < pose.StopSeconds))
        {
            return false;
        }

        var remaining = maximumWorkItems - 9;
        // The owner is immutable and supplied only by typed preparation; neither source frames nor output
        // can be substituted by this request. Work-owner exceptions escape the optional enumerator.
        if (!SceneGranny2HierarchyImages.TryContractPoint(pose, skin, indices, weights, position, point,
                count =>
                {
                    if (count > remaining)
                    {
                        return false;
                    }

                    chargeWork?.Invoke(count);
                    remaining -= count;
                    return true;
                }, token))
        {
            return false;
        }

        try
        {
            var reference = SourceReference(point, palette.Output);
            var improved = false;
            for (var axis = 0; axis < 3; axis++)
            {
                var low = reference[axis].Low > originalReference[axis].Low
                    ? reference[axis].Low
                    : originalReference[axis].Low;
                var high = reference[axis].High < originalReference[axis].High
                    ? reference[axis].High
                    : originalReference[axis].High;
                if (low > high)
                {
                    return false;
                }

                improved |= low > originalReference[axis].Low || high < originalReference[axis].High;
                reference[axis] = Bound.FromBounds(low, high);
            }

            token.ThrowIfCancellationRequested();
            if (!improved)
            {
                return false;
            }

            reference.AsSpan().CopyTo(sourceReference);
            return true;
        }
        catch (NotSupportedException)
        {
            token.ThrowIfCancellationRequested();
            return false;
        }
        catch (ArithmeticException)
        {
            token.ThrowIfCancellationRequested();
            return false;
        }
    }

    /// <summary>Validates all four slots, including zero weights, before either native comparison path.</summary>
    /// <param name="palette">Required immutable source and destination evidence.</param>
    /// <param name="indices">Original identities.</param>
    /// <param name="sourceWeights">Complete native bytes.</param>
    /// <param name="writtenWeights">Finite destination weights.</param>
    /// <param name="position">Finite unchanged local point.</param>
    /// <param name="token">Cancellation during validation.</param>
    private static void Validate(SceneSkinPositionPalette palette, ReadOnlySpan<int> indices,
        ReadOnlySpan<byte> sourceWeights, ReadOnlySpan<float> writtenWeights, Vector3 position, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(palette);
        token.ThrowIfCancellationRequested();
        if (indices.Length != 4 || sourceWeights.Length != 4 || writtenWeights.Length != 4)
        {
            throw new ArgumentException("Granny 2 position evidence requires exactly four complete slots.");
        }

        if (!SceneValidation.IsFinite(position))
        {
            throw new ArgumentException("A stored source position must be finite.", nameof(position));
        }

        for (var slot = 0; slot < 4; slot++)
        {
            token.ThrowIfCancellationRequested();
            if ((uint)indices[slot] >= (uint)palette.JointCount)
            {
                throw new ArgumentException("Every source slot must address the prepared palette.", nameof(indices));
            }

            if (!float.IsFinite(writtenWeights[slot]))
            {
                throw new ArgumentException("Every written weight must be finite.", nameof(writtenWeights));
            }
        }
    }

    /// <summary>Reconstructs an exact source matrix without choosing an arbitrary point inside an interval.</summary>
    /// <param name="source">The independently prepared actual source palette image.</param>
    /// <returns>Its sixteen exact stored Float32 lanes.</returns>
    /// <exception cref="NotSupportedException">Any lane is not a finite singleton representable exactly as Float32.</exception>
    [SuppressMessage("Sonar", "S1244", Justification =
        "Exact singleton and Float32 representability checks are required; a tolerance would admit unproved source matrices.")]
    private static Matrix4x4 StoredMatrix(SceneAffineMatrixEnvelope source)
    {
        Span<float> lanes = stackalloc float[16];
        for (var lane = 0; lane < lanes.Length; lane++)
        {
            var value = source.Components[lane];
            var stored = (float)value.Low;
            if (!value.Low.Equals(value.High) || !float.IsFinite(stored) || !value.Low.Equals(stored))
            {
                throw new NotSupportedException(
                    "Granny 2 point evidence requires an exact stored source palette, not a matrix interval.");
            }

            lanes[lane] = stored;
        }

        return new Matrix4x4(lanes[0], lanes[1], lanes[2], lanes[3], lanes[4], lanes[5], lanes[6], lanes[7],
            lanes[8], lanes[9], lanes[10], lanes[11], lanes[12], lanes[13], lanes[14], lanes[15]);
    }

    /// <summary>Applies the declared ideal linear output conversion after the actual source point's final store.</summary>
    /// <param name="point">Three source kernel output ranges.</param>
    /// <param name="output">The validated optional linear output context.</param>
    /// <returns>Three exact-real position enclosures in the same comparison space as the destination palette.</returns>
    private static Bound[] SourceReference(ReadOnlySpan<Bound> point, SceneHierarchyOutputTransform? output)
    {
        var reference = new Bound[3];
        for (var axis = 0; axis < 3; axis++)
        {
            var value = new Scalar(point[axis], default, default, 0);
            if (output is not null)
            {
                value = Scalar.Constant(0);
                for (var lane = 0; lane < 3; lane++)
                {
                    value = value.Add(new Scalar(point[lane], default, default, 0).Multiply(
                        new Scalar(output.IdealSourceTransform.Components[lane * 4 + axis], default, default, 0)));
                }
            }

            value.RequireFinite();
            reference[axis] = value.Value;
        }

        return reference;
    }

    /// <summary>
    ///     Bounds both destination grouping profiles against the actual source reference using existing arithmetic
    ///     helpers.
    /// </summary>
    /// <param name="palette">Actual destination palette enclosures, including hierarchy, binds and output.</param>
    /// <param name="indices">Four validated ordered identities.</param>
    /// <param name="weights">Four actual finite written weights.</param>
    /// <param name="position">The unchanged local point.</param>
    /// <param name="source">The source point in comparison space.</param>
    /// <param name="token">Cancellation between slots and axes.</param>
    /// <returns>Complete finite per-axis displacement bounds; neither grouping is silently excluded.</returns>
    /// <exception cref="NotSupportedException">Either original destination grouping exceeds its finite domain.</exception>
    private static double[] DestinationErrors(SceneSkinPositionPalette palette, ReadOnlySpan<int> indices,
        ReadOnlySpan<float> weights, Vector3 position, Bound[] source, CancellationToken token)
    {
        Span<Scalar> matrices = stackalloc Scalar[64];
        for (var slot = 0; slot < 4; slot++)
        {
            SceneSkinInfluencePreparation.RuntimeOperands(palette.Joint(indices[slot]).DestinationRuntime,
                matrices.Slice(slot * 16, 16));
        }

        Span<Scalar> results = stackalloc Scalar[6];
        EncloseDestination(matrices, weights, position, results, token);
        var errors = new double[3];
        for (var axis = 0; axis < 3; axis++)
        {
            var pointError = Arithmetic.Sum((results[axis].Value - source[axis]).Magnitude(), results[axis].Error);
            var matrixError = Arithmetic.Sum((results[axis + 3].Value - source[axis]).Magnitude(),
                results[axis + 3].Error);
            errors[axis] = Math.Max(pointError, matrixError);
        }

        return errors;
    }

    /// <summary>Executes both original destination grouping bounds while retaining incoming motion derivatives.</summary>
    /// <param name="matrices">Four ordered sixteen-lane palette operands, including duplicate and zero-weight slots.</param>
    /// <param name="weights">Four unchanged emitted weights.</param>
    /// <param name="position">Original stored local position.</param>
    /// <param name="results">Receives point-first XYZ followed by matrix-first XYZ after complete execution.</param>
    /// <param name="token">Cancels between slots and axes.</param>
    /// <remarks>
    ///     Uses the same Float32, fused and denormal allowances as the original range comparison.
    ///     A sole positive-unit written weight may remove redundant normal blend rounding only after every
    ///     original slot and both groupings pass finite admission. The retained dot includes all inherited
    ///     errors; all four slots' flushing allowances and the original reference derivatives remain unchanged.
    /// </remarks>
    [SuppressMessage("Sonar", "S1244", Justification =
        "Removing unit-weight arithmetic requires an exact stored +1 weight; a tolerance would admit different executions.")]
    internal static void EncloseDestination(ReadOnlySpan<Scalar> matrices, ReadOnlySpan<float> weights,
        Vector3 position, Span<Scalar> results, CancellationToken token)
    {
        if (matrices.Length != 64 || weights.Length != 4 || results.Length < 6)
        {
            throw new ArgumentException("Destination position motion requires four complete matrix and weight slots.");
        }

        Span<Scalar> point = stackalloc Scalar[4];
        for (var axis = 0; axis < 3; axis++)
        {
            point[axis] = Scalar.Constant(position[axis]);
        }

        point[3] = Scalar.Constant(1);
        Span<Scalar> weightedPoints = stackalloc Scalar[3];
        Span<Scalar> weightedMatrix = stackalloc Scalar[12];
        Span<Scalar> unitDots = stackalloc Scalar[3];
        Span<double> pointMagnitudes = stackalloc double[3];
        Span<double> matrixMagnitudes = stackalloc double[12];
        weightedPoints.Clear();
        weightedMatrix.Clear();
        pointMagnitudes.Clear();
        matrixMagnitudes.Clear();
        var activeCount = 0;
        var hasUnitWeight = false;
        for (var slot = 0; slot < 4; slot++)
        {
            token.ThrowIfCancellationRequested();
            if (!weights[slot].Equals(0f))
            {
                activeCount++;
            }

            var unitWeight = weights[slot].Equals(1f);
            hasUnitWeight |= unitWeight;
            var weight = Scalar.Constant(weights[slot]);
            var operands = matrices.Slice(slot * 16, 16);
            for (var axis = 0; axis < 3; axis++)
            {
                var dot = Arithmetic.DestinationDot(point, operands, axis);
                if (unitWeight)
                {
                    unitDots[axis] = dot;
                }

                var term = Arithmetic.MultiplyFloat(dot, weight);
                weightedPoints[axis] = weightedPoints[axis].Add(term);
                pointMagnitudes[axis] = Arithmetic.Sum(pointMagnitudes[axis], Arithmetic.Magnitude(term));
            }

            for (var row = 0; row < 4; row++)
            for (var axis = 0; axis < 3; axis++)
            {
                var lane = row * 3 + axis;
                var term = Arithmetic.MultiplyStoredFloat(operands[row * 4 + axis], weight);
                weightedMatrix[lane] = weightedMatrix[lane].Add(term);
                matrixMagnitudes[lane] = Arithmetic.Sum(matrixMagnitudes[lane], Arithmetic.Magnitude(term));
            }
        }

        for (var lane = 0; lane < weightedMatrix.Length; lane++)
        {
            weightedMatrix[lane] =
                Arithmetic.FinishSparseFloatSum(weightedMatrix[lane], matrixMagnitudes[lane], 4, activeCount);
        }

        Span<Scalar> completed = stackalloc Scalar[6];
        for (var axis = 0; axis < 3; axis++)
        {
            token.ThrowIfCancellationRequested();
            var pointResult =
                Arithmetic.FinishSparseFloatSum(weightedPoints[axis], pointMagnitudes[axis], 4, activeCount);
            var matrixResult = Arithmetic.DestinationDot(point, weightedMatrix, axis, 3);
            completed[axis] = pointResult;
            completed[axis + 3] = matrixResult;
        }

        if (activeCount == 1 && hasUnitWeight)
        {
            for (var axis = 0; axis < 3; axis++)
            {
                token.ThrowIfCancellationRequested();
                var error = Arithmetic.SingleUnitInfluenceError(unitDots[axis], 4);
                for (var grouping = 0; grouping < 2; grouping++)
                {
                    var lane = grouping * 3 + axis;
                    var original = completed[lane];
                    completed[lane] = new Scalar(original.Value, original.First, original.Second,
                        Math.Min(original.Error, error));
                }
            }
        }

        token.ThrowIfCancellationRequested();
        completed.CopyTo(results);
    }
}
