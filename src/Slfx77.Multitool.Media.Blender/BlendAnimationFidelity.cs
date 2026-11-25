// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using static Slfx77.Multitool.Media.Blender.BlendAdmissionRows;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>Classifies complete clips and native curve conversions while preserving pending evidence and source identities.</summary>
internal static class BlendAnimationFidelity
{
    /// <summary>Reports complete native clips separately from unsupported legacy clips and retained source declarations.</summary>
    /// <param name="document">The immutable source after numeric admission.</param>
    /// <param name="rows">The ordered fidelity rows receiving source-indexed animation outcomes.</param>
    /// <param name="cancellationToken">Cancels between clips and source declarations.</param>
    /// <param name="preparation">The plan-owned completed SRT conversions, independent of clip labels and metadata.</param>
    /// <param name="nativeLayout">
    ///     The proposed native layout, retaining every original clip as pending until complete geometry
    ///     is established.
    /// </param>
    /// <remarks>
    ///     A Granny 1 document with a native layout is a direct-route candidate
    ///     (<see cref="BlendDirectRigGranny1Source" />). Its plan builds no sampled matrix lowering and has no per-track
    ///     granny-srt rows: each Granny 1 track has a pending components row and each clip a pending held scale/shear
    ///     row, which <see cref="BlendDirectRigFidelity" /> resolves from the direct construction.
    /// </remarks>
    internal static void AddAnimationRows(ModelDocument document, List<ModelFidelityRow> rows,
        BlendGrannySrtPreparation preparation, BlendNativeHierarchyLayout? nativeLayout,
        CancellationToken cancellationToken)
    {
        var skins = nativeLayout is null ? BlendAnimationSkinAdmission.Create(document, cancellationToken) : null;
        var presentation = BlendAnimationPresentationAdmission.Create(document, cancellationToken);
        var directGranny1 = nativeLayout is not null &&
                            BlendDirectRigGranny1Source.IsCandidate(document, cancellationToken);
        Matrix4x4[]? worlds = null;
        for (var index = 0; index < document.Animations.Count; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var clip = document.Animations[index];
            var unsupported = nativeLayout is null
                ? BlendAnimationAdmission.Unsupported(document, clip, skins!, presentation, cancellationToken)
                : BlendAnimationAdmission.UnsupportedForNative(document, clip, nativeLayout, presentation,
                    cancellationToken);
            var supported = unsupported is null;
            var effects = supported
                ? presentation.Effects(clip, cancellationToken)
                : Array.Empty<BlendCameraFacingAnimationEffect>();
            if (nativeLayout is not null)
            {
                rows.Add(BlendNativeFidelity.Pending(new SceneElementRef(SceneElementKind.Animation, index), "clip",
                    "This complete original clip requires write-time native hierarchy and geometry comparison before numeric execution can be assessed."));
                if (directGranny1)
                {
                    rows.Add(BlendNativeFidelity.Pending(new SceneElementRef(SceneElementKind.Animation, index),
                        BlendDirectRigGranny1Source.HeldFeature,
                        "The Granny 1 scale/shear rows of this clip are written as a constant pose-bone scale; the direct preparation states their largest variation."));
                }
            }
            else
            {
                rows.Add(Row(new SceneElementRef(SceneElementKind.Animation, index), "clip",
                    supported ? ModelFidelityOutcome.Converted : ModelFidelityOutcome.Dropped,
                    supported ? BlendReasonCodes.AnimationNativeCurves : BlendReasonCodes.LaterCut1b,
                    supported
                        ? "Complete admitted channels become editable native actions on independent grids. Seconds map to Float32 frames at 32 FPS; cubic derivatives become free Bezier handles with native Float32 rounding. Animated skins retain affine inverse binds or joint-local identity, authored joint TRS including scale, and normalized complete influence lanes. Engine and renderer fidelity remain separate."
                        : F($"Clip '{Clip(clip.Name)}' is not written: {unsupported}")));
            }

            var target = new SceneElementRef(SceneElementKind.Animation, index);
            if (effects.Count != 0)
            {
                worlds ??= BlendNodeFidelity.WorldMatrices(document);
                foreach (var effect in effects)
                {
                    rows.Add(BlendNodeFidelity.CameraFacingEffectRow(target, document, effect, worlds));
                }
            }

            if (supported && clip.DurationSeconds is null && BlendAnimationClockCurves.HasClock(clip))
            {
                rows.Add(WindowRow(target, clip, cancellationToken));
            }

            if (clip.Clock is not null)
            {
                rows.Add(AnimationDeclaration(target, supported, "animation/clock"));
            }

            if (clip.Timing is not null)
            {
                rows.Add(AnimationDeclaration(target, supported, "animation/timing"));
            }

            if (clip.Events.Count != 0)
            {
                rows.Add(AnimationDeclaration(target, supported, "animation/events"));
            }

            if (clip.SourcePolicy is not null)
            {
                rows.Add(AnimationDeclaration(target, supported, "animation/source-policy"));
            }

            for (var track = 0; track < clip.TransformTracks.Count; track++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var channel = clip.TransformTracks[track];
                if (supported && channel.Property == SceneTransformProperty.Rotation &&
                    channel.State != SceneAnimationChannelState.NotDriven && channel.Spline is null &&
                    (channel.State != SceneAnimationChannelState.Keyed ||
                     channel.Interpolation is SceneInterpolation.Step or SceneInterpolation.Linear))
                {
                    var sampled = channel.State == SceneAnimationChannelState.Keyed &&
                                  channel.Interpolation == SceneInterpolation.Linear && channel.Times.Count > 1;
                    rows.Add(Row(target, F($"animation/transform-tracks/{track}/rotation"),
                        sampled ? ModelFidelityOutcome.Approximated : ModelFidelityOutcome.Converted,
                        BlendReasonCodes.AnimationQuaternionComponents,
                        sampled
                            ? "Source spherical interpolation becomes bounded component-LINEAR quaternion F-curves, normalized by Blender. Analytic subdivision and Float32/time allowances certify at most 0.1 degree under the documented arithmetic premise; source amplitudes and shortest-path hemisphere behavior are retained during interpolation."
                            : "Held quaternion keys are normalized without changing their orientation and bound to native quaternion F-curves.",
                        sampled
                            ? new ModelFidelityBounds("quaternion orientation", "degrees",
                                SceneQuaternionComponentConversion.MaximumAngularErrorDegrees,
                                SceneQuaternionComponentConversion.MaximumAngularErrorDegrees)
                            : null));
                }

                if (channel.Clock is not null)
                {
                    rows.Add(AnimationDeclaration(target, supported, F($"animation/transform-tracks/{track}/clock")));
                }

                if (channel.GrannyCurve is not null)
                {
                    rows.Add(AnimationDeclaration(target, supported, F($"animation/transform-tracks/{track}/granny")));
                }

                if (channel.State != SceneAnimationChannelState.Keyed)
                {
                    rows.Add(AnimationDeclaration(target, supported, F($"animation/transform-tracks/{track}/state")));
                }

                if (channel.State == SceneAnimationChannelState.Keyed && channel.StaticValue is not null)
                {
                    rows.Add(AnimationDeclaration(target, supported,
                        F($"animation/transform-tracks/{track}/fallback")));
                }

                if (channel.State == SceneAnimationChannelState.Keyed &&
                    channel.Interpolation is SceneInterpolation.Hermite or SceneInterpolation.Tbc)
                {
                    rows.Add(AnimationDeclaration(target, supported,
                        F($"animation/transform-tracks/{track}/interpolation")));
                }

                if (channel.Spline is not null || (channel.State == SceneAnimationChannelState.Keyed &&
                                                   channel.Interpolation == SceneInterpolation.BSpline))
                {
                    rows.Add(AnimationDeclaration(target, supported, F($"animation/transform-tracks/{track}/spline")));
                }
            }

            for (var track = 0; track < clip.MorphTracks.Count; track++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (clip.MorphTracks[track].Interpolation is SceneInterpolation.Hermite or SceneInterpolation.Tbc)
                {
                    rows.Add(
                        AnimationDeclaration(target, supported, F($"animation/morph-tracks/{track}/interpolation")));
                }

                if (clip.MorphTracks[track].Clock is not null)
                {
                    rows.Add(AnimationDeclaration(target, supported, F($"animation/morph-tracks/{track}/clock")));
                }
            }

            for (var track = 0; track < clip.MatrixTracks.Count; track++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var matrixNode = document.Nodes[clip.MatrixTracks[track].NodeIndex];
                if (nativeLayout is not null && clip.MatrixTracks[track].Granny2Srt is not null)
                {
                    rows.Add(BlendNativeFidelity.Pending(target, F($"animation/matrix-tracks/{track}/components"),
                        "Raw Granny 2 controls and source clocks require complete adaptive native-key preparation and phase geometry comparison."));
                }
                else if (directGranny1 && clip.MatrixTracks[track].GrannySrt is not null)
                {
                    rows.Add(BlendNativeFidelity.Pending(target, F($"animation/matrix-tracks/{track}/components"),
                        "Granny 1 knot spans become editable Bezier channels once Blender has measured the armature rests."));
                }
                else if (supported && BlendBillboardConstraints.IsCameraFacing(matrixNode) &&
                         matrixNode.LocalTrs is null)
                {
                    rows.Add(Row(target, F($"animation/matrix-tracks/{track}/components"),
                        ModelFidelityOutcome.Converted, BlendReasonCodes.AnimationMatrixLocation,
                        "Every key keeps the camera-facing node's rest basis, so the curve's translation lanes (M41..M43) drive the decomposed controller's location F-curves; the constant basis stays in the controller's decomposed rotation and scale and any shear residual on the constant pivot empty, never applied twice. Source endpoint and knot-selection policies are retained on representable Float32 times; discontinuities may use adjacent-float bridges."));
                }
                else if (supported && clip.MatrixTracks[track].GrannySrt is null)
                {
                    rows.Add(Row(target, F($"animation/matrix-tracks/{track}/components"),
                        ModelFidelityOutcome.Converted, BlendReasonCodes.AnimationMatrixComponents,
                        "The full affine curve drives native parent-inverse matrix components without TRS decomposition. Source endpoint and knot-selection policies are retained on representable Float32 times; discontinuities may use adjacent-float bridges. Bounded coefficient conversion does not establish a world-position or engine-arithmetic error bound."));
                }

                if (clip.MatrixTracks[track].Clock is not null)
                {
                    rows.Add(AnimationDeclaration(target, supported, F($"animation/matrix-tracks/{track}/clock")));
                }
            }

            for (var track = 0; track < clip.PropertyTracks.Count; track++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var property = clip.PropertyTracks[track];
                if (supported)
                {
                    rows.Add(Row(target, F($"animation/property-tracks/{track}/binding"),
                        ModelFidelityOutcome.Converted, BlendReasonCodes.AnimationPropertyBindings,
                        property.Target.Kind == ScenePropertyKind.NodeVisibility
                            ? "Native scalar actions drive inherited node visibility while transform controllers continue evaluating; clip switching restores authored local rest visibility."
                            : "Native node-tree actions drive source factors and exact texture-layer occurrences before the existing material program, across all material variants. Clip switching restores authored defaults. Existing shading and source-lighting qualification still applies."));
                }

                if (property.Clock is not null)
                {
                    rows.Add(AnimationDeclaration(target, supported, F($"animation/property-tracks/{track}/clock")));
                }
            }

            if (supported)
            {
                foreach (var curve in BlendAnimationCurves.Enumerate(clip))
                {
                    if ((nativeLayout is not null && curve.MatrixTrack?.Granny2Srt is not null) ||
                        (directGranny1 && curve.MatrixTrack?.GrannySrt is not null))
                    {
                        continue;
                    }

                    if (curve.State == SceneAnimationChannelState.Keyed && BlendAnimationClockCurves.HasClock(curve))
                    {
                        AddClockRows(rows, target, curve, cancellationToken);
                    }

                    if (curve.Spline is not null)
                    {
                        rows.Add(SplineRow(target, curve, cancellationToken));
                    }
                    else if (curve.TransformTrack?.GrannyCurve is not null)
                    {
                        rows.AddRange(BlendAnimationGrannyFidelity.Rows(target, curve, cancellationToken));
                    }
                    else if (curve.MatrixTrack?.GrannySrt is not null)
                    {
                        rows.AddRange(
                            BlendAnimationGrannySrtFidelity.Rows(target, curve, cancellationToken, preparation));
                    }
                    else if (BlendAnimationQuaternionCurves.IsPolynomial(curve))
                    {
                        rows.Add(QuaternionPolynomialRow(target, curve, cancellationToken));
                    }
                    else if (BlendAnimationGamebryoCurves.IsGamebryo(curve))
                    {
                        rows.Add(GamebryoRow(target, curve, cancellationToken));
                    }
                    else if (BlendAnimationGamebryoSquadCurves.IsSquad(curve))
                    {
                        rows.Add(GamebryoSquadRow(target, curve, cancellationToken));
                    }

                    if (curve.State != SceneAnimationChannelState.NotDriven &&
                        NativeOrdinateRow(target, curve, cancellationToken) is { } ordinates)
                    {
                        rows.Add(ordinates);
                    }

                    if (BlendAnimationQuaternionSigns.Applies(curve) &&
                        SignContinuityRow(target, curve, cancellationToken) is { } signs)
                    {
                        rows.Add(signs);
                    }
                }
            }
        }
    }

    /// <summary>Reports cubic derivatives written as zero because Blender's Float32 handle ordinate rounds onto the key.</summary>
    /// <param name="target">The original animation identity.</param>
    /// <param name="curve">An admitted driven channel.</param>
    /// <param name="token">Cancels the same lowering admission validated and the package mapper writes.</param>
    /// <returns>An Approximated row bounded in units of each key's Float32 spacing, or null when no ordinate was erased.</returns>
    /// <remarks>
    ///     The row carries its count only in the text; a consumer that needs the count derives it from the package
    ///     streams (zero derivatives on active cubic spans), independently of this report.
    /// </remarks>
    private static ModelFidelityRow? NativeOrdinateRow(SceneElementRef target, BlendAnimationCurve curve,
        CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        // Typed SRT emits LINEAR/STEP matrix lanes without cubic handle ordinates.
        if (curve.MatrixTrack?.GrannySrt is not null)
        {
            return null;
        }

        var evidence = BlendAnimationCurves.LowerNative(curve, token).Ordinates;
        if (evidence.Count == 0)
        {
            return null;
        }

        return Row(target,
            F($"animation/{curve.SourceDomain}/{curve.SourceTrack}/{curve.ComponentOffset}/native-ordinates"),
            ModelFidelityOutcome.Approximated, BlendReasonCodes.AnimationNativeOrdinates,
            F(
                $"Blender stores each cubic handle ordinate in Float32. On {evidence.Count} handle(s) the source displacement (derivative times one third of the key interval; largest {evidence.MaximumDisplacement:R} at the key at {evidence.WorstSeconds:R} s) is at most half the Float32 spacing of its key plus a binary64 tie allowance of 2^-29 of it (largest ratio {evidence.MaximumSpacingRatio:R}), so the stored ordinate equals the key whatever derivative is supplied. The package writes those derivatives as zero instead of refusing; the saved Blender curve is numerically identical. By the Bernstein convex hull the curve moves by at most that displacement, and by at most 3/8 of the larger adjacent key spacing plus the same tie allowance. Other handles keep their native Float32 rounding; engine and Blender evaluation arithmetic are separate."),
            new ModelFidelityBounds("erased native Bezier ordinate", "Float32 key spacing",
                BlendAnimationNativeOrdinates.MaximumSpacingRatio, evidence.MaximumSpacingRatio));
    }

    /// <summary>Reports retiming and prior conversion together while retaining independent output-key placement evidence.</summary>
    /// <remarks>
    ///     Where the imperceptible time tier admitted spans, their induced value error joins the retiming row's
    ///     observed error and their value at the tier's full time bound raises its declared bound, and a
    ///     <c>clock-retiming/time</c> row states the time approximation in seconds.
    /// </remarks>
    private static void AddClockRows(List<ModelFidelityRow> rows, SceneElementRef target, BlendAnimationCurve curve,
        CancellationToken token)
    {
        var output = BlendAnimationClockCurves.Lower(curve, token);
        var tier = output.TimeTier;
        var precision = output.Precision;
        var combined = precision.Combined(tier.Used ? Math.Max(output.ValueError, tier.ValueError) : output.ValueError);
        var limit = tier.Used ? Math.Max(precision.Maximum, precision.Combined(tier.ValueBound)) : precision.Maximum;
        var feature = F($"animation/{curve.SourceDomain}/{curve.SourceTrack}/{curve.ComponentOffset}/clock-retiming");
        const string description =
            "Composed source clocks drive native component curves over the clip's playback window (its authored duration, or without one the clocks' own declared window stated by the playback-window row), including intermediate Float32 mapping, negative rates and exact STEP boundaries. The bound includes prior source conversion, clock arithmetic and any explicitly bounded collapsed matrix-handle conversion. Remaining native key/handle rounding, evaluation, playback quantization and world-space amplification require separate qualification. Raw quaternion knots are not normalized or treated as spherical keys.";
        rows.Add(Row(target, feature, combined > 0 ? ModelFidelityOutcome.Approximated : ModelFidelityOutcome.Converted,
            BlendReasonCodes.AnimationClockCurves,
            tier.Used
                ? description +
                  F(
                      $" On {tier.Spans} span(s) the source clock rounds and no narrower span meets the {precision.Maximum:R} {precision.Unit} allowance, so the imperceptible time tier draws a smooth affine retime instead of held runs (the time row): the reached derivative hull times the certified time error of at most {tier.TimeErrorSeconds:R} s induces at most {tier.ValueError:R} {precision.Unit} there, and at most {tier.ValueBound:R} {precision.Unit} at the tier's full {tier.TimeBoundSeconds:R} s, which is this row's declared bound.")
                : description,
            new ModelFidelityBounds(precision.Domain, precision.Unit, limit, combined)));
        rows.Add(Row(target, feature + "/key-placement",
            output.KeyErrorUlp > 0 ? ModelFidelityOutcome.Approximated : ModelFidelityOutcome.Converted,
            BlendReasonCodes.AnimationClockCurves,
            "Clock-generated keys retain the shared independent Float32 time-placement bound. Adjacent-float discontinuity bridges are defined on representable source playback times, not arbitrary real subframes.",
            new ModelFidelityBounds("output key placement", "Float32 ULP", SceneClockConversion.MaximumKeyTimeErrorUlp,
                output.KeyErrorUlp)));
        if (tier.Used)
        {
            rows.Add(Row(target, feature + "/time", ModelFidelityOutcome.Approximated,
                BlendReasonCodes.AnimationClockTime,
                F(
                    $"The engine evaluates this clock in Float32, so its source time is a staircase of Float32 steps around the ideal affine time. On {tier.Spans} span(s) the native curve follows the ideal affine time instead of reproducing each step: the certified difference is at most {tier.TimeErrorSeconds:R} s, within the imperceptible time tier of {tier.TimeBoundSeconds:R} s (owner ruling 2026-09-27: 2^-11 s, about 3% of a 60 Hz frame). Held runs are not used there even where they would fit the key budget. The induced channel error is on the clock-retiming row. A clock whose time error exceeds the tier keeps exact held runs or refuses."),
                new ModelFidelityBounds("source clock time: engine Float32 clock versus the exported affine time",
                    "seconds",
                    tier.TimeBoundSeconds, tier.TimeErrorSeconds)));
        }
    }

    /// <summary>States the source of a clocked clip's window when the clip declares no duration.</summary>
    /// <param name="target">The original animation identity.</param>
    /// <param name="clip">The admitted clocked clip without an authored duration.</param>
    /// <param name="token">Cancels the clock-window traversal.</param>
    /// <returns>A conversion row naming Core's window rule, its length and what happens after it.</returns>
    /// <remarks>
    ///     The window is the clocks' own declared interval, never an inferred playback period, and is the same window
    ///     the GLB writer chooses for the clip. A clip with an authored duration keeps that duration and no such row.
    /// </remarks>
    private static ModelFidelityRow WindowRow(SceneElementRef target, SceneAnimation clip, CancellationToken token)
    {
        var window = SceneClockConversion.PlaybackWindow(clip, token);
        var seconds = BlendAnimationAdmission.Duration(clip, token);
        var rule = clip.Clock is not null
            ? "one period of the clip clock: one interval for Loop, out and back for Reverse, and until it reaches its far endpoint for Clamp; track clocks inside repeat with it"
            : window.Repeats
                ? "the smallest multiple, up to 64, of the longest repeating track-clock period that covers every track's extent (clock extents and unclocked last keys) and that every repeating period divides"
                : "the longest track extent: each clock's extent and each unclocked track's last key";
        var after = !window.Repeats
            ? "No clock repeats, so the action holds its final value after the window exactly as the source does."
            : window.Commensurate
                ? "The repeating cycle beyond the window is not played; the clocks remain in the action metadata, and a player repeating the action every window restarts every track together."
                : "The repeating track periods have no common multiple within 64 repetitions, so the window is the longest extent; a player repeating the action restarts every track together, which the source does not.";
        return Row(target, "animation/playback-window", ModelFidelityOutcome.Converted,
            BlendReasonCodes.AnimationClockWindow,
            F(
                $"The clip declares no duration, so its native playback window of {seconds:R} s is its clocks' own declared interval, not an inferred playback period: {rule}. The GLB writer uses the same window (Core SceneClockConversion.PlaybackWindow). {after}"));
    }

    /// <summary>Reports the source sampler and derived coefficient allowance separately from native runtime arithmetic.</summary>
    /// <param name="target">The original animation identity.</param>
    /// <param name="curve">The admitted source-signed Gamebryo counter-warp curve.</param>
    /// <param name="token">Cancels continuous coefficient and normalization proof.</param>
    /// <returns>An angular approximation row retaining the precise interpolation identity.</returns>
    private static ModelFidelityRow GamebryoRow(SceneElementRef target, BlendAnimationCurve curve,
        CancellationToken token)
    {
        var analysis = SceneGamebryoComponentConversion.Analyze(BlendAnimationGamebryoCurves.SourceTrack(curve), token);
        return Row(target, F($"animation/{curve.SourceDomain}/{curve.SourceTrack}/rotation"),
            ModelFidelityOutcome.Approximated, BlendReasonCodes.AnimationGamebryoQuaternion,
            "Source-signed Gamebryo counter-warp becomes native raw component curves. The continuous angular bound includes the measured source Float32 sampler, final source normalization and stored derivative conversion. It excludes native Bezier handle/runtime arithmetic, playback quantization and world-space amplification. Original keys, signs and interpolation remain source data and metadata; this does not implement Squad or engine matrix-amplitude behavior.",
            new ModelFidelityBounds("normalized Gamebryo rotation", "degrees", .1,
                analysis.MaximumAngularErrorDegrees));
    }

    /// <summary>Reports the Core Squad certificate's observed bound for native normalized component interpolation.</summary>
    /// <param name="target">The original animation identity.</param>
    /// <param name="curve">The admitted Gamebryo Squad curve, under either normalization policy.</param>
    /// <param name="token">Cancels the certificate traversal.</param>
    /// <returns>
    ///     An angular approximation row mirroring the GLB <c>animation.gamebryo-squad-converted</c> row; for the Xbox 360
    ///     estimate policy it names the sampled unit-normalization center, the hardware-estimate term and its premises.
    /// </returns>
    /// <exception cref="NotSupportedException">The track is no longer admitted by the certificate.</exception>
    private static ModelFidelityRow GamebryoSquadRow(SceneElementRef target, BlendAnimationCurve curve,
        CancellationToken token)
    {
        var analysis = BlendAnimationGamebryoSquadCurves.Analyze(curve, token);
        const string playback =
            "Consecutive keys have provably positive dot products and at least 2e-4 frame spacing at 32 FPS. It excludes native F-curve evaluation arithmetic, playback quantization and world-space amplification. Authored keys, inner points and signs remain source data; the original interpolation, normalization policy and inner points remain in action metadata.";
        var description = curve.TransformTrack?.GamebryoSquadPolicy == SceneGamebryoSquadPolicy.Xbox360Estimate
            ? F(
                $"Gamebryo Squad rotation under the Xbox 360 estimate policy becomes adaptive component-LINEAR quaternion F-curves, or a single STEP hold, every key the normalized output of the sampled unit-normalization center (the RE-24 Float32 operations with each VMX128 reciprocal-square-root estimate replaced by an exactly rounded 1/sqrt) at an exact Float32 source time; Blender normalizes during evaluation. The continuous 0.1-degree bound covers the nested normalization curve and its Float32 rounding through interval Taylor arithmetic, the preceding-segment internal key, unequal key magnitudes and output quaternion precision, also charges the slerp term Blender's normalized component interpolation does not need, so it is conservative here, and adds to every accepted leaf the hardware-estimate term, the reach of the estimate's error from the center through the outer blend (largest {analysis.MaximumEstimateDegrees:G3} degrees, also in action metadata as gamebryoSquadEstimateDegrees). {SceneGamebryoSquadCertificate.Xbox360EstimatePremise} {playback}")
            : "Gamebryo Squad rotation becomes adaptive component-LINEAR quaternion F-curves, or a single STEP hold, every key the normalized PC Float32 sampler output at an exact Float32 source time; Blender normalizes during evaluation. The continuous 0.1-degree bound covers the nested FastNormalize curve and its Float32 rounding through interval Taylor arithmetic, the preceding-segment internal key, unequal key magnitudes and output quaternion precision, and also charges the slerp term Blender's normalized component interpolation does not need, so it is conservative here. " +
              playback;
        return Row(target, F($"animation/{curve.SourceDomain}/{curve.SourceTrack}/rotation"),
            ModelFidelityOutcome.Approximated, BlendReasonCodes.AnimationGamebryoSquad, description,
            new ModelFidelityBounds("Gamebryo Squad rotation", "degrees", .1, analysis.MaximumErrorDegrees));
    }

    /// <summary>Separates raw quaternion coefficient conversion from native curve storage and evaluation arithmetic.</summary>
    /// <param name="target">The original source animation identity.</param>
    /// <param name="curve">The admitted cubic quaternion source with unchanged signs and amplitudes.</param>
    /// <param name="token">Cancels the bounded continuous coefficient proof.</param>
    /// <returns>The coefficient conversion classification and its separately scoped angular bound.</returns>
    private static ModelFidelityRow QuaternionPolynomialRow(SceneElementRef target, BlendAnimationCurve curve,
        CancellationToken token)
    {
        var analysis =
            SceneQuaternionPolynomialAdmission.Analyze(curve.Times, curve.Values, curve.Interpolation, token);
        var error = analysis.MaximumAngularErrorDegrees;
        return Row(target, F($"animation/{curve.SourceDomain}/{curve.SourceTrack}/rotation"),
            error > 0 ? ModelFidelityOutcome.Approximated : ModelFidelityOutcome.Converted,
            BlendReasonCodes.AnimationQuaternionPolynomial,
            "Raw quaternion component polynomials become native curves with unchanged source signs and amplitudes; only Hermite tangent units are converted. A separate sign-continuity row reports any keys negated after an adjacent-Float32 bridge. Normalization occurs during evaluation. The continuous coefficient bound excludes source sampling, native Bezier handle/storage/runtime arithmetic and world-space amplification; original declarations remain metadata.",
            new ModelFidelityBounds("normalized quaternion polynomial reference", "degrees", .1, error));
    }

    /// <summary>Reports the adjacent-Float32 LINEAR bridges at which later quaternion keys are negated, when there are any.</summary>
    /// <param name="target">The original animation identity.</param>
    /// <param name="curve">An admitted channel for which <see cref="BlendAnimationQuaternionSigns.Applies" /> holds.</param>
    /// <param name="token">Cancels the lowering and the key traversal.</param>
    /// <returns>A Converted row naming the number of sign changes, or null when the lowered keys need none.</returns>
    /// <remarks>
    ///     The caller selects channels with the same predicate <see cref="BlendAnimationCurves.Lower" /> uses, and the
    ///     count is taken on the same bridged buffers it continues, so the row appears exactly when the packaged values differ
    ///     from them.
    /// </remarks>
    private static ModelFidelityRow? SignContinuityRow(SceneElementRef target, BlendAnimationCurve curve,
        CancellationToken token)
    {
        var lowered = BlendAnimationCurves.LowerBridged(curve, token);
        var count = BlendAnimationQuaternionSigns.Count(lowered.Times, lowered.Values, lowered.Interpolation,
            lowered.SegmentInterpolations, token);
        if (count == 0)
        {
            return null;
        }

        return Row(target,
            F($"animation/{curve.SourceDomain}/{curve.SourceTrack}/{curve.ComponentOffset}/sign-continuity"),
            ModelFidelityOutcome.Converted, BlendReasonCodes.AnimationQuaternionSignContinuity,
            F(
                $"{count} adjacent-Float32 LINEAR bridge(s), where the value changes at one instant (a Loop wrap) and no Float32 frame lies between the two keys, join quaternion keys with a negative dot product; component interpolation between them would take the long way, through a zero-length quaternion when both keys are the same orientation. Each such bridge reverses the sign of its later key and every key after it, value and cubic tangents, so successive bridges alternate. Each key keeps its orientation, every span after a bridge keeps its normalized curve, and Blender evaluates no frame inside a bridge, so no pose the action evaluates alone at full influence changes; NLA blending at partial influence or in Combine mode depends on key signs, as it already does on source signs. Source keys, signs and interpolation remain unchanged in the document and metadata."));
    }

    /// <summary>Declares derived spline storage precision independently of native evaluation and world-space amplification.</summary>
    private static ModelFidelityRow SplineRow(SceneElementRef target, BlendAnimationCurve curve,
        CancellationToken token)
    {
        var analysis = SceneBSplineComponentConversion.Analyze(curve.Spline!, token);
        var rotation = curve.Property == "Rotation";
        var error = rotation ? SceneQuaternionBSplineAdmission.Analyze(curve.Spline!, analysis.Error, token)
                .MaximumAngularErrorDegrees
            : analysis.Error > 0 ? Math.BitIncrement(analysis.Error / analysis.Magnitude) : 0;
        var bounds = new ModelFidelityBounds(
            rotation
                ? "normalized spline reference rotation"
                : "local spline components / max(1, source control magnitude)",
            rotation ? "degrees" : "ratio", rotation ? .1 : .000001, error);
        return Row(target,
            F($"animation/{curve.SourceDomain}/{curve.SourceTrack}/{curve.ComponentOffset}/spline-conversion"),
            error > 0 ? ModelFidelityOutcome.Approximated : ModelFidelityOutcome.Converted,
            BlendReasonCodes.AnimationSplineComponents,
            "Analytic source spans become native component curves without replacing, normalizing or hemisphere-adjusting source controls, except that quaternion keys after a negative-dot adjacent-Float32 bridge are negated, which a separate sign-continuity row reports. Quaternion components normalize only during native evaluation. The coefficient/time certificate excludes native Bezier storage/evaluation arithmetic and amplification by scene transforms; original encoding remains in the source document and exact dump.",
            bounds);
    }

    /// <summary>Reports whether a source declaration accompanies an admitted clip or remains explicitly omitted.</summary>
    /// <param name="target">The original clip index, independent of duplicate labels.</param>
    /// <param name="supported">Whether the complete clip is imported as native numeric actions.</param>
    /// <param name="feature">The exact clip or ordered-track declaration being omitted.</param>
    /// <returns>A source metadata or dropped row without implying engine-policy execution.</returns>
    private static ModelFidelityRow AnimationDeclaration(SceneElementRef target, bool supported, string feature)
    {
        return Row(target, feature, supported ? ModelFidelityOutcome.Metadata : ModelFidelityOutcome.Dropped,
            supported ? BlendReasonCodes.AnimationSourceMetadata : BlendReasonCodes.LaterCut1b,
            supported
                ? "Original source declarations are retained on the action as metadata; timing does not rescale stored seconds, and events, fallback, priority and accumulation policy are not executed. Driven numeric curves are carried separately."
                : "This source declaration is not serialized because the complete clip has no implemented native Blender representation.");
    }
}
