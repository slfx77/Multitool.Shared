// SPDX-License-Identifier: 0BSD

using System.Text;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>Admits complete numeric clips and exact skin profiles, bounding their native Blender payload.</summary>
internal static class BlendAnimationAdmission
{
    /// <summary>Native frame coordinates are source seconds multiplied exactly by this power of two.</summary>
    internal const int FramesPerSecond = 32;

    /// <summary>Keeps the native timeline below Blender's positive scene frame limit.</summary>
    internal const float MaximumDurationSeconds = 32767;

    private const long MaximumBytes = 128L * 1024 * 1024;
    private const int MaximumKeys = 1_048_576;

    /// <summary>Returns the first missing implementation for a clip; null means all its channels can be imported together.</summary>
    /// <param name="document">The validated scene supplying node and skin domains.</param>
    /// <param name="clip">The exact source clip to classify as a whole.</param>
    /// <param name="skins">One reusable qualification of the document's bindings and joint ancestry.</param>
    /// <param name="presentation">
    ///     One reusable qualification of the document's camera-facing nodes; every caller (admission,
    ///     the fidelity rows and the package mapper) builds it once and passes it, so all three classify a clip alike.
    /// </param>
    /// <param name="token">Cancels the Gamebryo Squad certificate traversal; cancellation is never reported as a reason.</param>
    /// <returns>
    ///     The unsupported behavior, or null for an implemented native clip. A Gamebryo Squad channel contributes the
    ///     Core certificate's own refusal reason under either normalization policy. A clocked clip without an authored
    ///     duration
    ///     plays over Core's <see cref="SceneClockConversion.PlaybackWindow" />, and refuses with the GLB writer's own reason
    ///     exactly when that window is not a finite Float32 time. The camera-facing presentation reason is returned only when
    ///     the
    ///     clip has no ordinary reason: a clip dropped or refused for another reason keeps that reason, and
    ///     <see cref="Validate" /> refuses the whole export on a presentation reason, so it never becomes a dropped clip.
    /// </returns>
    internal static string? Unsupported(ModelDocument document, SceneAnimation clip, BlendAnimationSkinAdmission skins,
        BlendAnimationPresentationAdmission presentation, CancellationToken token = default)
    {
        return OrdinaryReason(document, clip, skins, token) ?? presentation.Unsupported(clip, token);
    }

    /// <summary>The first missing implementation for a clip other than camera-facing presentation.</summary>
    /// <param name="document">The validated scene supplying node and skin domains.</param>
    /// <param name="clip">The exact source clip to classify as a whole.</param>
    /// <param name="skins">One reusable qualification of the document's bindings and joint ancestry.</param>
    /// <param name="token">Cancels the Gamebryo Squad certificate traversal.</param>
    /// <param name="requireDrivenChannel">
    ///     Whether an empty numeric clip is unsupported; native preparation retains
    ///     metadata-only and reset phases.
    /// </param>
    /// <returns>The unsupported behavior the base admission already reported, or null.</returns>
    private static string? OrdinaryReason(ModelDocument document, SceneAnimation clip,
        BlendAnimationSkinAdmission? skins,
        CancellationToken token, bool requireDrivenChannel = true)
    {
        if (skins?.UnsupportedReason is { } skinReason)
        {
            return skinReason;
        }

        if (BlendAnimationClockCurves.HasClock(clip) && clip.DurationSeconds is null &&
            SceneClockConversion.PlaybackWindowFailure(SceneClockConversion.PlaybackWindow(clip, token)) is
                { } windowReason)
        {
            return windowReason;
        }

        var driven = false;
        foreach (var curve in BlendAnimationCurves.Enumerate(clip))
        {
            if (curve.State == SceneAnimationChannelState.NotDriven)
            {
                continue;
            }

            driven = true;
            if (curve.Property == "Rotation" && curve.State == SceneAnimationChannelState.Keyed &&
                curve.Interpolation is not (SceneInterpolation.Step or SceneInterpolation.Linear
                    or SceneInterpolation.BSpline or
                    SceneInterpolation.CubicSpline or SceneInterpolation.Hermite
                    or SceneInterpolation.GamebryoCounterWarpedNlerp or
                    SceneInterpolation.GamebryoSquad))
            {
                return "This quaternion source policy requires destination-specific interpolation conversion.";
            }

            if (curve.Target is { } target)
            {
                if (BlendAnimationPropertyAdmission.Unsupported(document, target) is { } reason)
                {
                    return reason;
                }
            }
            else
            {
                // Linear-slot components are a TRS basis here: the package writes their reported components as the
                // object's TRS (SceneLinearRestFidelity.WrittenComponents), so channels key the object as for TRS.
                if (curve.Property is not ("MorphWeights" or "LocalMatrix") &&
                    document.Nodes[curve.Node].LocalTrs is null && document.Nodes[curve.Node].LocalLinearTrs is null)
                {
                    return "Animated native components require an authored local TRS basis.";
                }
            }

            if (curve.State == SceneAnimationChannelState.Keyed && !BlendAnimationGamebryoSquadCurves.IsSquad(curve) &&
                curve.Interpolation is not
                    (SceneInterpolation.Step or SceneInterpolation.Linear or SceneInterpolation.CubicSpline
                    or SceneInterpolation.Hermite or SceneInterpolation.Tbc or SceneInterpolation.BSpline
                    or SceneInterpolation.Granny
                    or SceneInterpolation.GamebryoCounterWarpedNlerp))
            {
                return "This source curve policy requires native Blender conversion.";
            }

            if (BlendAnimationGamebryoSquadCurves.IsSquad(curve) &&
                BlendAnimationGamebryoSquadCurves.Unsupported(curve, token) is { } squadReason)
            {
                return squadReason;
            }
        }

        if (driven && ReflectedLinearSlotReason(document, clip, token) is { } reflectedReason)
        {
            return reflectedReason;
        }

        return driven || !requireDrivenChannel ? null : "The clip has no implemented driven numeric channels.";
    }

    /// <summary>
    ///     Refuses a clip that a reflected linear-slot node's written components cannot serve. A reflected slot's written
    ///     scale carries the reflection (<see cref="SceneLinearRestFidelity.WrittenComponents" />), so a clip that replaces
    ///     the slot without driving scale needs the stored scale keyed, and a clip that drives scale without replacing the
    ///     slot needs its scale keys negated; otherwise those poses are point-mirrored. The package writes neither yet.
    /// </summary>
    /// <param name="document">The validated scene supplying the nodes.</param>
    /// <param name="clip">The clip to classify.</param>
    /// <param name="token">Cancels per channel.</param>
    /// <returns>The reason for the lowest such node, or null when every linear-slot node the clip drives is served.</returns>
    private static string? ReflectedLinearSlotReason(ModelDocument document, SceneAnimation clip,
        CancellationToken token)
    {
        SortedSet<int>? nodes = null;
        HashSet<int>? replaced = null;
        HashSet<int>? scaled = null;
        foreach (var track in clip.TransformTracks)
        {
            token.ThrowIfCancellationRequested();
            if (track.State == SceneAnimationChannelState.NotDriven ||
                document.Nodes[track.NodeIndex].LocalLinearTrs is null)
            {
                continue;
            }

            (nodes ??= []).Add(track.NodeIndex);
            if (track.Property == SceneTransformProperty.Rotation)
            {
                (replaced ??= []).Add(track.NodeIndex);
            }
            else if (track.Property == SceneTransformProperty.Scale)
            {
                (scaled ??= []).Add(track.NodeIndex);
            }
        }

        foreach (var nodeIndex in clip.EulerRotationTracks.Select(static track => track.NodeIndex))
        {
            token.ThrowIfCancellationRequested();
            if (document.Nodes[nodeIndex].LocalLinearTrs is null)
            {
                continue;
            }

            (nodes ??= []).Add(nodeIndex);
            (replaced ??= []).Add(nodeIndex);
        }

        if (nodes is null)
        {
            return null;
        }

        foreach (var node in nodes)
        {
            token.ThrowIfCancellationRequested();
            var replaces = replaced?.Contains(node) == true;
            // Both flags are plain bools: a lifted comparison against a null set would treat "neither" as a mismatch.
            var scales = scaled?.Contains(node) == true;
            if (replaces == scales)
            {
                continue;
            }

            var linear = document.Nodes[node].LocalLinearTrs!.Value;
            if (SceneLinearRestFidelity.WrittenComponents(linear).Scale == linear.Scale)
            {
                continue;
            }

            return replaces
                ? $"Linear-slot node {node} has a reflected slot whose written scale carries the reflection; this clip replaces the slot without driving scale, and the Blender package cannot yet key the stored scale beside the rotation."
                : $"Linear-slot node {node} has a reflected slot whose written rotation stands in for the negated slot; this clip drives scale without replacing the slot, and the Blender package cannot yet negate its scale keys.";
        }

        return null;
    }

    /// <summary>Classifies a complete original clip for the explicit native geometry path, including metadata-only phases.</summary>
    /// <remarks>
    ///     The layout authorizes only preparation. Execution separately requires exact complete geometry;
    ///     ordinary near-one skin-weight admission is replaced by that complete raw position and normal comparison.
    /// </remarks>
    internal static string? UnsupportedForNative(ModelDocument document, SceneAnimation clip,
        BlendNativeHierarchyLayout layout, BlendAnimationPresentationAdmission presentation, CancellationToken token)
    {
        layout.RequireSource(document);
        return OrdinaryReason(document, clip, null, token, false) ?? presentation.Unsupported(clip, token);
    }

    /// <summary>
    ///     The importer's one-time inherited-visibility reservation, charged once per package when any emitted clip
    ///     animates node visibility: an effective-visibility driver of at most two variables on every node (three slots)
    ///     and two single-variable hide drivers on every primitive instance (four slots), 80 bytes each. Mirrors
    ///     <c>_animation_owner_reserve</c> in <c>Python/import_model.py</c>, so a package this admission accepts never fails
    ///     the importer's own 128 MiB check on the same count.
    /// </summary>
    /// <param name="document">The validated document supplying nodes and their meshes' primitives.</param>
    /// <param name="token">Cancels the node traversal.</param>
    /// <returns>The reserved bytes.</returns>
    /// <exception cref="OverflowException">The reservation is not representable.</exception>
    private static long VisibilityDriverBytes(ModelDocument document, CancellationToken token)
    {
        long instances = 0;
        foreach (var node in document.Nodes)
        {
            token.ThrowIfCancellationRequested();
            if (node.MeshIndex is { } mesh)
            {
                instances = checked(instances + document.Meshes[mesh].Primitives.Count);
            }
        }

        return checked(80 * (3L * document.Nodes.Count + 4L * instances));
    }

    /// <summary>Refuses raw Granny 2 rest and complete clips before generic or Granny 1 preparation can drop their semantics.</summary>
    /// <param name="document">The unchanged source document, including rest-only nodes.</param>
    /// <param name="token">Cancels every source traversal.</param>
    /// <exception cref="NotSupportedException">The output requires an unimplemented Granny 2 Blender lowering.</exception>
    private static void RequireSupportedGranny2Source(ModelDocument document, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        for (var mesh = 0; mesh < document.Meshes.Count; mesh++)
        {
            token.ThrowIfCancellationRequested();
            for (var primitive = 0; primitive < document.Meshes[mesh].Primitives.Count; primitive++)
            {
                token.ThrowIfCancellationRequested();
                if (document.Meshes[mesh].Primitives[primitive].SkinInfluences?.Granny2FourWeightBytes is not null)
                {
                    throw new NotSupportedException(
                        $"Mesh {mesh} primitive {primitive} declares raw Granny 2 four-weight SSE skin arithmetic without a Blender lowering. The complete output is refused.");
                }
            }
        }

        for (var index = 0; index < document.Animations.Count; index++)
        {
            token.ThrowIfCancellationRequested();
            foreach (var track in document.Animations[index].MatrixTracks)
            {
                token.ThrowIfCancellationRequested();
                if (track.Granny2Srt is not null || track.Interpolation == SceneMatrixInterpolation.Granny2Srt)
                {
                    throw new NotSupportedException(
                        $"Animation {index} declares raw Granny 2 SRT without a Blender lowering. The complete output is refused; no channels are dropped or routed through Granny 1 conversion.");
                }
            }
        }

        for (var index = 0; index < document.Nodes.Count; index++)
        {
            token.ThrowIfCancellationRequested();
            if (document.Nodes[index].RigidSkinBinding is not null)
            {
                throw new NotSupportedException(
                    $"Node {index} declares a rigid palette world without a Blender lowering. The complete output is refused.");
            }

            if (document.Nodes[index].Granny2Transform is not null)
            {
                throw new NotSupportedException(
                    $"Node {index} declares raw Granny 2 rest arithmetic without a Blender lowering. The complete output is refused.");
            }
        }
    }

    /// <summary>Validates all emitted clips within one aggregate numeric budget; typed unsupported clips refuse atomically.</summary>
    /// <param name="document">The structurally validated source.</param>
    /// <param name="token">Cancels before and during numeric conversion scans.</param>
    /// <param name="preparation">Optional bounded reuse of completed SRT conversions; admission still validates every clip.</param>
    /// <returns>Whether any complete native clip will be emitted, selecting animated rather than static bind preparation.</returns>
    /// <exception cref="NotSupportedException">
    ///     A typed clip or emitted numeric payload cannot be represented, or a clip that is
    ///     otherwise admissible animates camera-facing presentation in a way
    ///     <see cref="BlendAnimationPresentationAdmission" />
    ///     refuses (whatever the clip's track kinds: that refusal never drops a clip).
    /// </exception>
    internal static bool Validate(ModelDocument document, CancellationToken token,
        BlendGrannySrtPreparation? preparation = null)
    {
        RequireSupportedGranny2Source(document, token);
        return ValidateCore(document, preparation, null, false, token);
    }

    /// <summary>Admits bounded numeric preparation for an explicitly pending plan without granting package execution.</summary>
    /// <remarks>
    ///     A Granny 1 document on this branch is a direct-route candidate (<see cref="BlendDirectRigGranny1Source" />):
    ///     its tracks become editable Bezier channels from the measured rests at write time, so no sampled matrix
    ///     lowering is built for them here and the candidate cache stays empty.
    /// </remarks>
    internal static bool ValidateForNativePreparation(ModelDocument document, BlendNativeHierarchyLayout layout,
        BlendGrannySrtPreparation preparation, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(preparation);
        layout.RequireSource(document);
        var directGranny1 = BlendDirectRigGranny1Source.IsCandidate(document, token);
        BlendNativeAdmission.RequireGeometryProfile(document, directGranny1, token);
        return ValidateCore(document, preparation, layout, directGranny1, token);
    }

    /// <summary>Applies the common numeric, metadata and importer resource limits after the appropriate source ownership gate.</summary>
    /// <param name="document">The source.</param>
    /// <param name="preparation">The optional plan-owned candidate cache.</param>
    /// <param name="nativeLayout">The native layout, or null for the ordinary route.</param>
    /// <param name="directGranny1">Whether Granny 1 tracks are written by the direct route, so they are not lowered here.</param>
    /// <param name="token">Cancels the traversal.</param>
    private static bool ValidateCore(ModelDocument document, BlendGrannySrtPreparation? preparation,
        BlendNativeHierarchyLayout? nativeLayout, bool directGranny1, CancellationToken token)
    {
        long bytes = 0, keys = 0, metadataBytes = 0, nativeBytes = 0;
        var hasNativeClips = false;
        var skins = nativeLayout is null ? BlendAnimationSkinAdmission.Create(document, token) : null;
        var presentation = BlendAnimationPresentationAdmission.Create(document, token);
        var rotationModes = new Dictionary<int, string>();
        var owners = new HashSet<(int Node, bool Morph)>();
        var propertyOwners = new HashSet<ScenePropertyTarget>();
        var materialFanouts = document.Animations.Any(static clip => clip.PropertyTracks.Count != 0)
            ? BlendAnimationPropertyAdmission.MaterialFanouts(document, token)
            : [];
        long restBytes = 0;
        long visibilityBytes = 0;
        var nativeClipCount = 0;
        for (var index = 0; index < document.Animations.Count; index++)
        {
            token.ThrowIfCancellationRequested();
            var clip = document.Animations[index];
            // The ordinary reason comes first, so a clip the base admission already dropped or refused keeps that outcome.
            // A presentation reason on an otherwise admissible clip refuses the whole export whatever its track kinds,
            // never becoming a dropped clip.
            var reason = nativeLayout is null
                ? OrdinaryReason(document, clip, skins, token)
                : UnsupportedForNative(document, clip, nativeLayout, presentation, token);
            if (reason is null && presentation.Unsupported(clip, token) is { } presentationReason)
            {
                throw new NotSupportedException(
                    $"Animation {index} animates camera-facing presentation that cannot be published: {presentationReason}");
            }

            if (reason is not null)
            {
                if (nativeLayout is not null)
                {
                    throw new NotSupportedException(
                        $"Original native animation {index} cannot be published completely: {reason}");
                }

                if (clip.TransformTracks.Any(static track => track.GrannyCurve is not null) ||
                    clip.MatrixTracks.Any(static track => track.GrannySrt is not null))
                {
                    throw new NotSupportedException(
                        $"Animation {index} declares Granny controls that cannot be published: {reason}");
                }

                // A Squad clip is typed like Euler, property and per-target morph clips: the certificate's own refusal reason,
                // under either normalization policy, refuses the whole export instead of silently dropping the clip.
                if (clip.TransformTracks.Any(static t => t.Interpolation == SceneInterpolation.GamebryoSquad))
                {
                    throw new NotSupportedException(
                        $"Animation {index} declares Gamebryo Squad that cannot be published: {reason}");
                }

                if (clip.EulerRotationTracks.Count != 0 || clip.PropertyTracks.Count != 0 ||
                    clip.MorphTargetTracks.Count != 0)
                {
                    throw new NotSupportedException(
                        $"Animation {index} declares Euler rotation, property or per-target morph tracks that cannot be published: {reason}");
                }

                continue;
            }

            var duration = Duration(clip, token);
            hasNativeClips = true;
            nativeClipCount++;
            if (duration > MaximumDurationSeconds)
            {
                throw new NotSupportedException("The Blender animation exceeds the supported native frame domain.");
            }

            foreach (var curve in BlendAnimationCurves.Enumerate(clip))
            {
                token.ThrowIfCancellationRequested();
                if (curve.State == SceneAnimationChannelState.NotDriven ||
                    (directGranny1 && curve.MatrixTrack?.GrannySrt is not null))
                {
                    continue;
                }

                if (curve.Property is "Rotation" or "EulerRotation")
                {
                    if (rotationModes.TryGetValue(curve.Node, out var mode) && mode != curve.Property)
                    {
                        throw new NotSupportedException(
                            "A Blender action owner cannot mix native Euler and quaternion rotation modes across clips.");
                    }

                    rotationModes[curve.Node] = curve.Property;
                }

                var (times, values, interpolation, segments) = BlendAnimationCurves.Lower(curve, token, preparation);
                // The same exact rest lanes the package mapper writes (see BlendAnimationPresentationAdmission.Pin).
                values = presentation.Pin(curve, values, interpolation, token);
                var count = times.Count;
                var cubic = interpolation == SceneInterpolation.CubicSpline;
                keys += count;
                bytes += count * (1L + curve.Width * (cubic ? 3L : 1L)) * sizeof(float);
                bytes += (segments?.Count ?? 0) * (long)sizeof(int);
                var morph = curve.Property == "MorphWeights";
                var mesh = morph ? document.Meshes[document.Nodes[curve.Node].MeshIndex!.Value] : null;
                var fanout = curve.Target is { Kind: not ScenePropertyKind.NodeVisibility } materialTarget
                    ? materialFanouts[materialTarget.Index]
                    : mesh?.Primitives.Count ?? 1;
                nativeBytes += checked(count * (long)curve.Width * fanout * 80);
                if (curve.Target is { } propertyTarget)
                {
                    if (propertyOwners.Add(propertyTarget))
                    {
                        restBytes += checked(curve.Width * (long)fanout * 80);
                    }
                }
                else if (owners.Add((curve.Node, morph)))
                {
                    restBytes += (morph ? mesh!.Primitives[0].MorphTargets.Count * (long)fanout : 26) * 80;
                }

                if (curve.Target is { Kind: ScenePropertyKind.NodeVisibility } && visibilityBytes == 0)
                {
                    visibilityBytes = VisibilityDriverBytes(document, token);
                }

                if (keys > MaximumKeys ||
                    bytes + nativeBytes + restBytes * nativeClipCount + visibilityBytes > MaximumBytes)
                {
                    throw new NotSupportedException(
                        "The aggregate Blender animation payload exceeds its bounded key or byte budget.");
                }

                BlendAnimationNativeCurve.Validate(curve, times, values, interpolation, segments, token);
                // The importer proves rotation amplitudes on these exact packaged keys, including the bridges the
                // destination adds after Core's source certificate; refuse here what it would refuse there.
                BlendAnimationQuaternionDomain.Require(curve, times, values, interpolation, segments, token);
                if (curve.Property == "MorphWeights")
                {
                    var node = document.Nodes[curve.Node];
                    var defaults = node.MorphWeights ?? document.Meshes[node.MeshIndex!.Value].MorphWeights;
                    if (defaults is not null)
                    {
                        foreach (var value in defaults)
                        {
                            token.ThrowIfCancellationRequested();
                            if (value is < -10 or > 10)
                            {
                                throw new NotSupportedException(
                                    "Animated morph defaults exceed Blender's shape-key hard domain [-10, 10].");
                            }
                        }
                    }
                }
            }

            metadataBytes += Encoding.UTF8.GetByteCount(BlendAnimationMetadata.Create(clip, token));
            metadataBytes += Encoding.UTF8.GetByteCount(clip.ExtrasJson ?? string.Empty);
            if (metadataBytes > 4 * 1024 * 1024)
            {
                throw new NotSupportedException(
                    "Aggregate Blender animation metadata exceeds its bounded JSON budget.");
            }
        }

        if (hasNativeClips)
        {
            foreach (var node in document.Nodes)
            {
                token.ThrowIfCancellationRequested();
                if (node.MorphWeights is not { } weights)
                {
                    continue;
                }

                foreach (var value in weights)
                {
                    token.ThrowIfCancellationRequested();
                    if (value is < -10 or > 10)
                    {
                        throw new NotSupportedException(
                            "Per-instance morph defaults exceed Blender's shape-key hard domain [-10, 10].");
                    }
                }
            }
        }

        return hasNativeClips;
    }

    /// <summary>Retains authored duration and ordinary key endpoints; explicit playback bounds matrix source knots.</summary>
    /// <param name="clip">The source clip; resolving its duration does not admit its channels for export.</param>
    /// <param name="token">Cancels clock-window and inferred matrix-source extent traversal.</param>
    /// <returns>
    ///     For a clocked clip, the authored duration or, when none is declared, Core's
    ///     <see cref="SceneClockConversion.PlaybackWindow" /> rounded to Float32 (the clocks' own declared interval, the same
    ///     window the GLB writer uses); otherwise the largest ordinary authored duration and keyed endpoint in seconds.
    /// </returns>
    /// <remarks>
    ///     Without authored duration, matrix sources use Core's shared extent policy. A raw Granny 2 extent
    ///     is a candidate playback endpoint, not proof that all channels can sample the whole window. This does not
    ///     add endpoint holds, change source controls, or bypass the complete raw-source writer refusal.
    /// </remarks>
    internal static float Duration(SceneAnimation clip, CancellationToken token = default)
    {
        if (BlendAnimationClockCurves.HasClock(clip))
        {
            return clip.DurationSeconds ?? (float)SceneClockConversion.PlaybackWindow(clip, token).Seconds;
        }

        var result = clip.DurationSeconds ?? 0;
        foreach (var track in clip.TransformTracks)
        {
            if (track.State == SceneAnimationChannelState.Keyed && track.Times.Count > 0)
            {
                result = Math.Max(result, track.Times[^1]);
            }

            if (track.Spline is { } spline)
            {
                result = Math.Max(result, spline.StopSeconds);
            }

            if (track.GrannyCurve is { } granny && clip.DurationSeconds is null)
            {
                result = Math.Max(result, Math.Max(granny.Times[^1], granny.CurveDurationSeconds));
            }
        }

        foreach (var track in clip.EulerRotationTracks)
        foreach (var axis in new[] { track.X, track.Y, track.Z })
        {
            if (axis.State == SceneAnimationChannelState.Keyed && axis.Times.Count > 0)
            {
                result = Math.Max(result, axis.Times[^1]);
            }

            if (axis.Spline is { } spline)
            {
                result = Math.Max(result, spline.StopSeconds);
            }
        }

        foreach (var track in clip.MorphTracks)
        {
            if (track.Times.Count > 0)
            {
                result = Math.Max(result, track.Times[^1]);
            }
        }

        foreach (var track in clip.MorphTargetTracks)
        {
            if (track.Weight.State == SceneAnimationChannelState.Keyed && track.Weight.Times.Count > 0)
            {
                result = Math.Max(result, track.Weight.Times[^1]);
            }

            if (track.Weight.Spline is { } spline)
            {
                result = Math.Max(result, spline.StopSeconds);
            }
        }

        foreach (var track in clip.PropertyTracks)
        {
            if (track.Curve.State == SceneAnimationChannelState.Keyed && track.Curve.Times.Count > 0)
            {
                result = Math.Max(result, track.Curve.Times[^1]);
            }

            if (track.Curve.Spline is { } spline)
            {
                result = Math.Max(result, spline.StopSeconds);
            }
        }

        if (clip.DurationSeconds is null)
        {
            foreach (var track in clip.MatrixTracks)
            {
                result = Math.Max(result, (float)SceneClockConversion.MatrixSourceExtent(track, token));
            }
        }

        return result;
    }
}
