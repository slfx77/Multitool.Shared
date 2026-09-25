namespace Slfx77.Multitool.Core.Models;

/// <summary>An exact-node local transform channel with explicit key and tangent storage.</summary>
public sealed class SceneTransformTrack
{
    /// <summary>Copies key times and component values without baking or changing interpolation.</summary>
    /// <param name="nodeIndex">The exact target node, including a specific placement.</param>
    /// <param name="property">The translation, rotation or scale component.</param>
    /// <param name="times">Finite strictly increasing source seconds; negative times require an explicit clip or track clock.</param>
    /// <param name="values">Key-major components; cubic keys contain incoming tangent, value, then outgoing tangent.</param>
    /// <param name="interpolation">The exact supported interpolation policy.</param>
    /// <param name="clock">Optional source controller clock, composed after the containing clip clock.</param>
    public SceneTransformTrack(int nodeIndex, SceneTransformProperty property, IEnumerable<float> times,
        IEnumerable<float> values, SceneInterpolation interpolation = SceneInterpolation.Linear, SceneAnimationClock? clock = null)
    {
        NodeIndex = nodeIndex;
        Property = property;
        Times = SceneCollections.Copy(times);
        Values = SceneCollections.Copy(values);
        Interpolation = interpolation;
        Clock = clock;
    }

    /// <summary>Shares the owned immutable key buffers while retaining the component and interpolation declarations.</summary>
    /// <param name="source">The original track whose payload remains unchanged.</param>
    /// <param name="nodeIndex">The validated node index in the composed document.</param>
    private SceneTransformTrack(SceneTransformTrack source, int nodeIndex)
    {
        NodeIndex = nodeIndex;
        Property = source.Property;
        Times = source.Times;
        Values = source.Values;
        Interpolation = source.Interpolation;
        Clock = source.Clock;
    }

    /// <summary>Retargets a component channel without copying its key times, values, or cubic tangents.</summary>
    /// <param name="nodeIndex">The nonnegative exact target node in the composed document.</param>
    /// <returns>A track sharing the original immutable payload and preserving component and interpolation.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The node index is negative.</exception>
    internal SceneTransformTrack WithNodeIndex(int nodeIndex)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(nodeIndex);
        return new SceneTransformTrack(this, nodeIndex);
    }

    /// <summary>The exact target node; labels are not identities.</summary>
    public int NodeIndex { get; }
    /// <summary>The single authored local component targeted by this channel.</summary>
    public SceneTransformProperty Property { get; }
    /// <summary>The source key times in seconds.</summary>
    public IReadOnlyList<float> Times { get; }
    /// <summary>Owned key-major component values and, for cubic interpolation, both source tangents.</summary>
    public IReadOnlyList<float> Values { get; }
    /// <summary>The interpolation policy; no fallback to linear is permitted.</summary>
    public SceneInterpolation Interpolation { get; }
    /// <summary>The optional controller clock applied after the containing clip clock, or directly when no clip clock exists.</summary>
    public SceneAnimationClock? Clock { get; }

}
