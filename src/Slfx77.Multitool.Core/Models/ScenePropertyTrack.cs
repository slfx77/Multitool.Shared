// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Models;

/// <summary>Drives one typed material, texture-layer or visibility property with an immutable numeric curve.</summary>
public sealed class ScenePropertyTrack
{
    /// <summary>Retains the target, source curve and controller declarations without changing interpolation.</summary>
    /// <param name="target">The exact property and document identity to animate.</param>
    /// <param name="curve">The numeric source curve, with the width required by the target kind.</param>
    /// <param name="clock">Optional controller clock, composed after the containing clip clock.</param>
    /// <param name="sourcePolicy">Optional original priority and evidence, retained without inferring arbitration.</param>
    /// <exception cref="ArgumentNullException">The curve is null.</exception>
    /// <remarks>Document validation checks the target, curve width, interpolation and competing property drivers.</remarks>
    public ScenePropertyTrack(ScenePropertyTarget target, SceneCurve curve, SceneAnimationClock? clock = null,
        SceneAnimationTrackSourcePolicy? sourcePolicy = null)
    {
        ArgumentNullException.ThrowIfNull(curve);
        Target = target;
        Curve = curve;
        Clock = clock;
        SourcePolicy = sourcePolicy;
    }

    /// <summary>The exact property identity, including the texture-layer occurrence when applicable.</summary>
    public ScenePropertyTarget Target { get; }

    /// <summary>The immutable numeric curve, independent of the target's presentation or rendering backend.</summary>
    public SceneCurve Curve { get; }

    /// <summary>The optional controller clock applied after the containing clip clock.</summary>
    public SceneAnimationClock? Clock { get; }

    /// <summary>The original track policy, separate from runtime layer weights.</summary>
    public SceneAnimationTrackSourcePolicy? SourcePolicy { get; }

    /// <summary>Retargets the property while sharing its immutable curve and source declarations.</summary>
    /// <param name="target">The rebased property identity in the composed document.</param>
    /// <returns>A track with the supplied target and unchanged curve, clock and source policy.</returns>
    internal ScenePropertyTrack WithTarget(ScenePropertyTarget target)
    {
        return new ScenePropertyTrack(target, Curve, Clock, SourcePolicy);
    }
}
