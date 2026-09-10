namespace Slfx77.Multitool.Core.Models;

/// <summary>An exact-node local transform channel with explicit key and tangent storage.</summary>
public sealed class SceneTransformTrack
{
    /// <summary>Copies key times and component values without baking or changing interpolation.</summary>
    /// <param name="nodeIndex">The exact target node, including a specific placement.</param>
    /// <param name="property">The translation, rotation or scale component.</param>
    /// <param name="times">Finite nonnegative, strictly increasing seconds.</param>
    /// <param name="values">Key-major components; cubic keys contain incoming tangent, value, then outgoing tangent.</param>
    /// <param name="interpolation">The exact supported interpolation policy.</param>
    public SceneTransformTrack(int nodeIndex, SceneTransformProperty property, IEnumerable<float> times,
        IEnumerable<float> values, SceneInterpolation interpolation = SceneInterpolation.Linear)
    {
        NodeIndex = nodeIndex;
        Property = property;
        Times = SceneCollections.Copy(times);
        Values = SceneCollections.Copy(values);
        Interpolation = interpolation;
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
}
