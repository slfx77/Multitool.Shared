// SPDX-License-Identifier: 0BSD

using System.Collections.ObjectModel;

namespace Slfx77.Multitool.Core.Models;

/// <summary>Mixes one upper layer onto the accumulated surface by a mask weight, channel by channel.</summary>
/// <remarks>
///     The layer index is explicit, so any pairing is expressible; Starfield's shader mixes layer slot i with blender
///     slot i - 1 (RE-SF1), and the reader states that pairing. Channels not listed stay unchanged. Scene validation
///     checks that the index names one of the stack's layers. The rule names the engine's blend mode and its
///     provenance; the source parameters keep the engine's exact values for a per-game evaluator.
/// </remarks>
public sealed class SceneMaterialLayerBlend
{
    /// <summary>The maximum number of retained source parameters on one blend, mask or coverage declaration.</summary>
    public const int MaximumSourceParameters = 64;

    /// <summary>Retains one exact blend.</summary>
    /// <param name="layerIndex">The upper layer mixed onto the accumulation, from 1.</param>
    /// <param name="mask">The weight.</param>
    /// <param name="channels">The changed channels, each at most once.</param>
    /// <param name="rule">The engine identity of the blend and its provenance.</param>
    /// <param name="sourceParameters">Optional exact source parameters, in source order.</param>
    /// <exception cref="ArgumentNullException">The mask, channel list or rule is null.</exception>
    /// <exception cref="ArgumentException">The channel list is empty, repeats a channel or holds null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">
    ///     The layer index is outside 1 to the stack limit, or a list exceeds its
    ///     limit.
    /// </exception>
    public SceneMaterialLayerBlend(int layerIndex, SceneMaterialLayerMask mask,
        IEnumerable<SceneMaterialLayerChannelBlend> channels, SceneMaterialRule rule,
        IEnumerable<SceneMaterialSourceParameter>? sourceParameters = null)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(layerIndex, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(layerIndex, SceneMaterialLayerStack.MaximumLayers);
        ArgumentNullException.ThrowIfNull(mask);
        ArgumentNullException.ThrowIfNull(channels);
        ArgumentNullException.ThrowIfNull(rule);
        LayerIndex = layerIndex;
        Mask = mask;
        Channels = CopyChannels(channels);
        Rule = rule;
        SourceParameters =
            SceneMaterialLayerStackValidation.Copy(sourceParameters, MaximumSourceParameters,
                nameof(sourceParameters));
    }

    /// <summary>The upper layer mixed onto the accumulation.</summary>
    public int LayerIndex { get; }

    /// <summary>The weight.</summary>
    public SceneMaterialLayerMask Mask { get; }

    /// <summary>The changed channels in declaration order; channels not listed stay unchanged.</summary>
    public IReadOnlyList<SceneMaterialLayerChannelBlend> Channels { get; }

    /// <summary>The engine identity of the blend, such as "bmt.starfield.ce2.blender/PositionContrast".</summary>
    public SceneMaterialRule Rule { get; }

    /// <summary>The exact source parameters, in source order.</summary>
    public IReadOnlyList<SceneMaterialSourceParameter> SourceParameters { get; }

    /// <summary>Copies this blend with its mask's bindings mapped and every other member kept.</summary>
    /// <param name="map">Maps one present binding.</param>
    /// <returns>The mapped blend.</returns>
    internal SceneMaterialLayerBlend MapBindings(Func<SceneTextureBinding, SceneTextureBinding> map)
    {
        return new SceneMaterialLayerBlend(LayerIndex, Mask.MapBindings(map), Channels, Rule, SourceParameters);
    }

    /// <summary>Copies the channel list, requiring at least one channel and no repeated channel.</summary>
    /// <param name="channels">The source sequence, enumerated once.</param>
    /// <returns>The owned list.</returns>
    /// <exception cref="ArgumentException">The list is empty, repeats a channel or holds null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The list exceeds the number of channels.</exception>
    private static ReadOnlyCollection<SceneMaterialLayerChannelBlend> CopyChannels(
        IEnumerable<SceneMaterialLayerChannelBlend> channels)
    {
        var copy = SceneMaterialLayerStackValidation.Copy(channels,
            Enum.GetValues<SceneMaterialLayerChannel>().Length, nameof(channels));
        if (copy.Count == 0)
        {
            throw new ArgumentException("A blend changes at least one channel.", nameof(channels));
        }

        if (copy.Select(static channel => channel.Channel).Distinct().Count() != copy.Count)
        {
            throw new ArgumentException("A blend lists each channel at most once.", nameof(channels));
        }

        return copy;
    }
}
