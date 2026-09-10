namespace Slfx77.Multitool.Core.Models;

/// <summary>Owned vertex-major skin influences with no implicit pruning or renormalization.</summary>
public sealed class SceneSkinInfluences
{
    /// <summary>Copies parallel joint and weight buffers with an explicit per-vertex stride.</summary>
    /// <param name="influencesPerVertex">The positive stride; the final vertex domain is validated with its primitive.</param>
    /// <param name="jointIndices">Indices into the bound skin's joint palette, including zero-weight slots.</param>
    /// <param name="weights">Finite nonnegative weights; each vertex must sum to one within the documented tolerance.</param>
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
    /// <summary>Vertex-major weights, parallel to joint indices.</summary>
    public IReadOnlyList<float> Weights { get; }
}
