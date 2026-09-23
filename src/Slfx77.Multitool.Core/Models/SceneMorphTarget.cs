using System.Numerics;

namespace Slfx77.Multitool.Core.Models;

/// <summary>Owned position and optional authored normal/tangent deltas in the exact primitive vertex domain.</summary>
public sealed class SceneMorphTarget
{
    /// <summary>Copies one named target without welding or recomputing deltas.</summary>
    /// <param name="name">Source target label; array order remains identity.</param>
    /// <param name="positionDeltas">Required vertex-parallel position deltas, including zeros for unchanged positions.</param>
    /// <param name="normalDeltas">Optional authored normal deltas; absence never requests a reconstructed direction.</param>
    /// <param name="tangentDeltas">Optional authored tangent xyz deltas; base handedness remains unchanged.</param>
    public SceneMorphTarget(string name, IEnumerable<Vector3> positionDeltas,
        IEnumerable<Vector3>? normalDeltas = null, IEnumerable<Vector3>? tangentDeltas = null)
    {
        ArgumentNullException.ThrowIfNull(name);
        Name = name;
        PositionDeltas = SceneCollections.Copy(positionDeltas);
        NormalDeltas = normalDeltas is null ? null : SceneCollections.Copy(normalDeltas);
        TangentDeltas = tangentDeltas is null ? null : SceneCollections.Copy(tangentDeltas);
    }

    /// <summary>A target label; index order defines target identity.</summary>
    public string Name { get; }
    /// <summary>Position deltas parallel to the primitive vertices.</summary>
    public IReadOnlyList<Vector3> PositionDeltas { get; }
    /// <summary>Optional authored normal deltas parallel to the vertices, without normalization or derivative inference.</summary>
    public IReadOnlyList<Vector3>? NormalDeltas { get; }
    /// <summary>Optional authored tangent xyz deltas parallel to an existing authored tangent basis.</summary>
    public IReadOnlyList<Vector3>? TangentDeltas { get; }
}
