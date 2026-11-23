// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Captures the precise stored skin point rejected by a synchronous position-admission callback.</summary>
internal static class ModelGltfSkinPositionFailure
{
    /// <summary>Stable exception-data key; its value is a dictionary of owned scalar and array snapshots.</summary>
    internal const string DataKey = "Slfx77.Multitool.Media.Models.SkinPositionFailure";

    /// <summary>
    ///     Adds failure-only context without replacing the exception, retaining scratch arrays, or traversing other
    ///     geometry.
    /// </summary>
    /// <param name="failure">The original position-admission exception, subsequently rethrown unchanged.</param>
    /// <param name="source">The validated source containing the exact original placement and skin identities.</param>
    /// <param name="placement">Compact node and original node, mesh, primitive and vertex indices.</param>
    /// <param name="joints">Every ordered palette slot, including duplicate and zero-weight identities.</param>
    /// <param name="original">The current vertex's original stored weights.</param>
    /// <param name="written">The corresponding stored weights used by the GLB writer.</param>
    /// <param name="proof">Completed point evidence that immediately preceded the failed admission callback.</param>
    /// <remarks>
    ///     Work and owned storage are O(influences), bounded by the already admitted influence count. Arrays
    ///     are copied only after rejection; no later vertex is evaluated and no failed evidence is admitted.
    /// </remarks>
    internal static void Attach(NotSupportedException failure, ModelDocument source,
        (int CompactNode, int Node, int Mesh, int Primitive, int Vertex) placement,
        ReadOnlySpan<int> joints, ReadOnlySpan<float> original, ReadOnlySpan<float> written,
        SceneSkinPositionError proof)
    {
        var skinIndex = source.Nodes[placement.Node].SkinIndex!.Value;
        var skin = source.Skins[skinIndex];
        var position = source.Meshes[placement.Mesh].Primitives[placement.Primitive].Vertices[placement.Vertex]
            .Position;
        var sourceJointNodes = new int[joints.Length];
        for (var slot = 0; slot < joints.Length; slot++)
        {
            sourceJointNodes[slot] = skin.JointNodeIndices[joints[slot]];
        }

        failure.Data[DataKey] = new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["kind"] = "skin-position",
            ["compactNode"] = placement.CompactNode,
            ["node"] = placement.Node,
            ["mesh"] = placement.Mesh,
            ["primitive"] = placement.Primitive,
            ["vertex"] = placement.Vertex,
            ["skin"] = skinIndex,
            ["position"] = new[] { position.X, position.Y, position.Z },
            ["paletteJointIndices"] = joints.ToArray(),
            ["sourceJointNodes"] = sourceJointNodes,
            ["sourceWeights"] = original.ToArray(),
            ["writtenWeights"] = written.ToArray(),
            ["sourceAxisErrors"] = proof.Position.SourceArithmeticErrors.ToArray(),
            ["destinationAxisErrors"] = proof.Position.DestinationErrors.ToArray(),
            ["weightAxisErrors"] = proof.WeightConversionAxisErrors.ToArray(),
            ["combinedAxisErrors"] = proof.Position.MaximumAbsoluteAxisErrors.ToArray(),
            ["vertexBound"] = proof.MaximumEuclideanDisplacement
        };
    }
}
