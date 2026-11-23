// SPDX-License-Identifier: 0BSD

using System.Diagnostics.CodeAnalysis;
using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using B = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;
using A = Slfx77.Multitool.Media.Models.ModelGltfTrsDestinationArithmetic;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Certifies ordinary keyed local TRS against its actual unchanged GLB channels, without fitting samples.</summary>
internal static class ModelGltfHierarchyTrsLocals
{
    /// <summary>Encloses all source and target matrices over held points and synchronized original-key spans.</summary>
    internal static SceneHierarchyConversionNode Enclose(SceneNode node, IReadOnlyList<SceneTransformTrack> tracks,
        IReadOnlyList<SceneTransformTrack> written, int? parent, float first, float last, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (node.LocalTrs is not { } rest)
        {
            throw new NotSupportedException("Ordinary animated hierarchy nodes require their authored TRS rest.");
        }

        var source = new B[16];
        var destination = new B[16];
        var maximum = new double[16];
        var initial = true;
        foreach (var window in Windows(tracks, first, last, token))
        {
            Accumulate(rest, tracks, written, window.First, window.Last,
                source, destination, maximum, ref initial, null, token);
        }

        token.ThrowIfCancellationRequested();
        return new SceneHierarchyConversionNode(parent, new SceneAffineMatrixEnvelope(source), maximum,
            [new SceneAffineMatrixEnvelope(destination)], node.WorldComposition);
    }

    /// <summary>Encloses only the emitted runtime, omitting discarded source images and comparison bounds.</summary>
    /// <param name="node">The admitted written node with its unchanged authored rest.</param>
    /// <param name="tracks">Admitted immutable emitted channels for this node.</param>
    /// <param name="first">Inclusive finite stored-Float32 window start.</param>
    /// <param name="last">Inclusive finite stored-Float32 window end.</param>
    /// <param name="token">Cancels partitioning, branch evaluation and publication.</param>
    /// <returns>The same destination envelope produced by the paired enclosure.</returns>
    /// <remarks>
    ///     The caller performs written-channel admission. Shared branch evaluation retains the
    ///     original reference and finite-domain checks; only optional source refinement and source/target
    ///     comparison work are omitted. Key boundaries, held samples, sanitation and matrix arithmetic
    ///     remain identical. Work is O(log N + K log K) and auxiliary storage O(K) for N retained
    ///     keys and K intersecting keys across at most three admitted tracks.
    /// </remarks>
    /// <exception cref="NotSupportedException">The authored rest or original finite arithmetic is unsupported.</exception>
    /// <exception cref="OperationCanceledException">Cancellation is requested before publication.</exception>
    internal static SceneAffineMatrixEnvelope EncloseDestination(SceneNode node,
        IReadOnlyList<SceneTransformTrack> tracks, float first, float last, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (node.LocalTrs is not { } rest)
        {
            throw new NotSupportedException("Ordinary animated hierarchy nodes require their authored TRS rest.");
        }

        var destination = new B[16];
        var pointOperands = new ModelGltfTrsPointOperands();
        var initial = true;
        foreach (var window in Windows(tracks, first, last, token))
        {
            Accumulate(rest, tracks, tracks, window.First, window.Last,
                null, destination, null, ref initial, pointOperands, token);
        }

        token.ThrowIfCancellationRequested();
        var result = pointOperands.Attach(new SceneAffineMatrixEnvelope(destination));
        token.ThrowIfCancellationRequested();
        return result;
    }

    /// <summary>Partitions identical keyed playback into boundary points and their stored-time interiors.</summary>
    /// <param name="tracks">Admitted channels with sorted stored key times.</param>
    /// <param name="first">Inclusive playback start.</param>
    /// <param name="last">Inclusive playback end.</param>
    /// <param name="token">Cancels key traversal and each yielded window.</param>
    /// <returns>Ordered disjoint windows covering every stored time in the requested interval.</returns>
    private static IEnumerable<(float First, float Last)> Windows(IReadOnlyList<SceneTransformTrack> tracks,
        float first, float last, CancellationToken token)
    {
        // A domain containing at most eight stored times can use the existing exact sampler
        // at every time. This covers the whole domain, including interior values, without a
        // continuous sine allowance that would remain nonzero after further subdivision.
        var boundedLast = first;
        for (var count = 1; count < 8 && boundedLast < last; count++)
        {
            boundedLast = MathF.BitIncrement(boundedLast);
        }

        if (boundedLast >= last)
        {
            for (var time = first; time <= last; time = MathF.BitIncrement(time))
            {
                token.ThrowIfCancellationRequested();
                yield return (time, time);
            }

            yield break;
        }

        var boundaries = new SortedSet<float> { first, last };
        foreach (var times in tracks.Select(static track => track.Times))
        {
            for (var key = Upper(times, first); key < times.Count && times[key] < last; key++)
            {
                token.ThrowIfCancellationRequested();
                boundaries.Add(times[key]);
            }
        }

        float? previous = null;
        foreach (var boundary in boundaries)
        {
            token.ThrowIfCancellationRequested();
            if (previous is { } start && MathF.BitIncrement(start) <= MathF.BitDecrement(boundary))
            {
                yield return (MathF.BitIncrement(start), MathF.BitDecrement(boundary));
            }

            yield return (boundary, boundary);
            previous = boundary;
        }
    }

    /// <summary>Merges one complete stable key branch, charging source and destination arithmetic against one reference.</summary>
    /// <param name="rest">Authored TRS values for undriven channels.</param>
    /// <param name="tracks">Borrowed original channels on the stable key branch.</param>
    /// <param name="written">Corresponding emitted channels with unchanged keys.</param>
    /// <param name="first">First included stored playback time.</param>
    /// <param name="last">Last included stored playback time.</param>
    /// <param name="source">Accumulated source images, or null when only destination evidence is retained.</param>
    /// <param name="destination">Accumulated destination local matrix images.</param>
    /// <param name="maximum">Accumulated comparison bounds, or null with an omitted source output.</param>
    /// <param name="initial">Whether this branch initializes rather than widens the accumulators.</param>
    /// <param name="pointOperands">Optional fixed-storage union of actual written operands for this destination window.</param>
    /// <param name="token">Cancels optional bounded source-matrix enumeration before merging the branch.</param>
    /// <exception cref="NotSupportedException">The original complete local proof cannot establish finite admitted arithmetic.</exception>
    /// <exception cref="OperationCanceledException">Cancellation is requested during the optional refinement.</exception>
    [SuppressMessage("Sonar", "S107", Justification =
        "The bounded accumulator keeps source and destination evidence buffers and publication state explicit; no sampler or ownership context is hidden.")]
    private static void Accumulate(SceneTrs rest, IReadOnlyList<SceneTransformTrack> tracks,
        IReadOnlyList<SceneTransformTrack> written, float first, float last, B[]? source, B[] destination,
        double[]? maximum, ref bool initial, ModelGltfTrsPointOperands? pointOperands, CancellationToken token)
    {
        var translation = Vector(Find(tracks, SceneTransformProperty.Translation), rest.Translation, first, last);
        var scale = Vector(Find(tracks, SceneTransformProperty.Scale), rest.Scale, first, last);
        var rotation = Rotation(Find(tracks, SceneTransformProperty.Rotation),
            Find(written, SceneTransformProperty.Rotation), rest.Rotation, first, last,
            out var sourceComponents, out var destinationComponents, out var rawSource);
        var matrix = ModelGltfTrsMatrixArithmetic.Matrix(rotation.Reference);
        var sourceRotation =
            ModelGltfTrsMatrixArithmetic.RotationErrors(rotation.Reference, rotation.SourceError,
                rotation.ReferenceNorm);
        var targetRotation = ModelGltfTrsMatrixArithmetic.RotationErrors(rotation.Reference, rotation.DestinationError,
            rotation.ReferenceNorm);
        var compare = source is not null && maximum is not null;
        var targetQuaternion = rotation.DestinationImages ??
                               ModelGltfHierarchyTrsImages.RotationBox(rotation.Reference, rotation.DestinationError);
        B[] sourceImages = [];
        var hasSourceImage = compare && ModelGltfHierarchyTrsImages.TryEnclose(
            rotation.SourceImages ?? ModelGltfHierarchyTrsImages.RotationBox(rotation.Reference, rotation.SourceError),
            translation.SourceImages, scale.SourceImages, out sourceImages);
        var hasTargetImage = ModelGltfHierarchyTrsImages.TryEnclose(targetQuaternion,
            translation.DestinationImages, scale.DestinationImages, out var targetImages);
        pointOperands?.Include(targetQuaternion, translation.DestinationImages, scale.DestinationImages,
            hasTargetImage);
        if (hasSourceImage && rawSource.Length == 4)
        {
            sourceImages = ModelGltfHierarchyTrsImages.RefineNormalizedSource(sourceImages, rawSource,
                translation.SourceImages, scale.SourceImages, token);
        }

        var comparison = compare
            ? WeightedComparisonErrors(Find(tracks, SceneTransformProperty.Rotation), first, last,
                scale.Reference, scale.SourceError, scale.DestinationError)
            : null;
        var componentComparison = compare
            ? ComponentComparisonErrors(rotation.Reference, rotation.ReferenceNorm,
                sourceComponents, destinationComponents, scale.Reference, scale.SourceError, scale.DestinationError)
            : null;
        if (componentComparison is not null)
        {
            if (comparison is null)
            {
                comparison = componentComparison;
            }
            else
            {
                for (var lane = 0; lane < comparison.Length; lane++)
                {
                    comparison[lane] = Math.Min(comparison[lane], componentComparison[lane]);
                }
            }
        }

        for (var row = 0; row < 3; row++)
        {
            for (var column = 0; column < 3; column++)
            {
                var lane = row * 4 + column;
                var value = matrix[lane] * scale.Reference[row];
                var sourceError = ModelGltfTrsMatrixArithmetic.ScaleError(matrix[lane], scale.Reference[row],
                    sourceRotation[lane], scale.SourceError[row]);
                var targetError = ModelGltfTrsMatrixArithmetic.ScaleError(matrix[lane], scale.Reference[row],
                    targetRotation[lane], scale.DestinationError[row]);
                Merge(lane, value, sourceError, targetError, source, destination, maximum, initial,
                    hasSourceImage ? sourceImages[lane] : null, hasTargetImage ? targetImages[lane] : null,
                    comparison?[lane]);
            }

            Merge(12 + row, translation.Reference[row], translation.SourceError[row],
                translation.DestinationError[row], source, destination, maximum, initial,
                hasSourceImage ? sourceImages[12 + row] : null, hasTargetImage ? targetImages[12 + row] : null);
        }

        if (source is not null)
        {
            source[15] = B.Exact(1);
        }

        destination[15] = B.Exact(1);
        initial = false;
    }

    /// <summary>
    ///     Builds a separate local comparison from general interpolation component evidence without changing runtime
    ///     images.
    /// </summary>
    /// <param name="reference">The original same-time normalized moving quaternion reference.</param>
    /// <param name="referenceNorm">Its already proved pointwise norm bound.</param>
    /// <param name="sourceComponents">Optional four source errors after normalization and stores.</param>
    /// <param name="destinationComponents">Optional four destination errors after conditional sanitation.</param>
    /// <param name="scale">Original common moving scale reference.</param>
    /// <param name="sourceScaleError">Unchanged source scale arithmetic bounds.</param>
    /// <param name="destinationScaleError">Unchanged destination scale arithmetic bounds.</param>
    /// <returns>Sixteen independent comparison bounds, or null preserving the original and weighted candidates.</returns>
    /// <remarks>
    ///     The source and destination matrix/scale losses remain independent. Only this branch's comparison
    ///     may use the result; original scalar errors, runtime images, finite admission and previous branch maxima
    ///     retain their existing meaning. Work and temporary storage are constant per branch.
    /// </remarks>
    private static double[]? ComponentComparisonErrors(B[] reference, double referenceNorm,
        double[] sourceComponents, double[] destinationComponents, B[] scale,
        double[] sourceScaleError, double[] destinationScaleError)
    {
        if (sourceComponents.Length != 4 || destinationComponents.Length != 4)
        {
            return null;
        }

        try
        {
            var matrix = ModelGltfTrsMatrixArithmetic.Matrix(reference);
            var source =
                ModelGltfTrsMatrixArithmetic.RotationComponentErrors(reference, sourceComponents, referenceNorm);
            var destination =
                ModelGltfTrsMatrixArithmetic.RotationComponentErrors(reference, destinationComponents, referenceNorm);
            var result = new double[16];
            for (var row = 0; row < 3; row++)
            for (var column = 0; column < 3; column++)
            {
                var lane = row * 4 + column;
                result[lane] = A.Add(
                    ModelGltfTrsMatrixArithmetic.ScaleError(matrix[lane], scale[row], source[lane],
                        sourceScaleError[row]),
                    ModelGltfTrsMatrixArithmetic.ScaleError(matrix[lane], scale[row], destination[lane],
                        destinationScaleError[row]));
                if (!double.IsFinite(result[lane]))
                {
                    return null;
                }
            }

            return result;
        }
        catch (NotSupportedException)
        {
            // Optional component arithmetic cannot revoke the original complete local proof.
            return null;
        }
    }

    /// <summary>Bounds an additional local comparison around shared stored weights without replacing either runtime envelope.</summary>
    /// <param name="track">The source rotation channel already admitted by the original local proof.</param>
    /// <param name="first">First stored time on one unchanged interpolation branch.</param>
    /// <param name="last">Last stored time on that branch.</param>
    /// <param name="scale">The same moving scale reference used by the original matrix construction.</param>
    /// <param name="sourceScaleError">Original source scale arithmetic allowances.</param>
    /// <param name="destinationScaleError">Original destination scale arithmetic allowances.</param>
    /// <returns>Independent complete per-lane comparison bounds, or null when the optional proof is unsupported.</returns>
    /// <remarks>
    ///     The original rotation, matrix, scale and finite-range checks still execute. Each returned value
    ///     bounds only this branch; it must not reduce a maximum retained from another branch. Work is logarithmic
    ///     in the retained key count plus constant matrix arithmetic; auxiliary storage is constant.
    /// </remarks>
    private static double[]? WeightedComparisonErrors(SceneTransformTrack? track, float first, float last,
        B[] scale, double[] sourceScaleError, double[] destinationScaleError)
    {
        if (track is null || track.State != SceneAnimationChannelState.Keyed ||
            track.Interpolation != SceneInterpolation.Linear || first >= last)
        {
            return null;
        }

        var upper = Upper(track.Times, first);
        if (upper == 0 || upper == track.Times.Count)
        {
            return null;
        }

        if (!ModelGltfHierarchyWeightedRotation.TryEncloseComponents((track.Times[upper - 1], track.Times[upper]),
                (first, last), Read(track.Values, upper - 1), Read(track.Values, upper),
                out var reference, out var sourceError, out var destinationError,
                out var sourceComponents, out var destinationComponents))
        {
            return null;
        }

        try
        {
            var matrix = ModelGltfTrsMatrixArithmetic.Matrix(reference);
            var source = ModelGltfTrsMatrixArithmetic.RotationErrors(reference, sourceError, 1);
            var destination = ModelGltfTrsMatrixArithmetic.RotationErrors(reference, destinationError, 1);
            RefineRotationComponents(reference, sourceComponents, source);
            RefineRotationComponents(reference, destinationComponents, destination);
            var result = new double[16];
            for (var row = 0; row < 3; row++)
            for (var column = 0; column < 3; column++)
            {
                var lane = row * 4 + column;
                result[lane] = A.Add(
                    ModelGltfTrsMatrixArithmetic.ScaleError(matrix[lane], scale[row], source[lane],
                        sourceScaleError[row]),
                    ModelGltfTrsMatrixArithmetic.ScaleError(matrix[lane], scale[row], destination[lane],
                        destinationScaleError[row]));
            }

            return result;
        }
        catch (NotSupportedException)
        {
            // Optional comparison arithmetic cannot revoke the original complete local proof.
            return null;
        }
    }

    /// <summary>Intersects optional component evidence only after the complete Euclidean matrix proof has succeeded.</summary>
    /// <param name="reference">The already admitted pointwise unit moving quaternion reference.</param>
    /// <param name="components">Optional independent quaternion component errors.</param>
    /// <param name="errors">Existing complete matrix lane bounds, refined in place when supported.</param>
    private static void RefineRotationComponents(B[] reference, double[] components, double[] errors)
    {
        if (components.Length != 4)
        {
            return;
        }

        try
        {
            var candidate = ModelGltfTrsMatrixArithmetic.RotationComponentErrors(reference, components, 1);
            for (var lane = 0; lane < errors.Length; lane++)
            {
                errors[lane] = Math.Min(errors[lane], candidate[lane]);
            }
        }
        catch (NotSupportedException)
        {
            // Optional component evidence never revokes the complete original admission or comparison.
        }
    }

    /// <summary>Retains a common moving vector reference and separate binary64/source-store and binary32 destination errors.</summary>
    private static (B[] Reference, double[] SourceError, double[] DestinationError,
        B[] SourceImages, B[] DestinationImages) Vector(
            SceneTransformTrack? track, Vector3 rest, float first, float last)
    {
        var source = SceneTrsSourceChannels.Vector(track, rest, first, last, false);
        var values = source.Reference;
        var sourceErrors = source.Errors;
        var targetErrors = new double[3];
        if (track is null || track.State == SceneAnimationChannelState.Constant)
        {
            return (values, sourceErrors, targetErrors, source.Images, source.Images);
        }

        var upper = Upper(track.Times, first);
        var lower = Math.Max(0, upper - 1);
        if (upper == 0 || upper == track.Times.Count || track.Interpolation == SceneInterpolation.Step)
        {
            return (values, sourceErrors, targetErrors, source.Images, source.Images);
        }

        var fractionError = A.FractionError(track.Times[lower], track.Times[upper]);
        var sourceImages = source.Images;
        var targetImages = new B[3];
        for (var lane = 0; lane < 3; lane++)
        {
            var a = track.Values[lower * 3 + lane];
            var b = track.Values[upper * 3 + lane];
            targetErrors[lane] = VectorError(a, b, fractionError);
            targetImages[lane] = values[lane] + B.Around(0, targetErrors[lane]);
            // Preserve the original arithmetic and finite-domain checks before refining a narrow window.
            // Whole-segment roundoff floors need not survive when all stored results lie in a smaller image.
            if (sourceImages[lane].Magnitude() <= float.MaxValue && targetImages[lane].Magnitude() <= float.MaxValue &&
                ModelGltfHierarchyVectorImages.TryImages((track.Times[lower], track.Times[upper]),
                    (first, last), (a, b), out var sourceImage, out var targetImage))
            {
                sourceImages[lane] = Intersect(sourceImages[lane], sourceImage);
                targetImages[lane] = Intersect(targetImages[lane], targetImage);
                sourceErrors[lane] = Math.Min(sourceErrors[lane], (sourceImages[lane] - values[lane]).Magnitude());
                targetErrors[lane] = Math.Min(targetErrors[lane], (targetImages[lane] - values[lane]).Magnitude());
            }
        }

        return (values, sourceErrors, targetErrors, sourceImages, targetImages);
    }

    /// <summary>Encloses both weighted and difference-form binary32 Lerp with one shared rounded time fraction.</summary>
    private static double VectorError(float first, float last, double fractionError)
    {
        return SceneTrsVectorBounds.DestinationError(first, last, fractionError);
    }

    /// <summary>Handles actual held/key-point execution separately from continuous ordinary rotation spans.</summary>
    /// <param name="track">Original rotation channel, or null for the authored rest rotation.</param>
    /// <param name="written">The unchanged emitted rotation channel, when driven.</param>
    /// <param name="rest">Authored undriven rotation.</param>
    /// <param name="first">First stored time on this stable branch.</param>
    /// <param name="last">Last stored time on the same branch.</param>
    /// <param name="sourceComponents">Optional general-interpolation component errors; held branches leave this empty.</param>
    /// <param name="destinationComponents">Corresponding optional destination sanitation errors.</param>
    /// <param name="rawSource">Optional admitted source samples before normalization; empty for held or unsupported images.</param>
    /// <returns>The original reference-relative scalar evidence and independently enclosed runtime images.</returns>
    [SuppressMessage("Sonar", "S1244", Justification =
        "Only identical stored seconds identify a singleton execution; approximate equality could discard a real interpolation interval.")]
    [SuppressMessage("Sonar", "S107", Justification =
        "Separate source and destination component evidence plus the admitted raw source box retain their distinct arithmetic premises.")]
    private static (B[] Reference, double SourceError, double DestinationError, double ReferenceNorm,
        B[]? SourceImages, B[]? DestinationImages) Rotation(
            SceneTransformTrack? track, SceneTransformTrack? written, Quaternion rest, float first, float last,
            out double[] sourceComponents, out double[] destinationComponents, out B[] rawSource)
    {
        sourceComponents = destinationComponents = [];
        rawSource = [];
        if (track is null)
        {
            return ModelGltfHierarchyTrsRotation.Held(rest, rest, false);
        }

        if (written is null)
        {
            throw new NotSupportedException("An ordinary source rotation has no emitted channel.");
        }

        var upper = Upper(track.Times, first);
        if (first.Equals(last) || track.State == SceneAnimationChannelState.Constant ||
            track.Interpolation == SceneInterpolation.Step || upper == 0 || upper == track.Times.Count)
        {
            return ModelGltfHierarchyTrsRotation.Held(ReadSample(track, first, false), ReadSample(written, first, true),
                true);
        }

        var lower = upper - 1;
        var amount = Fraction(track.Times[lower], track.Times[upper], first, last);
        var error = A.FractionError(track.Times[lower], track.Times[upper]);
        var firstKey = Read(track.Values, lower);
        var lastKey = Read(track.Values, upper);
        var result = ModelGltfHierarchyTrsRotation.Linear(firstKey, lastKey, amount, error,
            out sourceComponents, out destinationComponents);
        // Keep the original profile and finite-domain admission before refining the actual stored images.
        // In particular, a narrow interpolation interval is not a held sample, and equal envelopes do
        // not establish equal source/destination fractions or normalization results.
        if (ModelGltfHierarchyRotationImages.TryEncloseWithRaw((track.Times[lower], track.Times[upper]),
                (first, last), firstKey, lastKey, out var sourceImages, out var destinationImages, out rawSource))
        {
            return (result.Reference, result.SourceError, result.DestinationError, result.ReferenceNorm,
                sourceImages, destinationImages);
        }

        return result;
    }

    /// <summary>Executes an exactly specified held or singleton-time raw sample, before each consumer's normalization.</summary>
    private static Quaternion ReadSample(SceneTransformTrack track, float seconds, bool destination)
    {
        return SceneTrsSourceChannels.SampleRotation(track, seconds, destination);
    }

    /// <summary>Constructs an outward exact-time fraction; no playback-clock conversion is inferred.</summary>
    private static B Fraction(float firstKey, float lastKey, float first, float last)
    {
        return SceneTrsSourceChannels.Fraction(firstKey, lastKey, first, last);
    }

    /// <summary>Finds the exact first later key; STEP ownership and endpoint holds match both retained samplers.</summary>
    private static int Upper(IReadOnlyList<float> times, float seconds)
    {
        return SceneTrsSourceChannels.Upper(times, seconds);
    }

    /// <summary>Reads one raw retained XYZW key without normalization or sign changes.</summary>
    private static Quaternion Read(IReadOnlyList<float> values, int key)
    {
        return SceneTrsSourceChannels.ReadRotationKey(values, key);
    }

    /// <summary>Finds the unique driven component already checked during phase preparation.</summary>
    private static SceneTransformTrack? Find(IReadOnlyList<SceneTransformTrack> tracks, SceneTransformProperty property)
    {
        return tracks.FirstOrDefault(track => track.Property == property);
    }

    /// <summary>Publishes one affine lane while preserving moving-reference correlation in its local error.</summary>
    /// <param name="lane">Row-major affine component index.</param>
    /// <param name="reference">Original common moving reference for this branch.</param>
    /// <param name="sourceError">Original source deviation from that reference.</param>
    /// <param name="targetError">Original destination deviation from that reference.</param>
    /// <param name="source">Receives the union of admitted source runtime images.</param>
    /// <param name="destination">Receives the corresponding destination image union.</param>
    /// <param name="maximum">Retains complete comparison bounds across all earlier branches.</param>
    /// <param name="initial">Whether this is the first branch admitted into the image arrays.</param>
    /// <param name="sourceImage">An optional independently proved image of the same source operation.</param>
    /// <param name="destinationImage">An optional independently proved image of the same destination operation.</param>
    /// <param name="comparisonError">An optional complete comparison bound for this branch only.</param>
    /// <exception cref="NotSupportedException">An original runtime range cannot remain finite Float32.</exception>
    [SuppressMessage("Sonar", "S107", Justification =
        "Separate reference, source error, destination error and output buffers preserve the proof's error domains explicitly.")]
    private static void Merge(int lane, B reference, double sourceError, double targetError, B[]? source,
        B[] destination, double[]? maximum, bool initial, B? sourceImage, B? destinationImage,
        double? comparisonError = null)
    {
        var a = sourceError == 0 ? reference : reference + B.Around(0, sourceError);
        var b = targetError == 0 ? reference : reference + B.Around(0, targetError);
        if (a.Magnitude() > float.MaxValue || b.Magnitude() > float.MaxValue)
        {
            throw new NotSupportedException("An ordinary animated local matrix may leave finite binary32.");
        }

        // Each optional image encloses the same executed local lane. Intersect only after the original
        // finite admission; keep earlier branch maxima separate from this branch's refined evidence.
        b = Intersect(b, destinationImage);
        destination[lane] = initial
            ? b
            : ModelGltfHierarchyTrsRotation.Hull(Math.Min(destination[lane].Low, b.Low),
                Math.Max(destination[lane].High, b.High));
        if (source is null || maximum is null)
        {
            return;
        }

        a = Intersect(a, sourceImage);
        var error = A.Add(sourceError, targetError);
        if (sourceImage is not null || destinationImage is not null)
        {
            error = Math.Min(error, (b - a).Magnitude());
        }

        if (comparisonError is { } compared && double.IsFinite(compared) && compared >= 0)
        {
            error = Math.Min(error, compared);
        }

        source[lane] = initial
            ? a
            : ModelGltfHierarchyTrsRotation.Hull(Math.Min(source[lane].Low, a.Low),
                Math.Max(source[lane].High, a.High));
        maximum[lane] = Math.Max(maximum[lane], error);
    }

    /// <summary>Retains a tighter qualified image while preserving the original proof on contradictory optional evidence.</summary>
    /// <param name="original">The complete already-admitted runtime envelope.</param>
    /// <param name="candidate">An independently proved image of the same operation, if available.</param>
    /// <returns>The intersection, or the original envelope when the optional image cannot refine it.</returns>
    private static B Intersect(B original, B? candidate)
    {
        if (candidate is not { } image)
        {
            return original;
        }

        var low = Math.Max(original.Low, image.Low);
        var high = Math.Min(original.High, image.High);
        return low <= high ? B.FromBounds(low, high) : original;
    }
}
