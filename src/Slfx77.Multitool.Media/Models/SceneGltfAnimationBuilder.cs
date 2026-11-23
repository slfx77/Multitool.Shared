using System.Numerics;
using System.Text.Json.Nodes;
using SharpGLTF.Schema2;
using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Writes exact-node animation channels without resampling, name matching or tangent loss.</summary>
internal static class SceneGltfAnimationBuilder
{
    /// <summary>Writes standard channels and explicit matrix extensions, retaining source clip index identity.</summary>
    /// <param name="model">The output graph with source-ordered nodes and meshes.</param>
    /// <param name="document">The validated immutable source document.</param>
    /// <param name="cancellationToken">Cancellation checked during every clip and key conversion.</param>
    /// <param name="instances">Optional exact layer-instance targets over the prepared node domain.</param>
    internal static void AddAnimations(ModelRoot model, ModelDocument document, CancellationToken cancellationToken,
        ModelGltfLayerInstances? instances = null)
    {
        var matrixClips = new JsonArray();
        var basisClips = new JsonArray();
        var matrixVersion = document.Animations.Any(static clip =>
            clip.MatrixTracks.Any(static track => track.GrannySrt is not null))
            ? 2
            : 1;
        for (var clipIndex = 0; clipIndex < document.Animations.Count; clipIndex++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var source = document.Animations[clipIndex];
            Animation? animation = null;
            if (source.MorphTracks.Count > 0 || source.TransformTracks.Count > 0)
            {
                animation = model.CreateAnimation(source.Name);
                var extras = source.ExtrasJson is null
                    ? new JsonObject()
                    : JsonNode.Parse(source.ExtrasJson)!.AsObject();
                if (source.DurationSeconds is { } duration)
                {
                    if (extras.ContainsKey("multitoolDurationSeconds"))
                    {
                        throw new InvalidDataException(
                            "Source clip extras contain reserved playback duration metadata.");
                    }

                    extras["multitoolDurationSeconds"] = duration;
                }

                if (extras.Count > 0)
                {
                    animation.Extras = extras;
                }

                AddStandardChannels(animation, model, source, cancellationToken, instances);
            }

            if (source.MatrixTracks.Count > 0)
            {
                matrixClips.Add(SceneGltfMatrixAnimationBuilder.CreateClip(model, source, clipIndex,
                    animation?.LogicalIndex, cancellationToken, matrixVersion));
            }

            if (source.TransformBases.Count > 0)
            {
                basisClips.Add(SceneGltfTransformBasisBuilder.CreateClip(source, clipIndex, animation?.LogicalIndex,
                    cancellationToken));
            }
        }

        if (matrixClips.Count == 0 && basisClips.Count == 0)
        {
            return;
        }

        var rootExtras = model.Extras?.AsObject() ?? new JsonObject();
        if (matrixClips.Count > 0)
        {
            if (rootExtras.ContainsKey(SceneGltfMatrixAnimationBuilder.ExtrasName))
            {
                throw new InvalidDataException("Source extras contain reserved matrix animation metadata.");
            }

            rootExtras[SceneGltfMatrixAnimationBuilder.ExtrasName] =
                new JsonObject { ["version"] = matrixVersion, ["clips"] = matrixClips };
        }

        if (basisClips.Count > 0)
        {
            if (rootExtras.ContainsKey(SceneGltfTransformBasisBuilder.ExtrasName))
            {
                throw new InvalidDataException("Source extras contain reserved transform basis metadata.");
            }

            rootExtras[SceneGltfTransformBasisBuilder.ExtrasName] =
                new JsonObject { ["version"] = 1, ["clips"] = basisClips };
        }

        model.Extras = rootExtras;
    }

    /// <summary>Appends already lowered geometry channels to a clip that may also carry material pointers.</summary>
    /// <param name="animation">The exact output clip, never selected by display name.</param>
    /// <param name="model">The graph retaining original node identities.</param>
    /// <param name="source">The strict derived clip with ordinary geometry channels.</param>
    /// <param name="token">Cancels key traversal before file publication.</param>
    /// <param name="instances">Optional choice-local fanout; numeric keys and clip identity remain unchanged.</param>
    internal static void AddStandardChannels(Animation animation, ModelRoot model, SceneAnimation source,
        CancellationToken token, ModelGltfLayerInstances? instances = null)
    {
        foreach (var track in source.MorphTracks)
        {
            if (instances is null)
            {
                AddMorph(animation, model.LogicalNodes[track.NodeIndex], track, token);
                continue;
            }

            foreach (var target in instances.Targets(track.NodeIndex, true))
            {
                token.ThrowIfCancellationRequested();
                AddMorph(animation, model.LogicalNodes[target], track, token);
            }
        }

        foreach (var track in source.TransformTracks)
        {
            if (instances is null)
            {
                AddTransform(animation, model.LogicalNodes[track.NodeIndex], track, token);
                continue;
            }

            foreach (var target in instances.Targets(track.NodeIndex))
            {
                token.ThrowIfCancellationRequested();
                AddTransform(animation, model.LogicalNodes[target], track, token);
            }
        }
    }

    /// <summary>Preserves complete morph vectors, including every cubic tangent and targets beyond sparse-eight storage.</summary>
    /// <param name="animation">The exact output clip.</param>
    /// <param name="node">The exact target node.</param>
    /// <param name="track">The validated source channel.</param>
    /// <param name="cancellationToken">Cancellation checked during vector copies.</param>
    private static void AddMorph(Animation animation, Node node, SceneMorphTrack track,
        CancellationToken cancellationToken)
    {
        if (track.Interpolation == SceneInterpolation.CubicSpline)
        {
            var keys = CubicKeys(track.Times, track.TargetCount,
                offset => CopyWeights(track.Weights, offset, track.TargetCount, cancellationToken), cancellationToken);
            animation.CreateMorphChannel(node, keys, track.TargetCount);
        }
        else
        {
            var keys = Keys(track.Times, track.TargetCount,
                offset => CopyWeights(track.Weights, offset, track.TargetCount, cancellationToken), cancellationToken);
            animation.CreateMorphChannel(node, keys, track.TargetCount,
                track.Interpolation == SceneInterpolation.Linear);
        }
    }

    /// <summary>Writes the declared component and interpolation without inferring an alternate base transform.</summary>
    /// <param name="animation">The output clip.</param>
    /// <param name="node">The target node with explicit authored base components.</param>
    /// <param name="track">The validated transform channel.</param>
    /// <param name="cancellationToken">Cancellation checked while copying keys.</param>
    private static void AddTransform(Animation animation, Node node, SceneTransformTrack track,
        CancellationToken cancellationToken)
    {
        if (track.Interpolation is not (SceneInterpolation.Linear or SceneInterpolation.Step
            or SceneInterpolation.CubicSpline))
        {
            throw new NotSupportedException(
                "Source transform interpolation must be lowered explicitly before creating a glTF channel.");
        }

        var cubic = track.Interpolation == SceneInterpolation.CubicSpline;
        if (track.Property == SceneTransformProperty.Rotation)
        {
            if (cubic)
            {
                animation.CreateRotationChannel(node,
                    CubicKeys(track.Times, 4, offset => Rotation(track.Values, offset), cancellationToken));
            }
            else
            {
                animation.CreateRotationChannel(node,
                    Keys(track.Times, 4, offset => Rotation(track.Values, offset), cancellationToken),
                    track.Interpolation == SceneInterpolation.Linear);
            }

            return;
        }

        if (cubic)
        {
            var keys = CubicKeys(track.Times, 3, offset => Vector(track.Values, offset), cancellationToken);
            if (track.Property == SceneTransformProperty.Translation)
            {
                animation.CreateTranslationChannel(node, keys);
            }
            else
            {
                animation.CreateScaleChannel(node, keys);
            }
        }
        else
        {
            var keys = Keys(track.Times, 3, offset => Vector(track.Values, offset), cancellationToken);
            if (track.Property == SceneTransformProperty.Translation)
            {
                animation.CreateTranslationChannel(node, keys, track.Interpolation == SceneInterpolation.Linear);
            }
            else
            {
                animation.CreateScaleChannel(node, keys, track.Interpolation == SceneInterpolation.Linear);
            }
        }
    }

    /// <summary>Copies one typed source vector at each validated time.</summary>
    /// <typeparam name="T">The exact value-vector representation used by the encoder.</typeparam>
    /// <param name="times">Validated unique times.</param>
    /// <param name="stride">Source scalar components per key.</param>
    /// <param name="read">Reads an owned value at a scalar offset.</param>
    /// <param name="cancellationToken">Cancellation checked for every key.</param>
    /// <returns>A time-keyed complete channel.</returns>
    private static Dictionary<float, T> Keys<T>(IReadOnlyList<float> times, int stride, Func<int, T> read,
        CancellationToken cancellationToken)
    {
        var keys = new Dictionary<float, T>(times.Count);
        for (var key = 0; key < times.Count; key++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            keys.Add(times[key], read(key * stride));
        }

        return keys;
    }

    /// <summary>Copies incoming tangent, value and outgoing tangent at every validated cubic key.</summary>
    /// <typeparam name="T">The exact component or morph-vector representation.</typeparam>
    /// <param name="times">Validated source times.</param>
    /// <param name="stride">Scalar components per value vector.</param>
    /// <param name="read">Reads one vector at an explicit source offset.</param>
    /// <param name="cancellationToken">Cancellation checked for each key.</param>
    /// <returns>The complete authored Hermite keys.</returns>
    private static Dictionary<float, (T, T, T)> CubicKeys<T>(IReadOnlyList<float> times, int stride, Func<int, T> read,
        CancellationToken cancellationToken)
    {
        var keys = new Dictionary<float, (T, T, T)>(times.Count);
        for (var key = 0; key < times.Count; key++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var offset = key * stride * 3;
            keys.Add(times[key], (read(offset), read(offset + stride), read(offset + stride * 2)));
        }

        return keys;
    }

    /// <summary>Copies a complete morph value or tangent vector without sparse truncation.</summary>
    /// <param name="source">The immutable source values.</param>
    /// <param name="offset">The validated scalar offset.</param>
    /// <param name="count">The exact mesh-wide target count.</param>
    /// <param name="cancellationToken">Cancellation checked during large target copies.</param>
    /// <returns>An independently owned weight vector.</returns>
    private static ArraySegment<float> CopyWeights(IReadOnlyList<float> source, int offset, int count,
        CancellationToken cancellationToken)
    {
        var result = new float[count];
        for (var index = 0; index < count; index++)
        {
            if ((index & 1023) == 0)
            {
                cancellationToken.ThrowIfCancellationRequested();
            }

            result[index] = source[offset + index];
        }

        return result;
    }

    /// <summary>Reads a validated XYZ vector without conversion.</summary>
    /// <param name="source">The component buffer.</param>
    /// <param name="offset">The first component offset.</param>
    /// <returns>The original three components.</returns>
    private static Vector3 Vector(IReadOnlyList<float> source, int offset)
    {
        return new Vector3(source[offset], source[offset + 1], source[offset + 2]);
    }

    /// <summary>Reads an XYZW value or tangent without normalization or sign changes.</summary>
    /// <param name="source">The component buffer.</param>
    /// <param name="offset">The first component offset.</param>
    /// <returns>The original four components.</returns>
    private static Quaternion Rotation(IReadOnlyList<float> source, int offset)
    {
        return new Quaternion(source[offset], source[offset + 1], source[offset + 2], source[offset + 3]);
    }
}
