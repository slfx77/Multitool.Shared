// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Models;

/// <summary>Drives one node's individual morph target with its own scalar curve and controller clock.</summary>
public sealed class SceneMorphTargetTrack
{
    /// <summary>Retains one target's immutable weight curve without merging it with other targets' timing.</summary>
    /// <param name="nodeIndex">The exact target node, including a specific instance of a shared mesh.</param>
    /// <param name="targetIndex">The morph target ordinal in the node's mesh.</param>
    /// <param name="weight">The scalar source weight curve.</param>
    /// <param name="clock">Optional controller clock, composed after the containing clip clock.</param>
    /// <param name="sourcePolicy">Optional original priority and evidence, retained without inferring arbitration.</param>
    /// <exception cref="ArgumentNullException">The weight curve is null.</exception>
    /// <remarks>
    ///     Document validation checks target identity, scalar width and competing morph drivers; other targets retain
    ///     their defaults.
    /// </remarks>
    public SceneMorphTargetTrack(int nodeIndex, int targetIndex, SceneCurve weight, SceneAnimationClock? clock = null,
        SceneAnimationTrackSourcePolicy? sourcePolicy = null)
    {
        ArgumentNullException.ThrowIfNull(weight);
        NodeIndex = nodeIndex;
        TargetIndex = targetIndex;
        Weight = weight;
        Clock = clock;
        SourcePolicy = sourcePolicy;
    }

    /// <summary>The exact target node; shared meshes may have independently animated placements.</summary>
    public int NodeIndex { get; }

    /// <summary>The morph target ordinal in the node's mesh.</summary>
    public int TargetIndex { get; }

    /// <summary>The immutable scalar weight curve with its own key times and interpolation.</summary>
    public SceneCurve Weight { get; }

    /// <summary>The optional controller clock applied after the containing clip clock.</summary>
    public SceneAnimationClock? Clock { get; }

    /// <summary>The original track policy, separate from runtime layer weights.</summary>
    public SceneAnimationTrackSourcePolicy? SourcePolicy { get; }

    /// <summary>Retargets the node while sharing the immutable weight curve and preserving its target ordinal.</summary>
    /// <param name="nodeIndex">The nonnegative exact target node in the composed document.</param>
    /// <returns>A track with the supplied node and unchanged target, weight curve, clock and source policy.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The node index is negative.</exception>
    internal SceneMorphTargetTrack WithNodeIndex(int nodeIndex)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(nodeIndex);
        return new SceneMorphTargetTrack(nodeIndex, TargetIndex, Weight, Clock, SourcePolicy);
    }
}
