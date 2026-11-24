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
    /// <param name="sampling">The saved-pose limit in source units and the rest reach for sampled refinement.</param>
    /// <param name="limitations">Receives explicit unsupported reasons.</param>
    /// <param name="token">Cancels source traversal and factor preparation.</param>
    /// <param name="chargeWork">Optional persistent work accounting for native candidate preparation and factor attempts.</param>
    /// <returns>A source-bound plan; raw Granny 2 factors still require independent whole-source comparison.</returns>
    /// <remarks>
    ///     A raw Granny 2 track is first factored at its native keys, the ends of its knot windows. When its knot spans
    ///     convert exactly (<see cref="ModelGltfGranny2SpanLowering" />), the track also retains those span channels,
    ///     charged to the same working allowance, and they are written instead of the factor keys. A constant track
    ///     keeps its factor keys unchanged. The tracks of one clip that the conversion cannot take keep LINEAR factor
    ///     keys refined together by sampled error (<see cref="ModelGltfGranny2SampledRefinement" />), with one row
    ///     per clip. A Granny 1 track keeps its certified factors when its window, factors and destination certify
    ///     within their allowances; otherwise it is lowered by measured deviation and, where its knot spans allow,
    ///     written exactly as spans (<see cref="ModelGltfGranny1TrackLowering" />), with one row per clip. No Granny 1
    ///     track is refused because an interval cannot be certified.
    /// </remarks>
    internal static ModelGltfGrannySrtPlan Plan(ModelDocument source,
        IReadOnlyDictionary<int, ModelGltfAffineNode> staticRecipes, ModelGltfGranny2SampledLimit sampling,
        ICollection<string> limitations, CancellationToken token, Action<int>? chargeWork = null)
    {
        ArgumentNullException.ThrowIfNull(sampling);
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
            var sampled = new List<(int Position, string Reason)>();
            var granny1 = new List<ModelGltfGranny1TrackLowering.Outcome>();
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

                    if (!singleton && track.GrannySrt is not null)
                    {
                        var lowered = ModelGltfGranny1TrackLowering.Lower(clipIndex, trackIndex, clip, track, input,
                            feature, retainedBytes, charge, () => workRejected, token);
                        tracks.Add(lowered.Track);
                        rows.AddRange(lowered.Rows);
                        if (lowered.Outcome is { } outcome)
                        {
                            granny1.Add(outcome);
                        }

                        retainedBytes = lowered.RetainedBytes;
                        continue;
                    }

                    var factors = nativeCandidate
                        ? ModelGltfAnimatedAffineConversion.LowerNativeCandidate(input, retainedBytes, charge, token)
                        : ModelGltfAnimatedAffineConversion.Lower(input, retainedBytes, charge, token);
                    var nextBytes = checked(retainedBytes + FactorBytes(factors));
                    RequireBudget(nextBytes);
                    if (nativeCandidate)
                    {
                        // The native keys are the knot-window ends. An animated track whose knot spans convert
                        // exactly is written as those spans. A track they cannot take is refined after the clip's
                        // other tracks, together with the clip's other such tracks; a constant one keeps its keys.
                        var spans = ModelGltfGranny2SpanLowering.TryLower(clip, track, factors, factors.Times[^1],
                            charge, token, out var refusal);
                        if (spans is not null &&
                            checked(nextBytes + spans.Bytes) <= ModelGltfAnimatedAffineConversion.MaximumWorkingBytes)
                        {
                            nextBytes = checked(nextBytes + spans.Bytes);
                            tracks.Add(new ModelGltfGrannySrtTrack(clipIndex, trackIndex, track, factors, spans));
                        }
                        else
                        {
                            if (spans is null && refusal is not null)
                            {
                                if (sampling.SourceUnits is null)
                                {
                                    throw new NotSupportedException(ModelGltfGranny2SampledLimit.UnavailableReason);
                                }

                                sampled.Add((tracks.Count, refusal));
                            }

                            tracks.Add(new ModelGltfGrannySrtTrack(clipIndex, trackIndex, track, factors));
                        }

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

            if (sampled.Count != 0)
            {
                retainedBytes = ModelGltfGranny2SampledRefinement.Apply(source, clipIndex, sampled, tracks, rows,
                    sampling, retainedBytes, charge, token);
            }

            if (granny1.Count != 0)
            {
                rows.Add(ModelGltfGranny1SampledRow.Create(clipIndex, granny1));
            }
        }

        token.ThrowIfCancellationRequested();
        return new ModelGltfGrannySrtPlan(recipes, tracks, rows, targets);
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

    /// <summary>
    ///     Emits each track's exact knot-span channels when it has them, otherwise its stored helper keys, and
    ///     preserves other clips' original component-rest semantics.
    /// </summary>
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
            if (track.Spans is { } spans)
            {
                foreach (var channel in spans.Tracks(track.Source.NodeIndex, helper))
                {
                    yield return channel;
                }

                continue;
            }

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

    /// <summary>Recognizes a complete candidate whose stored child is exactly the single-TRS identity factor.</summary>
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
        if (!factors.Input.IsCandidate || factors.Times.Count <= 1)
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
