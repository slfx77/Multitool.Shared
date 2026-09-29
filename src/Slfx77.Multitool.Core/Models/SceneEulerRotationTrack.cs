// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Models;

/// <summary>Drives one node's local rotation from three scalar curves with independent keys and interpolation.</summary>
public sealed class SceneEulerRotationTrack
{
    /// <summary>Retains immutable axis curves and their common controller clock without resampling.</summary>
    /// <param name="nodeIndex">The exact target node, including a specific placement.</param>
    /// <param name="order">The declared order in which the sampled rotations compose.</param>
    /// <param name="x">The scalar X-axis angle curve in radians.</param>
    /// <param name="y">The scalar Y-axis angle curve in radians.</param>
    /// <param name="z">The scalar Z-axis angle curve in radians.</param>
    /// <param name="clock">Optional controller clock, composed after the containing clip clock.</param>
    /// <param name="sourcePolicy">Optional original priority and evidence, retained without inferring arbitration.</param>
    /// <exception cref="ArgumentNullException">An axis curve is null.</exception>
    /// <remarks>Document validation checks node identity, curve widths, order and competing rotation drivers.</remarks>
    public SceneEulerRotationTrack(int nodeIndex, SceneEulerOrder order, SceneCurve x, SceneCurve y, SceneCurve z,
        SceneAnimationClock? clock = null, SceneAnimationTrackSourcePolicy? sourcePolicy = null)
    {
        ArgumentNullException.ThrowIfNull(x);
        ArgumentNullException.ThrowIfNull(y);
        ArgumentNullException.ThrowIfNull(z);
        NodeIndex = nodeIndex;
        Order = order;
        X = x;
        Y = y;
        Z = z;
        Clock = clock;
        SourcePolicy = sourcePolicy;
    }

    /// <summary>The exact target node; display names are not identities.</summary>
    public int NodeIndex { get; }

    /// <summary>The declared composition order, independent of each axis curve's interpolation.</summary>
    public SceneEulerOrder Order { get; }

    /// <summary>The immutable scalar X-axis angle curve in radians.</summary>
    public SceneCurve X { get; }

    /// <summary>The immutable scalar Y-axis angle curve in radians.</summary>
    public SceneCurve Y { get; }

    /// <summary>The immutable scalar Z-axis angle curve in radians.</summary>
    public SceneCurve Z { get; }

    /// <summary>The optional controller clock applied after the containing clip clock.</summary>
    public SceneAnimationClock? Clock { get; }

    /// <summary>The original track policy, separate from runtime layer weights.</summary>
    public SceneAnimationTrackSourcePolicy? SourcePolicy { get; }

    /// <summary>Retargets the rotation while sharing all immutable curves and source declarations.</summary>
    /// <param name="nodeIndex">The nonnegative exact target node in the composed document.</param>
    /// <returns>A track with the supplied node and unchanged axis curves, order, clock and source policy.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The node index is negative.</exception>
    internal SceneEulerRotationTrack WithNodeIndex(int nodeIndex)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(nodeIndex);
        return new SceneEulerRotationTrack(nodeIndex, Order, X, Y, Z, Clock, SourcePolicy);
    }
}
