using System.Numerics;

namespace Slfx77.Multitool.Core.Models;

/// <summary>
///     Owned relative or absolute positions and optional authored direction deltas in the exact primitive vertex
///     domain.
/// </summary>
public sealed class SceneMorphTarget
{
    /// <summary>Copies one named target without welding or recomputing deltas.</summary>
    /// <param name="name">Source target label; array order remains identity.</param>
    /// <param name="positionDeltas">
    ///     Vertex-parallel relative positions, including zeros for unchanged positions; empty for
    ///     absolute targets.
    /// </param>
    /// <param name="normalDeltas">Optional authored normal deltas; absence never requests a reconstructed direction.</param>
    /// <param name="tangentDeltas">Optional authored tangent xyz deltas; base handedness remains unchanged.</param>
    /// <param name="absolutePositions">
    ///     Optional complete target positions; null selects relative semantics. No base positions
    ///     are subtracted.
    /// </param>
    /// <remarks>
    ///     Construction snapshots source values; scene validation checks domains and rejects absolute forms in
    ///     legacy consumers until a writer explicitly lowers them. Structural validation accepts well-formed absolute
    ///     positions. Normal and tangent channels remain deltas in either form.
    /// </remarks>
    public SceneMorphTarget(string name, IEnumerable<Vector3> positionDeltas,
        IEnumerable<Vector3>? normalDeltas = null, IEnumerable<Vector3>? tangentDeltas = null,
        IEnumerable<Vector3>? absolutePositions = null)
    {
        ArgumentNullException.ThrowIfNull(name);
        Name = name;
        PositionDeltas = SceneCollections.Copy(positionDeltas);
        NormalDeltas = normalDeltas is null ? null : SceneCollections.Copy(normalDeltas);
        TangentDeltas = tangentDeltas is null ? null : SceneCollections.Copy(tangentDeltas);
        AbsolutePositions = absolutePositions is null ? null : SceneCollections.Copy(absolutePositions);
    }

    /// <summary>A target label; index order defines target identity.</summary>
    public string Name { get; }

    /// <summary>Position deltas parallel to the primitive vertices, or empty when absolute positions are supplied.</summary>
    public IReadOnlyList<Vector3> PositionDeltas { get; }

    /// <summary>Optional complete target positions in the source vertex domain; null retains relative semantics.</summary>
    /// <remarks>
    ///     These are never interpreted as deltas. Legacy validation and pose evaluation reject this form;
    ///     <see cref="SceneValidation.ValidateStructure" /> checks its source domain without lowering.
    /// </remarks>
    public IReadOnlyList<Vector3>? AbsolutePositions { get; }

    /// <summary>Optional authored normal deltas parallel to the vertices, without normalization or derivative inference.</summary>
    public IReadOnlyList<Vector3>? NormalDeltas { get; }

    /// <summary>Optional authored tangent xyz deltas parallel to an existing authored tangent basis.</summary>
    public IReadOnlyList<Vector3>? TangentDeltas { get; }
}
