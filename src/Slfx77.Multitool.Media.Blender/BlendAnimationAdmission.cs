// SPDX-License-Identifier: 0BSD
using Slfx77.Multitool.Core.Models;
using System.Text;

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
    /// <returns>The unsupported behavior, or null for an implemented native clip.</returns>
    internal static string? Unsupported(ModelDocument document, SceneAnimation clip, BlendAnimationSkinAdmission skins)
    {
        if (skins.Unsupported(clip) is { } skinReason) return skinReason;
        if (clip.Clock is not null || clip.TransformTracks.Any(static t => t.Clock is not null) ||
            clip.EulerRotationTracks.Any(static t => t.Clock is not null) || clip.MorphTracks.Any(static t => t.Clock is not null) ||
            clip.MorphTargetTracks.Any(static t => t.Clock is not null)) return "Controller clocks require Blender retiming.";
        if (clip.MatrixTracks.Count != 0 || clip.TransformBases.Count != 0)
            return "Matrix channels and post-transform bases require native Blender conversion.";
        if (clip.PropertyTracks.Count != 0) return "Material and visibility channels require native Blender property bindings.";
        var driven = false;
        foreach (var curve in BlendAnimationCurves.Enumerate(clip))
        {
            if (curve.State == SceneAnimationChannelState.NotDriven) continue;
            driven = true;
            if (curve.Property == "Rotation" && curve.State == SceneAnimationChannelState.Keyed &&
                curve.Interpolation is not (SceneInterpolation.Step or SceneInterpolation.Linear))
                return "This quaternion source policy requires destination-specific interpolation conversion.";
            if (document.Nodes[curve.Node].Billboard is not null || document.Nodes[curve.Node].Presentation is not null)
                return "Camera-dependent node presentation requires separate Blender animation qualification.";
            if (curve.Property != "MorphWeights" && document.Nodes[curve.Node].LocalTrs is null)
                return "Animated native components require an authored local TRS basis.";
            if (curve.State == SceneAnimationChannelState.Keyed && curve.Interpolation is not
                (SceneInterpolation.Step or SceneInterpolation.Linear or SceneInterpolation.CubicSpline or SceneInterpolation.Hermite or SceneInterpolation.Tbc))
                return "This source curve policy requires native Blender conversion.";
        }
        return driven ? null : "The clip has no implemented driven numeric channels.";
    }

    /// <summary>Validates all emitted clips within one aggregate numeric budget; typed unsupported clips refuse atomically.</summary>
    /// <param name="document">The structurally validated source.</param>
    /// <param name="token">Cancels before and during numeric conversion scans.</param>
    /// <exception cref="NotSupportedException">A typed clip or emitted numeric payload cannot be represented.</exception>
    internal static void Validate(ModelDocument document, CancellationToken token)
    {
        long bytes = 0, keys = 0, metadataBytes = 0, nativeBytes = 0;
        var hasNativeClips = false;
        var skins = BlendAnimationSkinAdmission.Create(document, token);
        var rotationModes = new Dictionary<int, string>();
        for (var index = 0; index < document.Animations.Count; index++)
        {
            token.ThrowIfCancellationRequested();
            var clip = document.Animations[index];
            if (clip.TransformTracks.Any(static t => t.Interpolation == SceneInterpolation.GamebryoSquad))
                throw new NotSupportedException($"Animation {index} declares Gamebryo Squad; its nested FastNormalize curve requires certified Blender conversion before publication.");
            var reason = Unsupported(document, clip, skins);
            if (reason is not null)
            {
                if (clip.EulerRotationTracks.Count != 0 || clip.PropertyTracks.Count != 0 || clip.MorphTargetTracks.Count != 0)
                    throw new NotSupportedException($"Animation {index} declares Euler rotation, property or per-target morph tracks that cannot be published: {reason}");
                continue;
            }
            var duration = Duration(clip);
            hasNativeClips = true;
            if (duration > MaximumDurationSeconds)
                throw new NotSupportedException("The Blender animation exceeds the supported native frame domain.");
            var owners = new HashSet<(int Node, bool Morph)>();
            foreach (var curve in BlendAnimationCurves.Enumerate(clip))
            {
                token.ThrowIfCancellationRequested();
                if (curve.State == SceneAnimationChannelState.NotDriven) continue;
                if (curve.Property is "Rotation" or "EulerRotation")
                {
                    if (rotationModes.TryGetValue(curve.Node, out var mode) && mode != curve.Property)
                        throw new NotSupportedException("A Blender action owner cannot mix native Euler and quaternion rotation modes across clips.");
                    rotationModes[curve.Node] = curve.Property;
                }
                var (times, values, interpolation) = BlendAnimationCurves.Lower(curve, token);
                var count = times.Count;
                var cubic = interpolation == SceneInterpolation.CubicSpline;
                keys += count;
                bytes += count * (1L + curve.Width * (cubic ? 3L : 1L)) * sizeof(float);
                var morph = curve.Property == "MorphWeights";
                var mesh = morph ? document.Meshes[document.Nodes[curve.Node].MeshIndex!.Value] : null;
                var fanout = mesh?.Primitives.Count ?? 1;
                nativeBytes += checked(count * (long)curve.Width * fanout * 80);
                if (owners.Add((curve.Node, morph)))
                    nativeBytes += (morph ? mesh!.Primitives[0].MorphTargets.Count * (long)fanout : 10) * 80;
                if (keys > MaximumKeys || bytes + nativeBytes > MaximumBytes)
                    throw new NotSupportedException("The aggregate Blender animation payload exceeds its bounded key or byte budget.");
                BlendAnimationNativeCurve.Validate(curve, times, values, interpolation, token);
                if (curve.Property == "MorphWeights")
                {
                    var node = document.Nodes[curve.Node];
                    var defaults = node.MorphWeights ?? document.Meshes[node.MeshIndex!.Value].MorphWeights;
                    if (defaults is not null)
                        foreach (var value in defaults)
                        {
                            token.ThrowIfCancellationRequested();
                            if (value is < -10 or > 10)
                                throw new NotSupportedException("Animated morph defaults exceed Blender's shape-key hard domain [-10, 10].");
                        }
                }
            }
            metadataBytes += Encoding.UTF8.GetByteCount(BlendAnimationMetadata.Create(clip, token));
            metadataBytes += Encoding.UTF8.GetByteCount(clip.ExtrasJson ?? string.Empty);
            if (metadataBytes > 4 * 1024 * 1024)
                throw new NotSupportedException("Aggregate Blender animation metadata exceeds its bounded JSON budget.");
        }
        if (hasNativeClips)
            foreach (var node in document.Nodes)
            {
                token.ThrowIfCancellationRequested();
                if (node.MorphWeights is not { } weights) continue;
                foreach (var value in weights)
                {
                    token.ThrowIfCancellationRequested();
                    if (value is < -10 or > 10)
                        throw new NotSupportedException("Per-instance morph defaults exceed Blender's shape-key hard domain [-10, 10].");
                }
            }
    }

    /// <summary>Retains authored duration and includes the latest emitted key without multiplying source timing metadata.</summary>
    /// <param name="clip">The complete supported clip.</param>
    /// <returns>The largest authored duration or keyed endpoint in seconds.</returns>
    internal static float Duration(SceneAnimation clip)
    {
        var result = clip.DurationSeconds ?? 0;
        foreach (var curve in BlendAnimationCurves.Enumerate(clip))
            if (curve.State == SceneAnimationChannelState.Keyed && curve.Times.Count > 0) result = Math.Max(result, curve.Times[^1]);
        return result;
    }
}
