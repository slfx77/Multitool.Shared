// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>
///     Measures, at the poses Blender shows, how far the Blender writer's lowered skin lanes
///     (<see cref="BlendSkinLaneLowering" />) move each affected vertex from the position the document's own lanes give.
/// </summary>
/// <remarks>
///     The poses are the rest pose and, when native animation is written, every importer frame of every written clip
///     (source seconds k / <see cref="BlendAnimationAdmission.FramesPerSecond" /> over the clip's
///     <see cref="BlendAnimationAdmission.Duration" />, the end included) plus every key time of its transform, matrix,
///     Euler
///     and morph channels inside that window: exactly the poses Blender evaluates at integer frames, and the keys. The
///     written position divides by the written lanes' sum, as Blender's armature modifier does. The distance comes from
///     Core's
///     <see cref="SceneSkinLaneDisplacement" />, evaluated through <see cref="ScenePoseEvaluator" /> joint matrices.
///     Subframe
///     evaluation (motion blur) is outside this sampled bound. The model's rest extent, against which the row's allowance
///     is
///     stated, frames only what the package shows (<see cref="Frames" />).
/// </remarks>
internal static class BlendSkinLaneDisplacement
{
    /// <summary>The measurement's budget in lane evaluations, about a second of work.</summary>
    internal const long MaximumWork = 1L << 30;

    /// <summary>The most poses one measurement schedules; a longer schedule is reported as not measured.</summary>
    internal const int MaximumPoses = 1 << 20;

    /// <summary>Measures every lowered primitive of a document.</summary>
    /// <param name="document">The structurally validated document.</param>
    /// <param name="lanes">Its lane lowering.</param>
    /// <param name="nativeAnimation">Whether native animated armatures are written (else only the rest pose is shown).</param>
    /// <param name="layers">The conversion's layer selection, which decides the layer collections the importer shows.</param>
    /// <param name="token">Cancels scheduling and measurement.</param>
    /// <returns>The evidence of every lowered primitive, keyed by original mesh and primitive index.</returns>
    internal static IReadOnlyDictionary<(int Mesh, int Primitive), SceneSkinLaneEvidence> Measure(
        ModelDocument document,
        BlendSkinLaneLowering lanes, bool nativeAnimation, ModelLayerSelection layers, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(lanes);
        ArgumentNullException.ThrowIfNull(layers);
        var keys = new List<(int Mesh, int Primitive)>();
        var replacements = new List<SceneSkinLaneReplacement>();
        foreach (var (key, lowered) in lanes.Lowered)
        {
            token.ThrowIfCancellationRequested();
            keys.Add(key);
            replacements.Add(new SceneSkinLaneReplacement(key.Mesh, key.Primitive, lowered.Emitted,
                lowered.ChangedVertices, true));
        }

        var result = new Dictionary<(int Mesh, int Primitive), SceneSkinLaneEvidence>();
        if (replacements.Count == 0)
        {
            return result;
        }

        var poses = Poses(document, lanes, nativeAnimation, token);
        var shown = BlendLayerVisibility.ShownNodes(document, layers, token);
        var evidence = poses is null
            ? Enumerable.Repeat(new SceneSkinLaneEvidence(null, null, null, 0, FormattableString.Invariant(
                $"the written clips need more than {MaximumPoses} measured poses")), keys.Count).ToArray()
            : SceneSkinLaneDisplacement.Measure(document, replacements, poses, MaximumWork,
                (node, primitive) => Frames(document, shown, node, primitive),
                static primitive => primitive.Faces?.CornerIndices ?? primitive.Indices, token);
        for (var index = 0; index < keys.Count; index++)
        {
            result.Add(keys[index], evidence[index]);
        }

        return result;
    }

    /// <summary>Whether one placed render-purpose primitive frames the model the package shows.</summary>
    /// <param name="document">The document.</param>
    /// <param name="shown">
    ///     The nodes the importer shows under the layer selection
    ///     (<see cref="BlendLayerVisibility.ShownNodes" />).
    /// </param>
    /// <param name="node">The placing node's index.</param>
    /// <param name="primitive">The primitive's index within the node's mesh.</param>
    /// <returns>
    ///     True when the node is shown, its role is not NoDraw, and the primitive's material does not cull both
    ///     faces.
    /// </returns>
    /// <remarks>
    ///     The importer creates every node, whatever scene lists it, and a node of any role as an ordinary object, so
    ///     layers are what hide geometry. Two more cases are left out on the conservative side (a smaller extent only lowers
    ///     the allowance): a NoDraw node and a primitive whose material culls both faces, which the importer hides for good
    ///     whenever the document animates node visibility and otherwise shows.
    /// </remarks>
    internal static bool Frames(ModelDocument document, bool[] shown, int node, int primitive)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(shown);
        var source = document.Nodes[node];
        if (!shown[node] || source.Role == SceneNodeRole.NoDraw || source.MeshIndex is not { } mesh)
        {
            return false;
        }

        return document.Meshes[mesh].Primitives[primitive].MaterialIndex is not { } material ||
               (uint)material >= (uint)document.Materials.Count ||
               document.Materials[material].RenderState?.Cull != SceneCullMode.FrontAndBack;
    }

    /// <summary>The poses Blender shows: the rest pose, then each written clip's frames and key times, ascending.</summary>
    /// <param name="document">The structurally validated document.</param>
    /// <param name="lanes">Its lane lowering, reused by the clip admission.</param>
    /// <param name="nativeAnimation">Whether native animated armatures are written.</param>
    /// <param name="token">Cancels clip admission.</param>
    /// <returns>The poses in order, or null when they would exceed <see cref="MaximumPoses" />.</returns>
    internal static IReadOnlyList<SceneSkinPoseSample>? Poses(ModelDocument document, BlendSkinLaneLowering lanes,
        bool nativeAnimation, CancellationToken token)
    {
        var poses = new List<SceneSkinPoseSample> { new(null, 0) };
        if (!nativeAnimation)
        {
            return poses;
        }

        var skins = BlendAnimationSkinAdmission.Create(document, lanes, token);
        var presentation = BlendAnimationPresentationAdmission.Create(document, token);
        for (var clipIndex = 0; clipIndex < document.Animations.Count; clipIndex++)
        {
            token.ThrowIfCancellationRequested();
            var clip = document.Animations[clipIndex];
            if (BlendAnimationAdmission.Unsupported(document, clip, skins, presentation, token) is not null)
            {
                continue;
            }

            var duration = BlendAnimationAdmission.Duration(clip, token);
            if (!float.IsFinite(duration) || duration < 0 ||
                duration > BlendAnimationAdmission.MaximumDurationSeconds)
            {
                continue;
            }

            var frames = (long)Math.Floor(duration * (double)BlendAnimationAdmission.FramesPerSecond);
            if (poses.Count + frames + 1 > MaximumPoses)
            {
                return null;
            }

            var times = new SortedSet<float> { duration };
            for (var frame = 0; frame <= frames; frame++)
            {
                times.Add((float)frame / BlendAnimationAdmission.FramesPerSecond);
            }

            foreach (var track in clip.TransformTracks)
            {
                AddKeys(times, track.Times, duration);
            }

            foreach (var track in clip.MatrixTracks)
            {
                AddKeys(times, track.Times, duration);
            }

            foreach (var track in clip.MorphTracks)
            {
                AddKeys(times, track.Times, duration);
            }

            foreach (var track in clip.MorphTargetTracks)
            {
                AddKeys(times, track.Weight.Times, duration);
            }

            foreach (var track in clip.EulerRotationTracks)
            {
                AddKeys(times, track.X.Times, duration);
                AddKeys(times, track.Y.Times, duration);
                AddKeys(times, track.Z.Times, duration);
            }

            if (poses.Count + times.Count > MaximumPoses)
            {
                return null;
            }

            foreach (var time in times)
            {
                poses.Add(new SceneSkinPoseSample(clipIndex, time));
            }
        }

        return poses;
    }

    /// <summary>Adds the key times inside the clip's window.</summary>
    private static void AddKeys(SortedSet<float> times, IReadOnlyList<float> keys, float duration)
    {
        foreach (var time in keys)
        {
            if (float.IsFinite(time) && time >= 0 && time <= duration)
            {
                times.Add(time);
            }
        }
    }
}
