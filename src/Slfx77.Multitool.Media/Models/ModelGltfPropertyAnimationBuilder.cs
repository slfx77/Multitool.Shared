// SPDX-License-Identifier: 0BSD
using System.Globalization;
using System.Numerics;
using System.Text.Json.Nodes;
using SharpGLTF.Schema2;
using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Emits geometry and material channels in one original-indexed animation sequence.</summary>
internal static class ModelGltfPropertyAnimationBuilder
{
    /// <summary>Constructs complete clips without using names to associate properties with geometry.</summary>
    /// <param name="model">The prepared graph, with no animation channels yet.</param>
    /// <param name="source">Original clip identities, names and metadata-only entries.</param>
    /// <param name="prepared">Strict geometry channels and separately certified material curves.</param>
    /// <param name="token">Cancels between clips and pointer keys before file publication.</param>
    /// <exception cref="InvalidDataException">The prepared animation identity domains are inconsistent.</exception>
    internal static void Apply(ModelRoot model, ModelDocument source, ModelGltfLoweringResult prepared, CancellationToken token)
    {
        if (model.LogicalAnimations.Count != 0)
            throw new InvalidDataException("Property animation emission requires an unpopulated animation domain.");
        var channels = prepared.PropertyChannels.ToLookup(channel => channel.SourceAnimation);
        var standardIndex = 0;
        model.UseAnimationPointer(required: true);
        for (var index = 0; index < source.Animations.Count; index++)
        {
            token.ThrowIfCancellationRequested();
            var clip = source.Animations[index];
            if (!ModelGltfTransformChannels.HasPlayback(clip, token)) continue;
            var animation = model.CreateAnimation(clip.Name);
            if (clip.DurationSeconds is { } duration)
                animation.Extras = new JsonObject { ["multitoolDurationSeconds"] = duration };
            if (ModelGltfTransformChannels.HasStandardPlayback(clip, token))
                SceneGltfAnimationBuilder.AddStandardChannels(animation, model,
                    prepared.Document.Animations[standardIndex++], token);
            foreach (var channel in channels[index]) Add(animation, channel, token);
            if (animation.Channels.Count == 0)
                throw new InvalidDataException("A playing source clip produced no output channels.");
        }
        if (standardIndex != prepared.Document.Animations.Count)
            throw new InvalidDataException("The prepared standard animation domain was not consumed completely.");
    }

    /// <summary>Preserves numeric RGBA components and cubic derivatives without quaternion normalization.</summary>
    /// <param name="animation">The exact output clip.</param>
    /// <param name="channel">The compacted material target and complete sampled values.</param>
    /// <param name="token">Cancels key copying before an encoded output exists.</param>
    private static void Add(Animation animation, ModelGltfPropertyChannel channel, CancellationToken token)
    {
        var curve = channel.Curve;
        var path = "/materials/" + channel.OutputMaterial.ToString(CultureInfo.InvariantCulture) +
            "/pbrMetallicRoughness/baseColorFactor";
        if (curve.Interpolation == SceneInterpolation.CubicSpline)
        {
            var keys = new Dictionary<float, (Vector4 TangentIn, Vector4 Value, Vector4 TangentOut)>(curve.Times.Count);
            for (var key = 0; key < curve.Times.Count; key++)
            {
                token.ThrowIfCancellationRequested();
                keys.Add(curve.Times[key], (Read(curve, key * 12), Read(curve, key * 12 + 4), Read(curve, key * 12 + 8)));
            }
            animation.DangerousCreatePointerChannel<Vector4>(path, keys);
        }
        else
        {
            var keys = new Dictionary<float, Vector4>(curve.Times.Count);
            for (var key = 0; key < curve.Times.Count; key++)
            {
                token.ThrowIfCancellationRequested();
                keys.Add(curve.Times[key], Read(curve, key * 4));
            }
            animation.DangerousCreatePointerChannel(path, keys, linear: curve.Interpolation == SceneInterpolation.Linear);
        }
    }

    /// <summary>Reads four independent values in the packed material domain.</summary>
    private static Vector4 Read(ModelGltfNumericCurve curve, int offset) => new(
        curve.Values[offset], curve.Values[offset + 1], curve.Values[offset + 2], curve.Values[offset + 3]);
}
