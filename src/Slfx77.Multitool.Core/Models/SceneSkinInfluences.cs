namespace Slfx77.Multitool.Core.Models;

/// <summary>Owned vertex-major skin influences with no implicit pruning or renormalization.</summary>
public sealed class SceneSkinInfluences
{
    /// <summary>Copies parallel joint and weight buffers with an explicit per-vertex stride.</summary>
    /// <param name="influencesPerVertex">The positive stride; the final vertex domain is validated with its primitive.</param>
    /// <param name="jointIndices">Indices into the bound skin's joint palette, including zero-weight slots.</param>
    /// <param name="weights">
    ///     Finite authored weights, including signed values, repeated slots and non-unit sums.
    ///     Structural validation preserves them; legacy consumers require nonnegative normalized weights without
    ///     repeated nonzero contributions for the same joint.
    /// </param>
    public SceneSkinInfluences(int influencesPerVertex, IEnumerable<int> jointIndices, IEnumerable<float> weights)
    {
        InfluencesPerVertex = influencesPerVertex;
        JointIndices = SceneCollections.Copy(jointIndices);
        Weights = SceneCollections.Copy(weights);
    }

    /// <summary>The number of ordered slots per vertex; more than four influences remain representable.</summary>
    public int InfluencesPerVertex { get; }

    /// <summary>Vertex-major joint-palette indices, without vertex welding or reordering.</summary>
    public IReadOnlyList<int> JointIndices { get; }

    /// <summary>Exact vertex-major weights, parallel to joint indices, without normalization or duplicate merging.</summary>
    public IReadOnlyList<float> Weights { get; }
}
