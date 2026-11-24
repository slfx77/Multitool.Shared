// SPDX-License-Identifier: 0BSD

using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Bound = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;

namespace Slfx77.Multitool.Media.Models;

/// <summary>
///     Certifies animated two-TRS helpers against retained matrix chords, preserving their separate source-evidence
///     status.
/// </summary>
/// <remarks>
///     Refinement factors the retained matrix chord, not the native source curve. Candidate sample refinement
///     requires new native keys and a complete independent source-world comparison. Original controls and
///     all prior error terms remain owned by the result. Unproved endpoint reconstruction or factor continuity,
///     Float32 time exhaustion and bounded work/memory exhaustion explicitly refuse the whole conversion.
/// </remarks>
internal static class ModelGltfAnimatedAffineConversion
{
    /// <summary>The normalized endpoint-storage allowance and the certified-chord path's interpolation allowance.</summary>
    internal const double MaximumNormalizedFactorError = 1e-6;

    /// <summary>The maximum original or derived key count.</summary>
    internal const int MaximumKeys = SceneGranny1SrtComponentConversion.MaximumKeys;

    /// <summary>The original source, retained local result and new helper buffers share this working allowance.</summary>
    internal const long MaximumWorkingBytes = SceneGranny1SrtComponentConversion.MaximumWorkingBytes;

    /// <summary>Preserves each source interval's policy and separately certifies emitted factor storage and interpolation.</summary>
    /// <param name="source">A completed immutable analytic local conversion, not caller-supplied sampled fitting keys.</param>
    /// <param name="token">Cancels before factorization, refinement and publication.</param>
    /// <returns>Owned source-time keys and child/parent factor enclosures with separate prior and new bounds.</returns>
    /// <exception cref="NotSupportedException">Finite bounded factoring or the independent local allowance cannot be proven.</exception>
    /// <exception cref="OperationCanceledException">No partial result is returned after cancellation.</exception>
    internal static ModelGltfAnimatedAffineResult Lower(SceneGranny1SrtComponentConversionResult source,
        CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(source);
        return Lower(ModelGltfAnimatedAffineInput.Unchanged(source), token);
    }

    /// <summary>Factors owned output-time chords, retaining qualified source evidence only when the input supplies it.</summary>
    /// <param name="source">Immutable chord buffers with explicit certified or candidate origin.</param>
    /// <param name="token">Cancels budget scans, adaptive factoring and result publication.</param>
    /// <returns>Owned helper buffers and chord-relative factor evidence; candidate source-inclusive bounds remain absent.</returns>
    /// <exception cref="NotSupportedException">
    ///     Shape, evidence kind, working limits or finite factor accuracy cannot be
    ///     admitted.
    /// </exception>
    internal static ModelGltfAnimatedAffineResult Lower(ModelGltfAnimatedAffineInput source, CancellationToken token)
    {
        return Lower(source, 0, token);
    }

    /// <summary>Factors candidate or certified chords while reserving other live plan buffers from the same working allowance.</summary>
    /// <param name="source">The immutable chord owner.</param>
    /// <param name="token">Cancels conversion and publication.</param>
    /// <param name="retainedBytes">Conservatively charged live buffers retained by the caller throughout this conversion.</param>
    /// <returns>Complete factors whose working storage fits beside the caller's retained buffers.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The retained reservation is negative.</exception>
    /// <exception cref="NotSupportedException">
    ///     The combined input, retained and growing conversion buffers exceed the
    ///     allowance.
    /// </exception>
    internal static ModelGltfAnimatedAffineResult Lower(ModelGltfAnimatedAffineInput source, long retainedBytes,
        CancellationToken token)
    {
        return Lower(source, retainedBytes, null, token);
    }

    /// <summary>Charges actual retained-input visits and adaptive attempts to a persistent caller budget before work.</summary>
    /// <param name="source">The immutable chord owner.</param>
    /// <param name="token">Cancels all bounded stages.</param>
    /// <param name="retainedBytes">Other live plan buffers charged against the same allowance.</param>
    /// <param name="chargeWork">Optional persistent accounting; callback failures do not publish factors or roll back charges.</param>
    /// <returns>Complete independently owned helper factors.</returns>
    internal static ModelGltfAnimatedAffineResult Lower(ModelGltfAnimatedAffineInput source, long retainedBytes,
        Action<int>? chargeWork, CancellationToken token)
    {
        var inputBytes = PrepareInput(source, retainedBytes, chargeWork, token);
        var attempts = 0;
        return LowerChords(source, inputBytes, chargeWork, ref attempts, token);
    }

    /// <summary>Proposes native-sample TRS keys while leaving their intermediate motion to the original-native geometry proof.</summary>
    /// <param name="source">Raw Granny 2 samples with no source-to-chord certificate.</param>
    /// <param name="token">Cancels preparation and complete candidate publication.</param>
    /// <returns>Finite candidate factors retaining their actual chord-deviation bounds, never source-qualified evidence.</returns>
    internal static ModelGltfAnimatedAffineResult LowerNativeCandidate(ModelGltfAnimatedAffineInput source,
        CancellationToken token)
    {
        return LowerNativeCandidate(source, 0, null, token);
    }

    /// <summary>Prefers native endpoint factors without fitting an unqualified matrix chord's artificial interior shear.</summary>
    /// <param name="source">
    ///     Raw native samples, or sampled Granny 1 keys; qualified sources must use
    ///     <see cref="Lower(ModelGltfAnimatedAffineInput, CancellationToken)" />.
    /// </param>
    /// <param name="retainedBytes">Other live plan buffers reserved throughout preparation.</param>
    /// <param name="chargeWork">Persistent work accounting, including unsuccessful candidate work.</param>
    /// <param name="token">Cancels before allocation, each endpoint and publication.</param>
    /// <returns>Candidate-only factors, falling back to the existing chord fitter when a native endpoint needs shear.</returns>
    /// <exception cref="ArgumentException">The input is not an unqualified candidate.</exception>
    /// <exception cref="NotSupportedException">The unchanged memory/work domain or fallback factorization cannot be admitted.</exception>
    /// <remarks>
    ///     Each native sample still satisfies the existing endpoint reconstruction allowance. Intermediate
    ///     chord deviations are retained in full, even above that allowance: the chord is not the native source.
    ///     Only the saved file's measurement states the written geometry. Failed attempts
    ///     release their buffers and retain both the shared work charges and local attempt counter before fallback.
    /// </remarks>
    internal static ModelGltfAnimatedAffineResult LowerNativeCandidate(ModelGltfAnimatedAffineInput source,
        long retainedBytes, Action<int>? chargeWork, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(source);
        if (!source.IsCandidate || source.HasSourceEvidence)
        {
            throw new ArgumentException("Native candidate factors require an unqualified candidate source.",
                nameof(source));
        }

        var inputBytes = PrepareInput(source, retainedBytes, chargeWork, token);
        var attempts = 0;
        return NativeSampleFactors(source, inputBytes, chargeWork, ref attempts, token) ??
               LowerChords(source, inputBytes, chargeWork, ref attempts, token);
    }

    /// <summary>Admits the same source shape and shared storage reservation for either factor proposal path.</summary>
    /// <param name="source">Immutable typed chord owner.</param>
    /// <param name="retainedBytes">Other live storage.</param>
    /// <param name="chargeWork">Persistent source-visit accounting.</param>
    /// <param name="token">Cancels input admission.</param>
    /// <returns>The complete input and caller-retained byte reservation.</returns>
    private static long PrepareInput(ModelGltfAnimatedAffineInput source, long retainedBytes,
        Action<int>? chargeWork, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(source);
        ArgumentOutOfRangeException.ThrowIfNegative(retainedBytes);
        if (retainedBytes > MaximumWorkingBytes)
        {
            throw new NotSupportedException("Retained affine plan buffers exceed the 128 MiB working allowance.");
        }

        chargeWork?.Invoke(source.Segments.Count);
        token.ThrowIfCancellationRequested();
        var inputBytes = checked(InputBytes(source, token) + retainedBytes);
        CheckBudget(inputBytes, 2);
        return inputBytes;
    }

    /// <summary>Retains the certified-chord single-TRS attempt and complete SVD fallback under one attempt counter.</summary>
    /// <param name="source">Original chord owner and its separate source-evidence kind.</param>
    /// <param name="inputBytes">Already admitted input and retained storage.</param>
    /// <param name="chargeWork">Persistent work accounting across both families.</param>
    /// <param name="attempts">Shared adaptive-attempt count, including any prior candidate attempt.</param>
    /// <param name="token">Cancels before complete factors are returned.</param>
    /// <returns>Factors satisfying the existing complete-chord admission rules.</returns>
    private static ModelGltfAnimatedAffineResult LowerChords(ModelGltfAnimatedAffineInput source, long inputBytes,
        Action<int>? chargeWork, ref int attempts, CancellationToken token)
    {
        // Native matrices can be ordinary TRS despite tiny stored nonorthogonality. Prefer one
        // parent TRS with an exact identity child, but retain that mode for the whole attempt.
        // Every interval is still certified. A rejected attempt retains all work charges and
        // releases its provisional buffers before the unchanged SVD fallback allocates others.
        if (source.IsCandidate &&
            LowerCore(source, inputBytes, chargeWork, true, ref attempts, token) is { } single)
        {
            return single;
        }

        return LowerCore(source, inputBytes, chargeWork, false, ref attempts, token)!;
    }

    /// <summary>Factors only retained native sample times, preserving every finite full-chord error as unqualified evidence.</summary>
    /// <param name="source">Original raw candidate owner.</param>
    /// <param name="inputBytes">Admitted live input reservation.</param>
    /// <param name="chargeWork">Persistent work accounting.</param>
    /// <param name="attempts">Shared bounded attempt counter.</param>
    /// <param name="token">Cancels each native sample and publication.</param>
    /// <returns>A complete single-TRS candidate, or null after a representation failure; resource failures propagate.</returns>
    private static ModelGltfAnimatedAffineResult? NativeSampleFactors(ModelGltfAnimatedAffineInput source,
        long inputBytes, Action<int>? chargeWork, ref int attempts, CancellationToken token)
    {
        CheckBudget(inputBytes, checked(source.Times.Count + 2));
        chargeWork?.Invoke(1);
        token.ThrowIfCancellationRequested();
        var first = Point(source, 0, source.Times[0], null, true);
        if (first is null)
        {
            return null;
        }

        var firstBound = PointBound(source, first, true);
        if (firstBound is null)
        {
            return null;
        }

        var times = new float[source.Times.Count];
        var children = new SceneTrs[times.Length];
        var parents = new SceneTrs[times.Length];
        var segments = new ModelGltfAnimatedAffineSegment[source.Segments.Count];
        times[0] = first.Seconds;
        children[0] = first.Child;
        parents[0] = first.Parent;
        var previous = first;
        for (var index = 0; index < segments.Length; index++)
        {
            token.ThrowIfCancellationRequested();
            if (++attempts > 2 * MaximumKeys)
            {
                throw new NotSupportedException(
                    "Animated affine conversion exceeded its bounded factorization work allowance.");
            }

            chargeWork?.Invoke(1);
            token.ThrowIfCancellationRequested();
            var next = Point(source, index, source.Times[index + 1], previous, true);
            if (next is null)
            {
                return null;
            }

            var original = source.Segments[index];
            if (!ModelGltfAnimatedAffineCertificate.TryBound(previous, next, false,
                    out var error, out var child, out var parent))
            {
                return null;
            }

            segments[index] = new ModelGltfAnimatedAffineSegment(previous.Seconds, next.Seconds,
                original.SourceSegmentIndex, original.Interpolation, 0, 0, 0, error,
                original.ReferenceMagnitude, child, parent, false);
            times[index + 1] = next.Seconds;
            children[index + 1] = next.Child;
            parents[index + 1] = next.Parent;
            previous = next;
        }

        chargeWork?.Invoke(times.Length);
        token.ThrowIfCancellationRequested();
        return new ModelGltfAnimatedAffineResult(source, times, children, parents, firstBound, segments);
    }

    /// <summary>Uses one factor family throughout a complete adaptive attempt, with shared bounded work accounting.</summary>
    /// <param name="source">The unchanged matrix chords and source-evidence owner.</param>
    /// <param name="inputBytes">Already admitted input and caller-retained storage.</param>
    /// <param name="chargeWork">Persistent callback, including work from an abandoned optional attempt.</param>
    /// <param name="singleTrs">Keeps every child exactly identity; false uses the original aligned SVD.</param>
    /// <param name="attempts">Shared adaptive-attempt count, never reset by fallback.</param>
    /// <param name="token">Cancels both candidate families before completed publication.</param>
    /// <returns>Complete factors, or null when the optional family cannot certify a local endpoint or interval.</returns>
    /// <remarks>
    ///     Resource and callback failures propagate unchanged. Only an optional representation failure
    ///     returns null. No candidate sample establishes source evidence, and no partial factors survive fallback.
    /// </remarks>
    private static ModelGltfAnimatedAffineResult? LowerCore(ModelGltfAnimatedAffineInput source, long inputBytes,
        Action<int>? chargeWork, bool singleTrs, ref int attempts, CancellationToken token)
    {
        chargeWork?.Invoke(1);
        token.ThrowIfCancellationRequested();
        var first = Point(source, 0, source.Times[0], null, singleTrs);
        if (first is null)
        {
            return null;
        }

        var firstBound = PointBound(source, first, singleTrs);
        if (firstBound is null)
        {
            return null;
        }

        var keys = new List<ModelGltfAnimatedAffineEndpoint> { first };
        var segments = new List<ModelGltfAnimatedAffineSegment>();
        var pending = new Stack<float>();
        for (var sourceIndex = 0; sourceIndex < source.Segments.Count; sourceIndex++)
        {
            var original = source.Segments[sourceIndex];
            pending.Push(source.Times[sourceIndex + 1]);
            while (pending.TryPop(out var stop))
            {
                token.ThrowIfCancellationRequested();
                if (++attempts > 2 * MaximumKeys)
                {
                    throw new NotSupportedException(
                        "Animated affine conversion exceeded its bounded factorization work allowance.");
                }

                CheckBudget(inputBytes, checked(keys.Count + pending.Count + 2));
                chargeWork?.Invoke(1);
                token.ThrowIfCancellationRequested();
                var start = keys[^1];
                var end = Point(source, sourceIndex, stop, start, singleTrs);
                if (end is null)
                {
                    return null;
                }

                if (TryAdmit(original, start, end, out var error, out var child, out var parent))
                {
                    if (keys.Count >= MaximumKeys)
                    {
                        throw new NotSupportedException("Animated affine conversion exceeded 65,536 derived keys.");
                    }

                    segments.Add(new ModelGltfAnimatedAffineSegment(start.Seconds, stop, original.SourceSegmentIndex,
                        original.Interpolation,
                        original.HasSourceEvidence ? original.MaximumAbsoluteComponentError : 0,
                        original.HasSourceEvidence ? original.MaximumAbsoluteBridgeError : 0,
                        original.HasSourceEvidence ? original.MaximumBoundaryShiftSeconds : 0,
                        error, original.ReferenceMagnitude, child, parent, original.HasSourceEvidence));
                    keys.Add(end);
                    continue;
                }

                if (original.IsSelectorBridge || original.LinearBridge)
                {
                    if (singleTrs)
                    {
                        return null;
                    }

                    throw new NotSupportedException(
                        "An animated affine selector endpoint exceeds the stored-factor allowance.");
                }

                var middle = (float)(((double)start.Seconds + stop) * .5);
                if (!(middle > start.Seconds && middle < stop))
                {
                    if (singleTrs)
                    {
                        return null;
                    }

                    throw new NotSupportedException(string.Create(CultureInfo.InvariantCulture,
                        $"Animated affine factor continuity cannot be certified at Float32 time resolution: segment {sourceIndex}, [{start.Seconds:R}, {stop:R}], factor error {error:R}, limit {(Bound.Exact(MaximumNormalizedFactorError) * Bound.Exact(original.ReferenceMagnitude)).Low:R}, endpoint errors [{start.MaximumError:R}, {end.MaximumError:R}]."));
                }

                pending.Push(stop);
                pending.Push(middle);
            }
        }

        token.ThrowIfCancellationRequested();
        chargeWork?.Invoke(keys.Count);
        token.ThrowIfCancellationRequested();
        var times = new float[keys.Count];
        var children = new SceneTrs[keys.Count];
        var parents = new SceneTrs[keys.Count];
        for (var index = 0; index < keys.Count; index++)
        {
            token.ThrowIfCancellationRequested();
            times[index] = keys[index].Seconds;
            children[index] = keys[index].Child;
            parents[index] = keys[index].Parent;
        }

        token.ThrowIfCancellationRequested();
        return new ModelGltfAnimatedAffineResult(source, times, children, parents, firstBound, segments.ToArray());
    }

    /// <summary>Applies the unchanged endpoint/curvature allowance and original selector policy to either factor family.</summary>
    private static bool TryAdmit(ModelGltfAnimatedAffineInputSegment original, ModelGltfAnimatedAffineEndpoint start,
        ModelGltfAnimatedAffineEndpoint end, out double error, out Bound[] child, out Bound[] parent)
    {
        var bounded = original.LinearBridge
            ? ModelGltfAnimatedAffineCertificate.TryBoundBridge(start, end, out error, out child, out parent)
            : ModelGltfAnimatedAffineCertificate.TryBound(start, end, original.IsSelectorBridge,
                out error, out child, out parent);
        var limit = Bound.Exact(MaximumNormalizedFactorError) * Bound.Exact(original.ReferenceMagnitude);
        return bounded && (original.LinearBridge || error <= limit.Low);
    }

    /// <summary>Factors one chord position without changing the selected family or its reconstruction allowance.</summary>
    /// <param name="source">The retained original matrix chords.</param>
    /// <param name="segment">Containing chord index.</param>
    /// <param name="seconds">Exact stored output time.</param>
    /// <param name="previous">Prior SVD endpoint for axis alignment.</param>
    /// <param name="singleTrs">Whether to require one TRS parent and an exact identity child.</param>
    /// <returns>An independently checked endpoint, or null only when the optional single-TRS representation fails.</returns>
    private static ModelGltfAnimatedAffineEndpoint? Point(ModelGltfAnimatedAffineInput source,
        int segment, float seconds, ModelGltfAnimatedAffineEndpoint? previous, bool singleTrs)
    {
        var reference = Reference(source, segment, seconds);
        var matrix = StoredMatrix(reference);
        SceneTrs child;
        SceneTrs parent;
        if (singleTrs)
        {
            if (!ModelGltfSingleTrsFactorization.TryFactor(matrix, out parent))
            {
                return null;
            }

            child = new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One);
            // SVD axis permutations must not reintroduce a rotated child in this family.
        }
        else
        {
            if (!ModelGltfAffineFactorization.TryFactorAnimated(matrix, out child, out parent, out _))
            {
                throw new NotSupportedException(string.Create(CultureInfo.InvariantCulture,
                    $"Animated affine endpoint {seconds:R} has no finite rank-completed two-TRS factorization."));
            }

            if (previous is not null)
            {
                (child, parent) = ModelGltfAnimatedAffineAlignment.Align(child, parent, previous);
            }
        }

        var error = ModelGltfAnimatedAffineCertificate.EndpointError(child, parent, reference);
        if (singleTrs)
        {
            var magnitude = source.Segments.Count == 0 ? source.Magnitude : source.Segments[segment].ReferenceMagnitude;
            if (!double.IsFinite(error) ||
                error > (Bound.Exact(MaximumNormalizedFactorError) * Bound.Exact(magnitude)).Low)
            {
                return null;
            }
        }

        if (!double.IsFinite(error))
        {
            throw new NotSupportedException("Animated affine endpoint reconstruction is not finite.");
        }

        return new ModelGltfAnimatedAffineEndpoint(seconds, child, parent, reference, error);
    }

    /// <summary>Rounds only a derived candidate value; the complete outward reference remains separately certified.</summary>
    private static Matrix4x4 StoredMatrix(ReadOnlySpan<Bound> reference)
    {
        var matrix = new Matrix4x4();
        for (var row = 0; row < 4; row++)
        for (var column = 0; column < 4; column++)
        {
            matrix[row, column] = (float)reference[row * 4 + column].Center();
        }

        return matrix;
    }

    /// <summary>
    ///     Evaluates the retained piecewise matrix chord with outward real arithmetic, independently of source
    ///     qualification.
    /// </summary>
    [SuppressMessage("Major Code Smell", "S1244", Justification =
        "Exact retained Float32 knot identity selects the original endpoint rather than a recomputed interval.")]
    private static Bound[] Reference(ModelGltfAnimatedAffineInput source, int segment, float seconds)
    {
        var result = new Bound[16];
        var first = source.Times[segment];
        var last = source.Times.Count == 1 ? first : source.Times[segment + 1];
        var key = seconds == last && source.Times.Count > 1 ? segment + 1 : segment;
        if (seconds == first || seconds == last)
        {
            for (var lane = 0; lane < 16; lane++)
            {
                result[lane] = Bound.Exact(source.Values[key * 16 + lane]);
            }

            return result;
        }

        var u = (Bound.Exact(seconds) - Bound.Exact(first)) / (Bound.Exact(last) - Bound.Exact(first));
        for (var lane = 0; lane < 16; lane++)
        {
            var a = Bound.Exact(source.Values[segment * 16 + lane]);
            var b = Bound.Exact(source.Values[(segment + 1) * 16 + lane]);
            result[lane] = a + (b - a) * u;
        }

        return result;
    }

    /// <summary>Retains finite first-point evidence, or declines the optional family without publishing a partial result.</summary>
    private static ModelGltfAnimatedAffineSegment? PointBound(ModelGltfAnimatedAffineInput source,
        ModelGltfAnimatedAffineEndpoint first, bool singleTrs)
    {
        if (!ModelGltfAnimatedAffineCertificate.TryBound(first, first, true, out var error, out var child,
                out var parent) ||
            error > (Bound.Exact(MaximumNormalizedFactorError) * Bound.Exact(source.Magnitude)).Low)
        {
            if (singleTrs)
            {
                return null;
            }

            throw new NotSupportedException("The first animated affine endpoint exceeds the stored-factor allowance.");
        }

        return new ModelGltfAnimatedAffineSegment(first.Seconds, first.Seconds, -1, SceneInterpolation.Step,
            source.HasSourceEvidence ? source.MaximumAbsoluteComponentError : 0,
            0, 0, error, source.Magnitude, child, parent, source.HasSourceEvidence);
    }

    /// <summary>Charges both retained converter evidence and all original raw source controls.</summary>
    /// <param name="source">Complete retained input and optional prior source certificate.</param>
    /// <param name="token">Cancels each segment-evidence check.</param>
    /// <returns>Conservative retained input bytes before allocating factorization workspaces.</returns>
    /// <exception cref="NotSupportedException">Key shape or segment evidence conflicts with the input's declared origin.</exception>
    private static long InputBytes(ModelGltfAnimatedAffineInput source, CancellationToken token)
    {
        if (source.Times.Count == 0 || source.Times.Count > MaximumKeys ||
            source.Values.Count != checked(16 * source.Times.Count) || source.Segments.Count != source.Times.Count - 1)
        {
            throw new NotSupportedException(
                "Animated affine conversion requires a bounded complete local converter result.");
        }

        var bytes = checked(4096L + source.Times.Count * (sizeof(float) * 17L + 256));
        if (source.GrannySource is { } granny)
        {
            bytes += CurveBytes(granny.Source.Translation) + CurveBytes(granny.Source.Rotation);
            foreach (var row in granny.Source.ScaleRows)
            {
                bytes += CurveBytes(row);
            }

            if (!ReferenceEquals(source.Times, granny.Times))
            {
                bytes = checked(bytes + granny.Times.Count * (sizeof(float) * 17L + 256));
            }
        }
        else if (source.CandidateSource?.Granny2Srt is { } candidate)
        {
            bytes = checked(bytes + CurveBytes(candidate.Translation) + CurveBytes(candidate.Rotation));
            foreach (var row in candidate.ScaleRows)
            {
                bytes = checked(bytes + CurveBytes(row));
            }
        }
        else if (source.CandidateSource?.GrannySrt is { } sampled)
        {
            // The sampled conversion's own keys stay owned beside the input when retiming copied them.
            bytes = checked(bytes + CurveBytes(sampled.Translation) + CurveBytes(sampled.Rotation));
            foreach (var row in sampled.ScaleRows)
            {
                bytes = checked(bytes + CurveBytes(row));
            }

            if (source.Granny1Samples is { } keys && !ReferenceEquals(source.Times, keys.Times))
            {
                bytes = checked(bytes + keys.Times.Count * (sizeof(float) * 17L + 256));
            }
        }
        else
        {
            bytes = checked(bytes + 256 + sizeof(float) * 17L);
        }

        foreach (var segment in source.Segments)
        {
            token.ThrowIfCancellationRequested();
            if (segment.HasSourceEvidence != source.HasSourceEvidence ||
                (!segment.HasSourceEvidence && segment.LinearBridge))
            {
                throw new NotSupportedException(
                    "Affine chord source evidence is inconsistent with its retained input kind.");
            }
        }

        return bytes;
    }

    /// <summary>Counts the complete immutable numeric source domain, including controls outside the converted window.</summary>
    private static long CurveBytes(SceneGrannyCurve? curve)
    {
        return curve is null
            ? 0
            : checked(256L + sizeof(float) * ((long)curve.Times.Count + curve.ControlPoints.Count));
    }

    /// <summary>Reserves endpoint/reference objects, both matrix envelopes, growing collections and final publication buffers.</summary>
    private static void CheckBudget(long inputBytes, int retainedKeys)
    {
        if (checked(inputBytes + 2048L * retainedKeys + 64 * 1024) > MaximumWorkingBytes)
        {
            throw new NotSupportedException("Animated affine conversion exceeded its 128 MiB working allowance.");
        }
    }
}
