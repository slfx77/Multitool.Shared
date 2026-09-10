using System.Numerics;

namespace Slfx77.Multitool.Core.Models;

/// <summary>Owned position deltas in the exact primitive vertex domain.</summary>
public sealed class SceneMorphTarget
{
    /// <summary>Copies one named target without welding or recomputing deltas.</summary>
    public SceneMorphTarget(string name, IEnumerable<Vector3> positionDeltas)
    {
        ArgumentNullException.ThrowIfNull(name);
        Name = name;
        PositionDeltas = SceneCollections.Copy(positionDeltas);
    }

    /// <summary>A target label; index order defines target identity.</summary>
    public string Name { get; }
    /// <summary>Position deltas parallel to the primitive vertices.</summary>
    public IReadOnlyList<Vector3> PositionDeltas { get; }
}
