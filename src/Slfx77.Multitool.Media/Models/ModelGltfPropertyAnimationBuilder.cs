// SPDX-License-Identifier: 0BSD

using System.Globalization;
using System.Numerics;
using System.Text.Json.Nodes;
using SharpGLTF.Schema2;
using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Emits geometry, material and node-visibility channels in one original-indexed animation sequence.</summary>
internal static class ModelGltfPropertyAnimationBuilder
{
    /// <summary>Constructs complete clips without using names to associate properties with geometry.</summary>
    /// <param name="model">The prepared graph, with no animation channels yet.</param>
    /// <param name="source">Original clip identities, names and metadata-only entries.</param>
    /// <param name="prepared">Strict geometry channels and separately certified material and visibility curves.</param>
    /// <param name="token">Cancels between clips and pointer keys before file publication.</param>
    /// <param name="instances">Optional layer-instance map for node channels; shared material targets stay shared.</param>
    /// <exception cref="InvalidDataException">The prepared animation identity domains are inconsistent.</exception>
    internal static void Apply(ModelRoot model, ModelDocument source, ModelGltfLoweringResult prepared,
        CancellationToken token, ModelGltfLayerInstances? instances = null)
    {
        token.ThrowIfCancellationRequested();
        if (model.LogicalAnimations.Count != 0)
        {
            throw new InvalidDataException("Property animation emission requires an unpopulated animation domain.");
        }

        prepared.AnimationMap.RequireCounts(source.Animations.Count, prepared.Document.Animations.Count);
        using var inputs = new SceneGltfAnimationInputs(model, token);
        var channels = prepared.PropertyChannels.ToLookup(channel => channel.SourceAnimation);
        var visibility = prepared.VisibilityChannels.ToLookup(channel => channel.SourceAnimation);
        model.UseAnimationPointer();
        for (var index = 0; index < source.Animations.Count; index++)
        {
            token.ThrowIfCancellationRequested();
            var clip = source.Animations[index];
            if (prepared.AnimationMap.OutputIndex(index) is not { } outputIndex)
            {
                continue;
            }

            if (outputIndex != model.LogicalAnimations.Count)
            {
                throw new InvalidDataException("The animation identity map differs from the final emission order.");
            }

            var animation = model.CreateAnimation(clip.Name);
            if (clip.DurationSeconds is { } duration)
            {
                animation.Extras = new JsonObject { ["multitoolDurationSeconds"] = duration };
            }

            if (prepared.AnimationMap.PreparedIndex(index) is { } standardIndex)
            {
                SceneGltfAnimationBuilder.AddStandardChannels(animation, model,
                    prepared.Document.Animations[standardIndex], token, instances);
            }

            foreach (var channel in channels[index])
            {
                EnsureBacking(model, channel);
                Add(animation, channel, token);
            }

            foreach (var channel in visibility[index])
            {
                if (instances is null)
                {
                    AddVisibility(model, animation, channel, token);
                    continue;
                }

                foreach (var target in instances.Targets(channel.OutputNode))
                {
                    token.ThrowIfCancellationRequested();
                    AddVisibility(model, animation, channel with { OutputNode = target }, token);
                }
            }

            if (animation.Channels.Count == 0)
            {
                throw new InvalidDataException("A playing source clip produced no output channels.");
            }
        }

        prepared.AnimationMap.RequireCounts(source.Animations.Count, prepared.Document.Animations.Count,
            model.LogicalAnimations.Count);
    }

    /// <summary>Retains explicit default-valued backing objects after all static material setters have run.</summary>
    /// <param name="model">The output graph retaining exact compacted material identities.</param>
    /// <param name="channel">The admitted pointer target and backing-object requirements.</param>
    private static void EnsureBacking(ModelRoot model, ModelGltfPropertyChannel channel)
    {
        var material = model.LogicalMaterials[channel.OutputMaterial];
        var binding = channel.Binding;
        if (binding.Path.StartsWith("/extensions/KHR_materials_specular/", StringComparison.Ordinal))
        {
            material.EnsureSpecularExtension();
            model.UseExtension("KHR_materials_specular");
        }

        if (binding.RequiredExtension == "KHR_materials_emissive_strength")
        {
            material.EnsureEmissiveStrengthExtension();
        }

        if (binding.TextureChannel is { } textureChannel)
        {
            var channelInfo = material.FindChannel(textureChannel) ??
                              throw new InvalidDataException(
                                  "The admitted animated texture channel is missing from the encoded material.");
            _ = channelInfo.EnsureTextureTransform();
        }

        if (binding.RequiredExtension is { } extension)
        {
            model.UseExtension(extension);
        }
    }

    /// <summary>Writes the node's KHR_node_visibility rest value and its STEP unsigned-byte pointer channel.</summary>
    /// <param name="model">The output graph whose node ordinals equal the source node indices.</param>
    /// <param name="animation">The exact output clip.</param>
    /// <param name="channel">The admitted binary STEP keys.</param>
    /// <param name="token">Cancels key copying before an encoded output exists.</param>
    /// <remarks>
    ///     An existing hidden rest value is retained. An absent extension supplies visible rest;
    ///     SharpGLTF retains its backing object for the pointer. The extension is declared used, not required.
    /// </remarks>
    /// <exception cref="InvalidDataException">The channel's node is outside the output graph.</exception>
    private static void AddVisibility(ModelRoot model, Animation animation, ModelGltfVisibilityChannel channel,
        CancellationToken token)
    {
        if ((uint)channel.OutputNode >= (uint)model.LogicalNodes.Count)
        {
            throw new InvalidDataException("An animated visibility node is outside the output node domain.");
        }

        var node = model.LogicalNodes[channel.OutputNode];
        node.SetVisibility(!node.TryGetVisibility(out var visible) || visible);
        model.UseExtension(ModelGltfVisibilityChannels.ExtensionName, false);
        var curve = channel.Curve;
        var keys = new Dictionary<float, bool>(curve.Times.Count);
        for (var key = 0; key < curve.Times.Count; key++)
        {
            token.ThrowIfCancellationRequested();
            keys.Add(curve.Times[key], curve.Values[key] > 0);
        }

        animation.CreateVisibilityChannel(node, keys);
    }

    /// <summary>Selects the numeric accessor width without treating four-component values as rotations.</summary>
    /// <param name="animation">The exact output clip.</param>
    /// <param name="channel">The compacted material target and complete sampled values.</param>
    /// <param name="token">Cancels key copying before an encoded output exists.</param>
    private static void Add(Animation animation, ModelGltfPropertyChannel channel, CancellationToken token)
    {
        var curve = channel.Curve;
        var path = "/materials/" + channel.OutputMaterial.ToString(CultureInfo.InvariantCulture) + channel.Binding.Path;
        switch (curve.Width)
        {
            case 1: AddKeys(animation, path, curve, offset => curve.Values[offset], token); break;
            case 2:
                AddKeys(animation, path, curve, offset => new Vector2(curve.Values[offset], curve.Values[offset + 1]),
                    token); break;
            case 3:
                AddKeys(animation, path, curve,
                    offset => new Vector3(curve.Values[offset], curve.Values[offset + 1], curve.Values[offset + 2]),
                    token); break;
            case 4:
                AddKeys(animation, path, curve,
                    offset => new Vector4(curve.Values[offset], curve.Values[offset + 1], curve.Values[offset + 2],
                        curve.Values[offset + 3]), token); break;
            default: throw new InvalidDataException("A material pointer requires one through four numeric components.");
        }
    }

    /// <summary>Copies complete values and derivatives through the maintained dependency's numeric pointer API.</summary>
    /// <typeparam name="T">An ordinary scalar or numeric vector, never a quaternion.</typeparam>
    /// <param name="animation">The exact output animation.</param>
    /// <param name="path">Trusted indexed pointer to an existing or spec-default property.</param>
    /// <param name="curve">Complete lowered numeric payload.</param>
    /// <param name="read">Reads one owned numeric vector from a scalar offset.</param>
    /// <param name="token">Cancels every key copy.</param>
    private static void AddKeys<T>(Animation animation, string path, ModelGltfNumericCurve curve,
        Func<int, T> read, CancellationToken token)
    {
        if (curve.Interpolation == SceneInterpolation.CubicSpline)
        {
            var keys = new Dictionary<float, (T TangentIn, T Value, T TangentOut)>(curve.Times.Count);
            for (var key = 0; key < curve.Times.Count; key++)
            {
                token.ThrowIfCancellationRequested();
                var start = key * 3 * curve.Width;
                keys.Add(curve.Times[key], (read(start), read(start + curve.Width), read(start + 2 * curve.Width)));
            }

            animation.DangerousCreatePointerChannel<T>(path, keys);
        }
        else
        {
            var keys = new Dictionary<float, T>(curve.Times.Count);
            for (var key = 0; key < curve.Times.Count; key++)
            {
                token.ThrowIfCancellationRequested();
                keys.Add(curve.Times[key], read(key * curve.Width));
            }

            animation.DangerousCreatePointerChannel(path, keys, curve.Interpolation == SceneInterpolation.Linear);
        }
    }
}
