using System.Numerics;
using System.Text.Json.Nodes;
using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Preserves constant post-TRS bases without baking quaternion interpolation into sampled matrices.</summary>
internal static class SceneGltfTransformBasisBuilder
{
    /// <summary>The versioned root metadata containing exact source clip and target identities.</summary>
    internal const string ExtrasName = "multitoolTransformBases";

    /// <summary>Writes the complete clip association and every post-transform in source order.</summary>
    /// <param name="source">A validated animation with at least one transform basis.</param>
    /// <param name="clipIndex">Its original scene animation index.</param>
    /// <param name="animationIndex">Its standard glTF animation index when portable channels exist.</param>
    /// <param name="cancellationToken">Cancellation checked while copying bases and finding the playback interval.</param>
    /// <returns>The owned version-one clip record; matrices use System.Numerics row-vector component order.</returns>
    internal static JsonObject CreateClip(SceneAnimation source, int clipIndex, int? animationIndex,
        CancellationToken cancellationToken)
    {
        var clip = new JsonObject
        {
            ["clip"] = clipIndex,
            ["name"] = source.Name,
            ["duration"] = source.DurationSeconds ?? SceneGltfMatrixAnimationBuilder.LastKey(source, cancellationToken)
        };
        if (animationIndex is { } animation)
        {
            clip["animation"] = animation;
        }

        if (source.ExtrasJson is not null)
        {
            clip["extras"] = JsonNode.Parse(source.ExtrasJson);
        }

        var bases = new JsonArray();
        foreach (var basis in source.TransformBases)
        {
            cancellationToken.ThrowIfCancellationRequested();
            bases.Add((JsonNode)new JsonObject
                { ["node"] = basis.NodeIndex, ["postTransform"] = Matrix(basis.PostTransform) });
        }

        clip["bases"] = bases;
        return clip;
    }

    /// <summary>Copies the exact affine values, retaining shear, reflection and singular scale.</summary>
    /// <param name="value">The already validated post-transform.</param>
    /// <returns>Sixteen source-order Float32 values without decomposition or coordinate conversion.</returns>
    private static JsonArray Matrix(Matrix4x4 value)
    {
        return new JsonArray(value.M11, value.M12, value.M13, value.M14, value.M21, value.M22, value.M23, value.M24,
            value.M31, value.M32, value.M33, value.M34, value.M41, value.M42, value.M43, value.M44);
    }
}
