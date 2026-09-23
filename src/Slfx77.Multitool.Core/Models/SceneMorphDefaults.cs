namespace Slfx77.Multitool.Core.Models;

/// <summary>Resolves authored rest weights without allocating another pose buffer.</summary>
internal static class SceneMorphDefaults
{
    /// <summary>Returns the exact node override, mesh defaults, or implicit zero vector.</summary>
    /// <param name="document">The validated immutable scene.</param>
    /// <param name="nodeIndex">The exact placement whose authored appearance is requested.</param>
    /// <returns>Borrowed immutable weights, or null when no vector is authored and rest weights are implicitly zero.</returns>
    internal static IReadOnlyList<float>? Get(SceneDocument document, int nodeIndex)
    {
        var node = document.Nodes[nodeIndex];
        return node.MorphWeights ?? (node.MeshIndex is { } mesh ? document.Meshes[mesh].MorphWeights : null);
    }
}
