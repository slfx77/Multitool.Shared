// SPDX-License-Identifier: 0BSD

using System.Diagnostics.CodeAnalysis;
using Bound = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Encloses an actual validated source document's mixed local, world and palette evaluation.</summary>
/// <remarks>
///     Reuses the original pose evaluator's source identity and parent validation, native clock partitions,
///     whole-domain curve/pose checks and established matrix arithmetic. No new source or playback owner is created.
///     Ordinary animated local evaluation is supplied by its existing qualified enclosure provider. Bounds always
///     describe the same inclusive stored-Float32 output-time window; a large box may conservatively refuse finite
///     arithmetic.
///     Morph/property channel evaluation and deformation are outside this transform-only admission.
///     Source world bounds can feed SceneHierarchyArithmeticCertificate.EncloseSourceWorlds, but actual emitted
///     destination factors, position/normal errors and output transforms remain independent obligations.
/// </remarks>
public static class SceneSourcePoseBounds
{
    /// <summary>Maximum aggregate node, skin, joint, channel, native source-cell and optional composition work per request.</summary>
    public const int MaximumWorkItems = 1_048_576;

    /// <summary>Encloses rest or clip transforms at every stored Float32 output instant in the requested window.</summary>
    /// <param name="evaluator">The existing validated evaluator; its exact document is retained without cloning.</param>
    /// <param name="animationIndex">Original animation index, or null for rest without clip sampling/finalization.</param>
    /// <param name="startSeconds">Finite nonnegative inclusive output time; negative zero is not admitted.</param>
    /// <param name="stopSeconds">Finite inclusive output end, at least the start.</param>
    /// <param name="encloseOrdinaryLocal">
    ///     Required once per driven non-native node. Receives the original node index
    ///     and this request's output endpoints. It must enclose the complete, defined, stored Float32 local output after
    ///     all that node's ordinary channels and basis operations, including clip/track clocks. The adapter checks
    ///     finite storage compatibility but cannot prove the callback's sampler or correspondence.
    /// </param>
    /// <param name="maximumWorkItems">Positive aggregate limit no greater than MaximumWorkItems, checked before growth.</param>
    /// <param name="cancellationToken">Cancels preflight, callbacks, source partitions, composition and publication.</param>
    /// <returns>Immutable source ranges in original node/skin order; no partial result is published.</returns>
    /// <exception cref="ArgumentNullException">The evaluator is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The index, output window, work limit or reached source domain is invalid.</exception>
    /// <exception cref="ArgumentException">A callback returns null or a hull with no stored Float32 value.</exception>
    /// <exception cref="NotSupportedException">
    ///     Work is exhausted, a required local provider is absent or finite source
    ///     arithmetic cannot be proved.
    /// </exception>
    /// <exception cref="ArithmeticException">Required original arithmetic or a Float32 store is nonfinite.</exception>
    /// <exception cref="OperationCanceledException">No completed result is published after cancellation.</exception>
    /// <remarks>
    ///     General binary64 or continuous output-time mapping requires separate correspondence evidence. This method
    ///     does not claim that morph/property samplers or vertex deformation succeed because transforms are admitted.
    ///     For N nodes, J joints, T channels and W source cells, adapter work is O(N+J+T+W*(log K+Q)), plus the existing
    ///     bounded clock searches and external callback costs; K is the largest native control count. Q consists of
    ///     fixed image stages, each visiting at most 256 complete stored-norm values or quaternion tuples per cell.
    ///     This bounded work belongs to the existing source-cell charge and is canceled between values or tuples
    ///     without partial publication.
    ///     Space is O(N+J+W), excluding caller callback storage. Reuses immutable document data and bounds
    ///     before allocation. Optional completed palette refinement is a separate explicit operation.
    ///     Native transform completeness uses stored Float32 operands: between stores, products have grid at least
    ///     2^-298 and retained sums/doubling preserve it, excluding the PC24 binary64-subnormal gap. Actual finite
    ///     endpoint/store checks still execute, including local composites before native or rigid world dispatch.
    /// </remarks>
    public static SceneSourcePoseEnclosure Enclose(ScenePoseEvaluator evaluator, int? animationIndex,
        float startSeconds, float stopSeconds,
        Func<int, float, float, SceneAffineMatrixEnvelope>? encloseOrdinaryLocal = null,
        int maximumWorkItems = MaximumWorkItems, CancellationToken cancellationToken = default)
    {
        return EncloseCore(evaluator, animationIndex, startSeconds, stopSeconds, encloseOrdinaryLocal,
            maximumWorkItems, null, cancellationToken);
    }

    /// <summary>Encloses source transforms while charging a caller-owned work budget that survives failed attempts.</summary>
    /// <param name="evaluator">The existing validated source evaluator.</param>
    /// <param name="animationIndex">Original clip or null for rest.</param>
    /// <param name="startSeconds">Inclusive stored Float32 output start.</param>
    /// <param name="stopSeconds">Inclusive output end.</param>
    /// <param name="encloseOrdinaryLocal">Existing complete ordinary local provider, when required.</param>
    /// <param name="maximumWorkItems">This attempt's positive allocation limit, normally the caller's remaining allowance.</param>
    /// <param name="chargeWork">
    ///     Charges admitted node, skin, joint and channel blocks and each emitted native cell
    ///     before execution and publication.
    ///     The caller retains this accounting across retries; charges are never rolled back after failure or cancellation.
    /// </param>
    /// <param name="cancellationToken">Cancels accounting, source work and result publication.</param>
    /// <returns>A complete immutable enclosure; callback exceptions propagate without publishing a partial result.</returns>
    /// <exception cref="ArgumentNullException">The evaluator or work callback is null.</exception>
    [SuppressMessage("Sonar", "S107",
        Justification =
            "Preserves the existing source-window inputs while adding the caller's persistent work callback.")]
    public static SceneSourcePoseEnclosure Enclose(ScenePoseEvaluator evaluator, int? animationIndex,
        float startSeconds, float stopSeconds,
        Func<int, float, float, SceneAffineMatrixEnvelope>? encloseOrdinaryLocal,
        int maximumWorkItems, Action<int> chargeWork, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(chargeWork);
        return EncloseCore(evaluator, animationIndex, startSeconds, stopSeconds, encloseOrdinaryLocal,
            maximumWorkItems, chargeWork, cancellationToken);
    }

    /// <summary>Optionally tightens the completed native palette entries used by one original four-slot vertex.</summary>
    /// <param name="pose">The complete immutable original enclosure; no source admission is bypassed.</param>
    /// <param name="skinIndex">The original skin whose selected entries need a more precise source image.</param>
    /// <param name="jointIndices">
    ///     At most four original palette ordinals, including duplicate and zero-weight slots.
    ///     Every entry is validated before early returns; duplicates execute once and an empty list is a no-op.
    /// </param>
    /// <param name="maximumWorkItems">Remaining composition allowance, from zero through MaximumWorkItems.</param>
    /// <param name="chargeWork">
    ///     Optional persistent accounting invoked before each complete admitted enumeration.
    ///     Exceptions propagate and charges survive unsuccessful refinement or cancellation.
    /// </param>
    /// <param name="cancellationToken">Cancels traversal, composition and result publication.</param>
    /// <returns>The original pose if no selected entry changes, otherwise a new pose sharing unchanged immutable data.</returns>
    /// <exception cref="ArgumentNullException">The pose or joint list is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">
    ///     A skin or joint index is invalid, more than four slots are supplied,
    ///     or the work allowance is outside the supported range.
    /// </exception>
    /// <exception cref="OperationCanceledException">No partial result is published after cancellation.</exception>
    /// <remarks>
    ///     For J distinct selected joints, at most four, work is O(J*D*F), where D is at most 64 ancestors and F at most 1024
    ///     complete numeric frame tuples. Each executed native composition is charged in advance. Insufficient
    ///     allowance retains the original palette. Fixed scratch and copies of the outer palette array and changed
    ///     joint array use O(S+P) additional space for S skins and P entries in the selected palette.
    ///     Local, world and native frame arrays and all unselected palette entries are shared.
    /// </remarks>
    public static SceneSourcePoseEnclosure RefineNativePalette(SceneSourcePoseEnclosure pose,
        int skinIndex, IReadOnlyList<int> jointIndices, int maximumWorkItems = MaximumWorkItems,
        Action<int>? chargeWork = null,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(pose);
        ArgumentNullException.ThrowIfNull(jointIndices);
        ArgumentOutOfRangeException.ThrowIfNegative(skinIndex);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(skinIndex, pose.SkinMatrices.Count);
        var slotCount = jointIndices.Count;
        if (slotCount is < 0 or > 4)
        {
            throw new ArgumentOutOfRangeException(nameof(jointIndices));
        }

        if (maximumWorkItems is < 0 or > MaximumWorkItems)
        {
            throw new ArgumentOutOfRangeException(nameof(maximumWorkItems));
        }

        Span<int> selected = stackalloc int[4];
        var selectedCount = 0;
        for (var slot = 0; slot < slotCount; slot++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var joint = jointIndices[slot];
            if (joint < 0 || joint >= pose.SkinMatrices[skinIndex].Count)
            {
                throw new ArgumentOutOfRangeException(nameof(jointIndices));
            }

            if (!selected[..selectedCount].Contains(joint))
            {
                selected[selectedCount++] = joint;
            }
        }

        cancellationToken.ThrowIfCancellationRequested();
        if (maximumWorkItems == 0 || selectedCount == 0 || !(pose.StartSeconds < pose.StopSeconds))
        {
            return pose;
        }

        var changed = RefinePaletteEntries(pose, skinIndex, selected[..selectedCount], maximumWorkItems,
            chargeWork, cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();
        if (changed is null)
        {
            return pose;
        }

        var palettes = pose.SkinMatrices.ToArray();
        palettes[skinIndex] = Array.AsReadOnly(changed);
        cancellationToken.ThrowIfCancellationRequested();
        return pose.WithSkinMatrices(palettes);
    }

    /// <summary>Shares complete source admission while retaining optional persistent accounting for every attempt.</summary>
    /// <param name="evaluator">Validated source owner.</param>
    /// <param name="animationIndex">Original clip or rest.</param>
    /// <param name="startSeconds">Closed output start.</param>
    /// <param name="stopSeconds">Closed output end.</param>
    /// <param name="encloseOrdinaryLocal">Qualified ordinary local provider.</param>
    /// <param name="maximumWorkItems">Per-attempt limit.</param>
    /// <param name="chargeWork">Optional caller-owned persistent work accounting.</param>
    /// <param name="cancellationToken">Cancellation for all stages.</param>
    /// <returns>A complete immutable source enclosure.</returns>
    [SuppressMessage("Sonar", "S107",
        Justification =
            "Shares the unchanged source-window contract plus optional persistent accounting between both public overloads.")]
    private static SceneSourcePoseEnclosure EncloseCore(ScenePoseEvaluator evaluator, int? animationIndex,
        float startSeconds, float stopSeconds,
        Func<int, float, float, SceneAffineMatrixEnvelope>? encloseOrdinaryLocal,
        int maximumWorkItems, Action<int>? chargeWork, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(evaluator);
        ValidateTime(startSeconds, nameof(startSeconds));
        ValidateTime(stopSeconds, nameof(stopSeconds));
        ArgumentOutOfRangeException.ThrowIfLessThan(stopSeconds, startSeconds);
        if (maximumWorkItems is < 1 or > MaximumWorkItems)
        {
            throw new ArgumentOutOfRangeException(nameof(maximumWorkItems));
        }

        var document = evaluator.Document;
        if (animationIndex is { } index && (index < 0 || index >= document.Animations.Count))
        {
            throw new ArgumentOutOfRangeException(nameof(animationIndex));
        }

        var clip = animationIndex is { } selected ? document.Animations[selected] : null;
        var remaining = maximumWorkItems;
        Preflight(document, clip, ref remaining, chargeWork, cancellationToken);

        var count = document.Nodes.Count;
        var locals = new SceneAffineMatrixEnvelope[count];
        var frames = new SceneGranny2FrameBounds?[count];
        var driven = new bool[count];
        var granny1 = new bool[count];
        for (var node = 0; node < count; node++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            locals[node] = SceneAffineMatrixEnvelope.FromMatrix(document.Nodes[node].LocalTransform);
            if (document.Nodes[node].Granny2Transform is { } frame)
            {
                frames[node] = SceneGranny2FrameBounds.FromFrame(frame, cancellationToken);
            }
        }

        if (clip is not null)
        {
            MarkDriven(clip, driven, granny1, cancellationToken);
            for (var node = 0; node < count; node++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (!driven[node])
                {
                    continue;
                }

                if (encloseOrdinaryLocal is null)
                {
                    throw new NotSupportedException(
                        "A driven ordinary node requires its complete stored local source enclosure.");
                }

                var local = encloseOrdinaryLocal(node, startSeconds, stopSeconds) ??
                            throw new ArgumentException("The ordinary local provider returned null.",
                                nameof(encloseOrdinaryLocal));
                locals[node] = StoredMatrix(local);
            }

            foreach (var track in clip.MatrixTracks)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (track.Granny2Srt is not { } source)
                {
                    continue;
                }

                var frame = NativeFrame(source, clip.Clock, track.Clock, startSeconds, stopSeconds,
                    ref remaining, chargeWork, cancellationToken);
                frames[track.NodeIndex] = frame;
                // ApplyClip executes this even when later world dispatch will ignore the local matrix.
                locals[track.NodeIndex] = SceneGranny2TransformBounds.BuildLocalComposite(frame, cancellationToken);
            }
        }

        var worlds = SceneSourceWorldBounds.ComposeWorlds(evaluator, locals, frames, granny1, cancellationToken);
        var palettes = new IReadOnlyList<SceneAffineMatrixEnvelope>[document.Skins.Count];
        for (var skin = 0; skin < palettes.Length; skin++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var definition = document.Skins[skin];
            var joints = new SceneAffineMatrixEnvelope[definition.JointNodeIndices.Count];
            for (var joint = 0; joint < joints.Length; joint++)
            {
                joints[joint] =
                    SceneSourceWorldBounds.ComposeSkin(definition, joint, worlds, frames, cancellationToken);
            }

            palettes[skin] = Array.AsReadOnly(joints);
        }

        cancellationToken.ThrowIfCancellationRequested();
        return new SceneSourcePoseEnclosure(document, animationIndex, startSeconds, stopSeconds, locals, worlds,
            palettes, frames,
            evaluator.ParentIndices);
    }

    /// <summary>Refines selected entries in one private palette copy while preserving the original pose.</summary>
    /// <param name="pose">Completed original source pose whose worlds and frames remain unchanged.</param>
    /// <param name="skinIndex">The already validated original palette identity.</param>
    /// <param name="selected">At most four validated distinct palette ordinals, borrowed from fixed caller scratch.</param>
    /// <param name="remaining">Unspent existing per-attempt work allowance.</param>
    /// <param name="chargeWork">Persistent work owner; exceptions propagate and charges are never rolled back.</param>
    /// <param name="token">Cancels joint traversal, enumeration and final publication.</param>
    /// <returns>An owned replacement array when an entry tightens, otherwise null without copying the palette.</returns>
    /// <remarks>
    ///     Each optional search has at most 64 ancestors and 1024 complete numeric tuples. Every executed
    ///     native world/palette call is charged before enumeration. Insufficient optional allowance keeps the original
    ///     palette. The selected joint array is copied once on change; source frames/worlds and earlier public poses are
    ///     immutable.
    /// </remarks>
    private static SceneAffineMatrixEnvelope[]? RefinePaletteEntries(SceneSourcePoseEnclosure pose,
        int skinIndex, ReadOnlySpan<int> selected, int remaining, Action<int>? chargeWork, CancellationToken token)
    {
        Func<int, bool> tryCharge = count => TrySpendOptional(ref remaining, count, chargeWork, token);
        var original = pose.SkinMatrices[skinIndex];
        SceneAffineMatrixEnvelope[]? changed = null;
        foreach (var joint in selected)
        {
            token.ThrowIfCancellationRequested();
            var refined = SceneGranny2HierarchyImages.TryContract(pose, skinIndex, joint, tryCharge, token);
            if (ReferenceEquals(refined, original[joint]))
            {
                continue;
            }

            changed ??= original.ToArray();
            changed[joint] = refined;
        }

        return changed;
    }

    /// <summary>Declines optional work before charging when the existing local allowance cannot cover it.</summary>
    /// <param name="remaining">Existing per-attempt allowance, consumed only on admission.</param>
    /// <param name="count">Complete bounded composition count.</param>
    /// <param name="chargeWork">Persistent external accounting.</param>
    /// <param name="token">Cancels before any charge.</param>
    /// <returns>Whether the entire optional operation was charged.</returns>
    /// <remarks>Exceptions from the work owner propagate unchanged; no optional arithmetic catch surrounds this callback.</remarks>
    private static bool TrySpendOptional(ref int remaining, int count, Action<int>? chargeWork, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (count > remaining)
        {
            return false;
        }

        Spend(ref remaining, count, chargeWork, token);
        return true;
    }

    /// <summary>Admits aggregate fixed traversal and palette storage before proportional arrays are allocated.</summary>
    /// <param name="document">Validated immutable source.</param>
    /// <param name="clip">Selected clip or rest.</param>
    /// <param name="remaining">Remaining local work allowance.</param>
    /// <param name="chargeWork">Persistent accounting before proportional work.</param>
    /// <param name="token">Cancels per-block accounting.</param>
    /// <exception cref="NotSupportedException">The node or work budget is exceeded.</exception>
    private static void Preflight(ModelDocument document, SceneAnimation? clip, ref int remaining,
        Action<int>? chargeWork,
        CancellationToken token)
    {
        if (document.Nodes.Count > SceneHierarchyArithmeticCertificate.MaximumNodes)
        {
            throw SceneBoundResourceFailure.Create("Source pose bounds exceed the hierarchy node budget.");
        }

        Spend(ref remaining, document.Nodes.Count, chargeWork, token);
        Spend(ref remaining, document.Skins.Count, chargeWork, token);
        foreach (var skin in document.Skins)
        {
            token.ThrowIfCancellationRequested();
            Spend(ref remaining, skin.JointNodeIndices.Count, chargeWork, token);
        }

        if (clip is null)
        {
            return;
        }

        Spend(ref remaining, clip.TransformTracks.Count, chargeWork, token);
        Spend(ref remaining, clip.EulerRotationTracks.Count, chargeWork, token);
        Spend(ref remaining, clip.TransformBases.Count, chargeWork, token);
        Spend(ref remaining, clip.MatrixTracks.Count, chargeWork, token);
    }

    /// <summary>Identifies ordinary local schedules without replacing their sampler or losing native composition overrides.</summary>
    /// <param name="clip">Actual selected clip.</param>
    /// <param name="driven">Caller-owned node markers.</param>
    /// <param name="granny1">Caller-owned animated native-composition markers.</param>
    /// <param name="token">Cancels traversal.</param>
    private static void MarkDriven(SceneAnimation clip, bool[] driven, bool[] granny1, CancellationToken token)
    {
        foreach (var track in clip.TransformTracks)
        {
            token.ThrowIfCancellationRequested();
            if (track.State != SceneAnimationChannelState.NotDriven)
            {
                driven[track.NodeIndex] = true;
            }
        }

        foreach (var track in clip.EulerRotationTracks)
        {
            token.ThrowIfCancellationRequested();
            driven[track.NodeIndex] = true;
        }

        foreach (var basis in clip.TransformBases)
        {
            token.ThrowIfCancellationRequested();
            driven[basis.NodeIndex] = true;
        }

        foreach (var track in clip.MatrixTracks)
        {
            token.ThrowIfCancellationRequested();
            if (track.Granny2Srt is null)
            {
                driven[track.NodeIndex] = true;
            }

            if (track.GrannySrt is not null)
            {
                granny1[track.NodeIndex] = true;
            }
        }
    }

    /// <summary>
    ///     Admits every reached native source cell and unions its completed frame ranges and matching contribution-sign
    ///     slots.
    /// </summary>
    /// <param name="source">Immutable native track.</param>
    /// <param name="clipClock">Outer source clock.</param>
    /// <param name="trackClock">Inner source clock.</param>
    /// <param name="start">Inclusive output start.</param>
    /// <param name="stop">Inclusive output stop.</param>
    /// <param name="remaining">Aggregate source-cell allowance.</param>
    /// <param name="chargeWork">Charges each emitted cell even if subsequent partitioning or source evaluation fails.</param>
    /// <param name="token">Cancels partitioning, arithmetic and publication.</param>
    /// <returns>A whole-window frame enclosure, with unchanged source flags and precision.</returns>
    /// <remarks>At most two quaternion boxes survive any number of source cells; aggregation uses fixed scratch.</remarks>
    [SuppressMessage("Sonar", "S107",
        Justification =
            "Keeps nested clocks and exact source-window bounds separate from local and persistent work accounting.")]
    internal static SceneGranny2FrameBounds NativeFrame(SceneGranny2SrtCurve source,
        SceneAnimationClock? clipClock, SceneAnimationClock? trackClock, float start, float stop,
        ref int remaining, Action<int>? chargeWork, CancellationToken token)
    {
        if (remaining == 0)
        {
            throw SceneBoundResourceFailure.Create("Source pose bounds exhausted the source-cell budget.");
        }

        var windows = SceneGranny2SourceWindows.Partition(source, clipClock, trackClock, start, stop,
            Math.Min(remaining, SceneMatrixComponentConversion.MaximumKeys), chargeWork, token);
        Spend(ref remaining, windows.Count, null, token);
        if (windows.Count == 1)
        {
            return SceneGranny2SrtBounds.EncloseDefined(source, windows[0].SourceMinimumSeconds,
                windows[0].SourceMaximumSeconds, token);
        }

        var lanes = new Bound[16];
        Span<Bound> alternatives = stackalloc Bound[8];
        Span<Bound> rotation = stackalloc Bound[4];
        var signs = 0;
        var first = true;
        foreach (var window in windows)
        {
            token.ThrowIfCancellationRequested();
            var frame = SceneGranny2SrtBounds.EncloseDefined(source, window.SourceMinimumSeconds,
                window.SourceMaximumSeconds, token);
            for (var lane = 0; lane < lanes.Length; lane++)
            {
                lanes[lane] = first
                    ? frame.Lanes[lane]
                    : Bound.FromBounds(
                        Math.Min(lanes[lane].Low, frame.Lanes[lane].Low),
                        Math.Max(lanes[lane].High, frame.Lanes[lane].High));
            }

            // Merge the same contribution sign across source cells. A definite-sign boundary singleton
            // belongs only to its own slot; inserting it into both would lose the correlation again.
            for (var sign = SceneGranny2FrameBounds.KeepRotationSign;
                 sign <= SceneGranny2FrameBounds.NegateRotationSign;
                 sign <<= 1)
            {
                if ((frame.RotationSigns & sign) == 0)
                {
                    continue;
                }

                frame.CopyRotationAlternative(sign, rotation);
                var offset = sign == SceneGranny2FrameBounds.KeepRotationSign ? 0 : 4;
                for (var lane = 0; lane < rotation.Length; lane++)
                {
                    alternatives[offset + lane] = (signs & sign) == 0
                        ? rotation[lane]
                        : SceneGranny2BoundArithmetic.Union(alternatives[offset + lane], rotation[lane]);
                }

                signs |= sign;
            }

            first = false;
        }

        token.ThrowIfCancellationRequested();
        return new SceneGranny2FrameBounds(lanes, source.Components, source.SamplingPrecision, signs,
            signs == (SceneGranny2FrameBounds.KeepRotationSign | SceneGranny2FrameBounds.NegateRotationSign)
                ? alternatives
                : []);
    }

    /// <summary>Intersects an already proved stored-source hull with the Float32 grid without discarding a stored value.</summary>
    /// <param name="local">Callback-provided complete finite source local ranges.</param>
    /// <returns>Finite affine bounds with exactly stored endpoints.</returns>
    /// <exception cref="NotSupportedException">A bound exceeds the finite Float32 domain.</exception>
    /// <exception cref="ArgumentException">A component hull contains no representable Float32 value.</exception>
    /// <remarks>This checks storage compatibility; it does not prove the callback's whole-window source semantics.</remarks>
    private static SceneAffineMatrixEnvelope StoredMatrix(SceneAffineMatrixEnvelope local)
    {
        SceneHierarchyArithmetic.RequireFloatMatrix(SceneHierarchyArithmetic.Nodes(local));
        var lanes = new Bound[16];
        for (var lane = 0; lane < lanes.Length; lane++)
        {
            var range = local.Components[lane];
            var low = (float)range.Low;
            var high = (float)range.High;
            if (low < range.Low)
            {
                low = MathF.BitIncrement(low);
            }

            if (high > range.High)
            {
                high = MathF.BitDecrement(high);
            }

            if (low > high)
            {
                throw new ArgumentException("The ordinary local hull contains no stored Float32 value.", nameof(local));
            }

            lanes[lane] = Bound.FromBounds(low, high);
        }

        return new SceneAffineMatrixEnvelope(lanes);
    }

    /// <summary>Charges existing work before proportional allocation or source partitioning.</summary>
    /// <param name="remaining">Remaining positive-request allowance.</param>
    /// <param name="count">Nonnegative immutable count.</param>
    /// <param name="chargeWork">Optional persistent accounting after local admission.</param>
    /// <param name="token">Cancellation before work.</param>
    /// <exception cref="NotSupportedException">The aggregate allowance is insufficient.</exception>
    private static void Spend(ref int remaining, int count, Action<int>? chargeWork, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (count > remaining)
        {
            throw SceneBoundResourceFailure.Create("Source pose bounds exceed the aggregate work budget.");
        }

        remaining -= count;
        if (count > 0)
        {
            chargeWork?.Invoke(count);
        }

        token.ThrowIfCancellationRequested();
    }

    /// <summary>Checks the same ordered output-time lattice as native clock partitioning.</summary>
    /// <param name="value">A supplied output endpoint.</param>
    /// <param name="name">Its public argument name.</param>
    /// <exception cref="ArgumentOutOfRangeException">Time is nonfinite or has its sign bit set.</exception>
    private static void ValidateTime(float value, string name)
    {
        if (!float.IsFinite(value) || BitConverter.SingleToInt32Bits(value) < 0)
        {
            throw new ArgumentOutOfRangeException(name);
        }
    }
}
