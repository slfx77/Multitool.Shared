// SPDX-License-Identifier: 0BSD

using System.Globalization;
using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Models;

/// <summary>
///     Connects certified SRT conversions and unqualified Granny 2 candidates to retained helper topology and
///     standard channels.
/// </summary>
internal static class ModelGltfGrannySrtAnimation
{
    /// <summary>Retains original rest matrices, source identities and bounded factors before output graph creation.</summary>
    /// <param name="source">The same-index ordinary rest candidate with exact original animation and track owners.</param>
    /// <param name="staticRecipes">Existing ordinary rest helper recipes.</param>
    /// <param name="limitations">Receives explicit unsupported reasons.</param>
    /// <param name="token">Cancels source traversal and factor preparation.</param>
    /// <param name="chargeWork">Optional persistent work accounting for native candidate preparation and factor attempts.</param>
    /// <returns>A source-bound plan; raw Granny 2 factors still require independent whole-source comparison.</returns>
    internal static ModelGltfGrannySrtPlan Plan(ModelDocument source,
        IReadOnlyDictionary<int, ModelGltfAffineNode> staticRecipes, ICollection<string> limitations,
        CancellationToken token, Action<int>? chargeWork = null)
    {
        var retainedBytes = BaseBytes(source, token);
        var workRejected = false;
        Action<int>? charge = chargeWork is null
            ? null
            : count =>
            {
                try
                {
                    chargeWork(count);
                }
                catch (NotSupportedException)
                {
                    workRejected = true;
                    throw;
                }
            };
        var targets = Targets(source, token);
        var recipes = new Dictionary<int, ModelGltfAffineNode>();
        var tracks = new List<ModelGltfGrannySrtTrack>();
        var rows = new List<ModelFidelityRow>();
        for (var node = 0; node < source.Nodes.Count; node++)
        {
            token.ThrowIfCancellationRequested();
            if (!targets.Contains(node) && !staticRecipes.ContainsKey(node))
            {
                continue;
            }

            if (source.Nodes.Count + recipes.Count >= 65_536)
            {
                throw new NotSupportedException("Animated affine helpers exceed the 65,536-node domain.");
            }

            var helper = source.Nodes.Count + recipes.Count;
            if (staticRecipes.TryGetValue(node, out var recipe))
            {
                recipes.Add(node, recipe with { HelperNodeIndex = helper });
            }
            else
            {
                var original = source.Nodes[node].LocalTransform;
                if (!ModelGltfAffineFactorization.TryFactorAnimated(original, out var child, out var parent,
                        out var error))
                {
                    limitations.Add("An animated node's original rest matrix has no finite two-TRS representation.");
                    continue;
                }

                var magnitude = 1d;
                for (var row = 0; row < 4; row++)
                {
                    for (var column = 0; column < 4; column++)
                    {
                        magnitude = Math.Max(magnitude, Math.Abs((double)original[row, column]));
                    }
                }

                if (error > ModelGltfAnimatedAffineConversion.MaximumNormalizedFactorError * magnitude)
                {
                    limitations.Add("An animated node's original rest matrix exceeds its stored-factor allowance.");
                    continue;
                }

                recipes.Add(node, new ModelGltfAffineNode(helper, child, parent, error, error / magnitude));
            }
        }

        for (var clipIndex = 0; clipIndex < source.Animations.Count; clipIndex++)
        {
            var clip = source.Animations[clipIndex];
            for (var trackIndex = 0; trackIndex < clip.MatrixTracks.Count; trackIndex++)
            {
                token.ThrowIfCancellationRequested();
                var track = clip.MatrixTracks[trackIndex];
                var singleton = ModelGltfSingletonMatrix.IsSupported(track);
                var nativeCandidate = track.Granny2Srt is not null;
                if (track.GrannySrt is null && !nativeCandidate && !singleton)
                {
                    continue;
                }

                var kind = singleton ? "singleton-matrix" : "granny-srt";
                if (nativeCandidate)
                {
                    kind = "granny2";
                }

                var feature = string.Create(CultureInfo.InvariantCulture,
                    $"animation/matrix-tracks/{trackIndex}/{kind}");
                try
                {
                    ModelGltfAnimatedAffineInput input;
                    if (nativeCandidate)
                    {
                        input = ModelGltfGranny2AnimationInput.Prepare(clip, track, null, retainedBytes, charge, token);
                    }
                    else
                    {
                        input = singleton
                            ? ModelGltfSingletonMatrix.Prepare(clip, track, token)
                            : ModelGltfGrannySrtInput.Prepare(clip, track, token);
                    }

                    var factors = nativeCandidate
                        ? ModelGltfAnimatedAffineConversion.LowerNativeCandidate(input, retainedBytes, charge, token)
                        : ModelGltfAnimatedAffineConversion.Lower(input, retainedBytes, charge, token);
                    var nextBytes = checked(retainedBytes + FactorBytes(factors));
                    RequireBudget(nextBytes);
                    if (nativeCandidate)
                    {
                        tracks.Add(new ModelGltfGrannySrtTrack(clipIndex, trackIndex, track, factors));
                        retainedBytes = nextBytes;
                        continue;
                    }

                    var destination = ModelGltfTrsDestinationCertificate.Analyze(factors, token);
                    tracks.Add(new ModelGltfGrannySrtTrack(clipIndex, trackIndex, track, destination));
                    rows.AddRange(ModelGltfGrannySrtFidelity.Rows(clipIndex, feature, destination, token));
                    retainedBytes = nextBytes;
                }
                catch (NotSupportedException exception) when (!workRejected)
                {
                    limitations.Add(exception.Message);
                    rows.Add(new ModelFidelityRow(new SceneElementRef(SceneElementKind.Animation, clipIndex), feature,
                        ModelFidelityOutcome.Degraded, "animation." + kind + "-unsupported", exception.Message));
                }
            }
        }

        token.ThrowIfCancellationRequested();
        return new ModelGltfGrannySrtPlan(recipes, tracks, rows, targets, source);
    }

    /// <summary>
    ///     Resamples selected raw tracks at additional original output instants without changing any prior plan or helper
    ///     topology.
    /// </summary>
    /// <param name="plan">The retained plan, including its original raw track identities.</param>
    /// <param name="originalDocument">The unchanged original document whose clip and track ordinals must still match.</param>
    /// <param name="clipIndex">Original clip whose raw candidates are refined.</param>
    /// <param name="additionalOutputTimes">
    ///     Unordered additional original output seconds; prior native sample keys are
    ///     retained.
    /// </param>
    /// <param name="token">Cancels validation, unions, sampling and factorization.</param>
    /// <param name="chargeWork">Persistent attempt accounting, retained by the caller across successful and failed refinement.</param>
    /// <param name="retainedAdmissionPlan">
    ///     Optional original admission plan that remains live beside the current plan across
    ///     retries.
    /// </param>
    /// <param name="additionalRetainedBytes">Other live candidate storage sharing the existing source/factor allowance.</param>
    /// <returns>
    ///     A new plan sharing unchanged recipes, targets, fidelity and unrelated or invariant native tracks;
    ///     the original when no candidate requires resampling.
    /// </returns>
    /// <remarks>
    ///     Invariant candidates retain all existing keys and their exact factor owners. Varying candidates
    ///     preserve actual native input keys, including selectors and prior requests, and resample the helper
    ///     keys in native intervals containing new requests. Unaffected helper subdivisions are regenerated rather than
    ///     promoted wholesale. Requests already present in a track's native input retain that track unchanged.
    ///     All changed candidates still require complete source-to-written geometry evidence.
    /// </remarks>
    /// <exception cref="ArgumentException">
    ///     The document no longer retains the exact planned sources or requested times are
    ///     invalid.
    /// </exception>
    /// <exception cref="NotSupportedException">
    ///     Key visits, factor accuracy or combined old/new live storage exceed bounded
    ///     allowances.
    /// </exception>
    internal static ModelGltfGrannySrtPlan Refine(ModelGltfGrannySrtPlan plan, ModelDocument originalDocument,
        int clipIndex, IReadOnlyList<float> additionalOutputTimes, CancellationToken token,
        Action<int>? chargeWork = null,
        ModelGltfGrannySrtPlan? retainedAdmissionPlan = null, long additionalRetainedBytes = 0)
    {
        token.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentNullException.ThrowIfNull(originalDocument);
        ArgumentNullException.ThrowIfNull(additionalOutputTimes);
        ArgumentOutOfRangeException.ThrowIfNegative(additionalRetainedBytes);
        ArgumentOutOfRangeException.ThrowIfNegative(clipIndex);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(clipIndex, originalDocument.Animations.Count);
        if (additionalOutputTimes.Count > ModelGltfAnimatedAffineConversion.MaximumKeys)
        {
            throw new NotSupportedException("Native refinement exceeds the 65,536 requested-key visit budget.");
        }

        if (plan.SourceAnimations is not { } originalClips || originalClips.Count != originalDocument.Animations.Count)
        {
            throw new ArgumentException("Refinement requires the exact original planned clip owners.",
                nameof(originalDocument));
        }

        for (var index = 0; index < originalClips.Count; index++)
        {
            token.ThrowIfCancellationRequested();
            if (!ReferenceEquals(originalClips[index], originalDocument.Animations[index]))
            {
                throw new ArgumentException("Refinement requires unchanged original clip clocks and channel owners.",
                    nameof(originalDocument));
            }
        }

        var retainedBytes = checked(BaseBytes(originalDocument, token) + additionalRetainedBytes);
        RequireBudget(retainedBytes);
        var owners = new HashSet<ModelGltfAnimatedAffineResult>(ReferenceEqualityComparer.Instance);
        foreach (var track in plan.Tracks)
        {
            token.ThrowIfCancellationRequested();
            if ((uint)track.AnimationIndex >= (uint)originalDocument.Animations.Count ||
                (uint)track.TrackIndex >= (uint)originalDocument.Animations[track.AnimationIndex].MatrixTracks.Count ||
                !ReferenceEquals(track.Source,
                    originalDocument.Animations[track.AnimationIndex].MatrixTracks[track.TrackIndex]))
            {
                throw new ArgumentException("Refinement requires every exact original planned clip/track identity.",
                    nameof(originalDocument));
            }

            if (owners.Add(track.Factors))
            {
                retainedBytes = checked(retainedBytes + FactorBytes(track.Factors));
            }

            RequireBudget(retainedBytes);
        }

        if (retainedAdmissionPlan is not null)
        {
            foreach (var factors in retainedAdmissionPlan.Tracks.Select(static track => track.Factors))
            {
                token.ThrowIfCancellationRequested();
                if (owners.Add(factors))
                {
                    retainedBytes = checked(retainedBytes + FactorBytes(factors));
                }

                RequireBudget(retainedBytes);
            }
        }

        if (additionalOutputTimes.Count == 0)
        {
            return plan;
        }

        var replacements = new List<ModelGltfGrannySrtTrack>(plan.Tracks.Count);
        var changed = false;
        float? retainedStop = null;
        foreach (var track in plan.Tracks)
        {
            token.ThrowIfCancellationRequested();
            if (track.AnimationIndex != clipIndex ||
                track.Factors.Input.Origin != ModelGltfAnimatedAffineOrigin.Granny2Candidate)
            {
                replacements.Add(track);
                continue;
            }

            if (!CanRefineNativeTrack(track, chargeWork, token))
            {
                retainedStop ??= (float)ModelGltfGrannySrtInput.Window(originalDocument.Animations[clipIndex], token)
                    .Seconds;
                ValidateRetainedRequest(additionalOutputTimes, retainedStop.Value, chargeWork, token);
                replacements.Add(track);
                continue;
            }

            // Original samples belong to this clip's sampler. Only newly promoted times need evaluation.
            var keys = ModelGltfGranny2RefinementKeys.Merge(track.Factors, additionalOutputTimes,
                retainedBytes, chargeWork, token);
            if (keys.Length == track.Factors.Input.Times.Count)
            {
                replacements.Add(track);
                continue;
            }

            var heldBytes = checked(retainedBytes + sizeof(float) * (long)keys.Length);
            var input = ModelGltfGranny2AnimationInput.Refine(originalDocument.Animations[clipIndex], track.Source,
                track.Factors.Input, keys, heldBytes, chargeWork, token);
            var factors = ModelGltfAnimatedAffineConversion.LowerNativeCandidate(input, heldBytes, chargeWork, token);
            retainedBytes = checked(retainedBytes + FactorBytes(factors));
            RequireBudget(retainedBytes);
            replacements.Add(new ModelGltfGrannySrtTrack(track.AnimationIndex, track.TrackIndex, track.Source,
                factors));
            changed = true;
        }

        token.ThrowIfCancellationRequested();
        return changed ? plan.WithTracks(replacements) : plan;
    }

    /// <summary>Identifies raw candidates that may need new native keys, preserving provably invariant owners.</summary>
    /// <param name="track">The original source and exact retained candidate factors.</param>
    /// <param name="chargeWork">Persistent accounting for qualification visits.</param>
    /// <param name="token">Cancels source metadata and stored-key comparisons.</param>
    /// <returns>
    ///     False for nonnative tracks or singleton-component sources whose input matrices and both
    ///     stored factor sequences are bit-identical; true for every other raw candidate.
    /// </returns>
    /// <remarks>
    ///     This is a reuse decision, not an interpolation or geometry certificate. Equal endpoints can
    ///     still incur Float32 evaluation error; unchanged candidates remain subject to complete geometry admission.
    /// </remarks>
    internal static bool CanRefineNativeTrack(ModelGltfGrannySrtTrack track, Action<int>? chargeWork,
        CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(track);
        chargeWork?.Invoke(1);
        token.ThrowIfCancellationRequested();
        var input = track.Factors.Input;
        if (input.Origin != ModelGltfAnimatedAffineOrigin.Granny2Candidate || track.Source.Granny2Srt is not { } source)
        {
            return false;
        }

        if (source.Translation is { ControlPointCount: > 1 } || source.Rotation is { ControlPointCount: > 1 } ||
            source.ScaleRows.Any(static row => row.ControlPointCount > 1))
        {
            return true;
        }

        for (var key = 1; key < input.Times.Count; key++)
        {
            token.ThrowIfCancellationRequested();
            chargeWork?.Invoke(1);
            token.ThrowIfCancellationRequested();
            for (var lane = 0; lane < 16; lane++)
            {
                if (BitConverter.SingleToInt32Bits(input.Values[key * 16 + lane]) !=
                    BitConverter.SingleToInt32Bits(input.Values[lane]))
                {
                    return true;
                }
            }
        }

        var factors = track.Factors;
        for (var key = 1; key < factors.Times.Count; key++)
        {
            token.ThrowIfCancellationRequested();
            chargeWork?.Invoke(1);
            token.ThrowIfCancellationRequested();
            if (!SameTrsBits(factors.Children[0], factors.Children[key]) ||
                !SameTrsBits(factors.Parents[0], factors.Parents[key]))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Compares every stored TRS scalar, including quaternion signs and signed zero.</summary>
    /// <param name="first">The first stored factor.</param>
    /// <param name="other">Another key's factor.</param>
    /// <returns>Whether all ten Float32 encodings are identical.</returns>
    private static bool SameTrsBits(SceneTrs first, SceneTrs other)
    {
        ReadOnlySpan<float> left =
        [
            first.Translation.X, first.Translation.Y, first.Translation.Z,
            first.Rotation.X, first.Rotation.Y, first.Rotation.Z, first.Rotation.W, first.Scale.X, first.Scale.Y,
            first.Scale.Z
        ];
        ReadOnlySpan<float> right =
        [
            other.Translation.X, other.Translation.Y, other.Translation.Z,
            other.Rotation.X, other.Rotation.Y, other.Rotation.Z, other.Rotation.W, other.Scale.X, other.Scale.Y,
            other.Scale.Z
        ];
        for (var lane = 0; lane < left.Length; lane++)
        {
            if (BitConverter.SingleToInt32Bits(left[lane]) != BitConverter.SingleToInt32Bits(right[lane]))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Retains request-domain validation and duplicate visit charges when no new keys are allocated.</summary>
    /// <param name="additional">Every requested output instant, including duplicates.</param>
    /// <param name="stop">The unchanged original complete output extent.</param>
    /// <param name="chargeWork">Persistent request-visit accounting.</param>
    /// <param name="token">Cancels each visit.</param>
    private static void ValidateRetainedRequest(IReadOnlyList<float> additional, float stop,
        Action<int>? chargeWork, CancellationToken token)
    {
        foreach (var seconds in additional)
        {
            token.ThrowIfCancellationRequested();
            chargeWork?.Invoke(1);
            token.ThrowIfCancellationRequested();
            if (!float.IsFinite(seconds) || BitConverter.SingleToInt32Bits(seconds) < 0 || seconds > stop)
            {
                throw new ArgumentOutOfRangeException(nameof(additional),
                    "Refinement instants must fit the finite nonnegative complete output window.");
            }
        }
    }

    /// <summary>Retains all previous native output key bits while bounding union visits and new allocation.</summary>
    /// <param name="prior">Previous native input keys, excluding synthesized helper subdivisions.</param>
    /// <param name="additional">Requested raw output instants.</param>
    /// <param name="retainedBytes">All original and current live factor storage, retained throughout the union.</param>
    /// <param name="chargeWork">Persistent key-visit accounting.</param>
    /// <param name="token">Cancels each insertion.</param>
    /// <returns>Sorted unique keys for native resampling, without treating prior factor values as source samples.</returns>
    /// <remarks>
    ///     Each distinct key reserves 128 bytes before insertion for its tree node and completed array;
    ///     duplicate requests retain their original work charges without allocating another retained key.
    /// </remarks>
    internal static float[] MergeKeys(IReadOnlyList<float> prior, IReadOnlyList<float> additional, long retainedBytes,
        Action<int>? chargeWork, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(prior);
        ArgumentNullException.ThrowIfNull(additional);
        ArgumentOutOfRangeException.ThrowIfNegative(retainedBytes);
        RequireBudget(retainedBytes);
        var keys = new SortedSet<float>();
        foreach (var sequence in new[] { prior, additional })
        {
            for (var index = 0; index < sequence.Count; index++)
            {
                token.ThrowIfCancellationRequested();
                chargeWork?.Invoke(1);
                token.ThrowIfCancellationRequested();
                var seconds = sequence[index];
                if (!float.IsFinite(seconds) || BitConverter.SingleToInt32Bits(seconds) < 0)
                {
                    throw new ArgumentOutOfRangeException(nameof(additional),
                        "Refinement instants must be finite nonnegative output seconds.");
                }

                if (!keys.Contains(seconds))
                {
                    if (keys.Count == ModelGltfAnimatedAffineConversion.MaximumKeys)
                    {
                        throw new NotSupportedException(
                            "Native refinement exceeds 65,536 distinct retained output keys.");
                    }

                    RequireBudget(checked(retainedBytes + 128L * (keys.Count + 1)));
                }

                keys.Add(seconds);
            }
        }

        token.ThrowIfCancellationRequested();
        var result = keys.ToArray();
        token.ThrowIfCancellationRequested();
        return result;
    }

    /// <summary>Charges source owners, helper descriptors and all original matrix controls before proportional plan growth.</summary>
    /// <param name="source">Original or same-index rest candidate document.</param>
    /// <param name="token">Cancels source traversal.</param>
    /// <returns>Conservative retained bytes, counting shared source payloads again when multiple tracks refer to them.</returns>
    internal static long BaseBytes(ModelDocument source, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(source);
        var bytes = checked(64 * 1024L + source.Nodes.Count * 512L + source.Animations.Count * 128L);
        RequireBudget(bytes);
        foreach (var clip in source.Animations)
        {
            foreach (var track in clip.MatrixTracks)
            {
                token.ThrowIfCancellationRequested();
                bytes = checked(bytes + 256 + track.Times.Count * 4L + track.Matrices.Count * 64L);
                if (track.GrannySrt is { } granny)
                {
                    bytes = checked(bytes + SourceBytes(granny.Translation, granny.Rotation, granny.ScaleRows));
                }

                if (track.Granny2Srt is { } native)
                {
                    bytes = checked(bytes + SourceBytes(native.Translation, native.Rotation, native.ScaleRows));
                }

                RequireBudget(bytes);
            }
        }

        return bytes;
    }

    /// <summary>Counts every original raw scalar, including controls and knots outside the currently prepared output window.</summary>
    /// <param name="translation">Optional original translation.</param>
    /// <param name="rotation">Optional original rotation.</param>
    /// <param name="scaleRows">The complete original scale/shear rows.</param>
    /// <returns>Conservative source-owner and scalar storage.</returns>
    private static long SourceBytes(SceneGrannyCurve? translation, SceneGrannyCurve? rotation,
        IReadOnlyList<SceneGrannyCurve> scaleRows)
    {
        var bytes = checked(512L + CurveBytes(translation) + CurveBytes(rotation));
        foreach (var row in scaleRows)
        {
            bytes = checked(bytes + CurveBytes(row));
        }

        return bytes;
    }

    /// <summary>Counts one immutable original curve without copying or scanning its scalar payload.</summary>
    /// <param name="curve">The original curve or an absent channel.</param>
    /// <returns>Conservative retained scalar bytes.</returns>
    private static long CurveBytes(SceneGrannyCurve? curve)
    {
        return curve is null
            ? 0
            : checked(256L + sizeof(float) * ((long)curve.Times.Count + curve.ControlPoints.Count));
    }

    /// <summary>
    ///     Reserves factor objects, matrix envelopes, chord buffers, emitted helper channel copies and separately
    ///     retained source chords.
    /// </summary>
    /// <param name="factors">The exact retained candidate or certified factors.</param>
    /// <returns>Conservative retained bytes excluding original raw controls.</returns>
    /// <remarks>
    ///     The 2,048-byte factor-key reservation includes endpoint/envelope owners and simultaneous channel component,
    ///     time and constructor-owned copies; the separate input and source-key charges retain earlier matrix chord buffers.
    /// </remarks>
    internal static long FactorBytes(ModelGltfAnimatedAffineResult factors)
    {
        return checked(5120L + factors.Times.Count * 2048L +
                       factors.Input.Times.Count * 512L + (factors.Input.GrannySource?.Times.Count ?? 0) * 512L);
    }

    /// <summary>Rejects aggregate live storage before it can exceed the existing candidate working allowance.</summary>
    /// <param name="bytes">Conservative total retained and requested live storage.</param>
    /// <exception cref="NotSupportedException">The combined allowance is exhausted.</exception>
    private static void RequireBudget(long bytes)
    {
        if (bytes > ModelGltfAnimatedAffineConversion.MaximumWorkingBytes)
        {
            throw new NotSupportedException("The combined animated affine plan exceeds its 128 MiB working allowance.");
        }
    }

    /// <summary>Finds exact typed-source targets without resolving names or changing the source hierarchy.</summary>
    internal static HashSet<int> Targets(ModelDocument source, CancellationToken token)
    {
        var result = new HashSet<int>();
        foreach (var clip in source.Animations)
        {
            foreach (var track in clip.MatrixTracks)
            {
                token.ThrowIfCancellationRequested();
                if (track.GrannySrt is not null || track.Granny2Srt is not null ||
                    ModelGltfSingletonMatrix.IsSupported(track))
                {
                    result.Add(track.NodeIndex);
                }
            }
        }

        return result;
    }

    /// <summary>Emits the exact stored helper keys and preserves other clips' original component-rest semantics.</summary>
    internal static IEnumerable<SceneTransformTrack> Channels(ModelDocument source, int clipIndex,
        ModelGltfGrannySrtPlan plan, IReadOnlyList<SceneTransformTrack> ordinary, CancellationToken token)
    {
        foreach (var track in ordinary)
        {
            yield return track;
        }

        var active = new HashSet<int>();
        foreach (var track in plan.Tracks)
        {
            token.ThrowIfCancellationRequested();
            if (track.AnimationIndex != clipIndex)
            {
                continue;
            }

            active.Add(track.Source.NodeIndex);
            var helper = plan.Recipes[track.Source.NodeIndex].HelperNodeIndex;
            var factors = track.Factors;
            var interpolation =
                factors.Input.Segments.All(static segment => segment.Interpolation == SceneInterpolation.Step)
                    ? SceneInterpolation.Step
                    : SceneInterpolation.Linear;
            var compactChild = HasIdentityChild(factors, token);
            var childRotation = compactChild
                ? Channel(track.Source.NodeIndex, SceneTransformProperty.Rotation, [factors.Times[0]],
                    [factors.Children[0]], interpolation, token)
                : Channel(track.Source.NodeIndex, SceneTransformProperty.Rotation, factors.Times,
                    factors.Children, interpolation, token);
            yield return childRotation;
            var parentRotation = compactChild
                ? Channel(helper, SceneTransformProperty.Rotation, factors.Times, factors.Parents, interpolation, token)
                : Channel(helper, SceneTransformProperty.Rotation, childRotation, factors.Parents, interpolation,
                    token);
            yield return parentRotation;
            yield return Channel(helper, SceneTransformProperty.Scale, parentRotation, factors.Parents, interpolation,
                token);
            yield return Channel(helper, SceneTransformProperty.Translation, parentRotation, factors.Parents,
                interpolation, token);
        }

        foreach (var node in plan.Targets)
        {
            token.ThrowIfCancellationRequested();
            if (active.Contains(node))
            {
                continue;
            }

            var properties = ordinary.Where(track => track.NodeIndex == node).Select(static track => track.Property)
                .ToHashSet();
            if (properties.Count == 0)
            {
                continue;
            }

            var rest = source.Nodes[node].LocalTrs ??
                       throw new NotSupportedException(
                           "A component clip targeting a factored matrix has no authored TRS rest values.");
            var duration = (float)ModelGltfGrannySrtInput.Window(source.Animations[clipIndex], token).Seconds;
            float[] times = duration > 0 ? [0, duration] : [0];
            SceneTrs[] values = duration > 0 ? [rest, rest] : [rest];
            var identityTrs = new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One);
            SceneTrs[] identity = duration > 0 ? [identityTrs, identityTrs] : [identityTrs];
            foreach (var property in new[]
                     {
                         SceneTransformProperty.Translation, SceneTransformProperty.Rotation,
                         SceneTransformProperty.Scale
                     })
            {
                if (!properties.Contains(property))
                {
                    yield return Channel(node, property, times, values, SceneInterpolation.Step, token);
                }

                yield return Channel(plan.Recipes[node].HelperNodeIndex, property, times, identity,
                    SceneInterpolation.Step, token);
            }
        }
    }

    /// <summary>Recognizes a complete native candidate whose stored child is exactly the single-TRS identity factor.</summary>
    /// <param name="factors">Complete candidate keys; qualified and nonidentity factors keep their original emission.</param>
    /// <param name="token">Cancels every retained child comparison.</param>
    /// <returns>Whether redundant identity keys can become one explicit reset without changing the helper timeline.</returns>
    /// <remarks>
    ///     The reset channel remains necessary when the node's rest recipe has a nonidentity rotation.
    ///     All ten stored child components must match the canonical identity bits; no tolerance, quaternion-sign
    ///     substitution, partial-key scan or arbitrary constant-channel reduction is used.
    /// </remarks>
    private static bool HasIdentityChild(ModelGltfAnimatedAffineResult factors, CancellationToken token)
    {
        if (factors.Input.Origin != ModelGltfAnimatedAffineOrigin.Granny2Candidate || factors.Times.Count <= 1)
        {
            return false;
        }

        var identity = new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One);
        foreach (var child in factors.Children)
        {
            token.ThrowIfCancellationRequested();
            if (!SameTrsBits(child, identity))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Serializes one immutable factor lane without normalizing or replacing already certified stored values.</summary>
    private static SceneTransformTrack Channel(int node, SceneTransformProperty property, IReadOnlyList<float> times,
        IReadOnlyList<SceneTrs> values, SceneInterpolation interpolation, CancellationToken token)
    {
        return new SceneTransformTrack(node, property, times, Components(property, values, token), interpolation);
    }

    /// <summary>Serializes a sibling factor lane while reusing the first channel's owned immutable key times.</summary>
    /// <param name="node">The exact target node.</param>
    /// <param name="property">The independently emitted component.</param>
    /// <param name="timeOwner">The first factor channel owning the copied output times.</param>
    /// <param name="values">The certified stored factor values.</param>
    /// <param name="interpolation">The emitted policy.</param>
    /// <param name="token">Cancels component extraction.</param>
    /// <returns>An independent channel sharing only key times.</returns>
    private static SceneTransformTrack Channel(int node, SceneTransformProperty property, SceneTransformTrack timeOwner,
        IReadOnlyList<SceneTrs> values, SceneInterpolation interpolation, CancellationToken token)
    {
        return SceneTransformTrack.CreateKeyedWithSharedTimes(timeOwner, node, property,
            Components(property, values, token), interpolation);
    }

    /// <summary>Copies exact factor components without normalizing their stored Float32 values.</summary>
    /// <param name="property">The component to extract.</param>
    /// <param name="values">The certified stored factors.</param>
    /// <param name="token">Cancels each factor visit.</param>
    /// <returns>Key-major rotation, scale or translation components.</returns>
    private static float[] Components(SceneTransformProperty property, IReadOnlyList<SceneTrs> values,
        CancellationToken token)
    {
        var width = property == SceneTransformProperty.Rotation ? 4 : 3;
        var components = new float[checked(values.Count * width)];
        for (var index = 0; index < values.Count; index++)
        {
            token.ThrowIfCancellationRequested();
            var value = values[index];
            if (property == SceneTransformProperty.Rotation)
            {
                components[index * width] = value.Rotation.X;
                components[index * width + 1] = value.Rotation.Y;
                components[index * width + 2] = value.Rotation.Z;
                components[index * width + 3] = value.Rotation.W;
            }
            else
            {
                var vector = property == SceneTransformProperty.Scale ? value.Scale : value.Translation;
                components[index * width] = vector.X;
                components[index * width + 1] = vector.Y;
                components[index * width + 2] = vector.Z;
            }
        }

        return components;
    }
}
