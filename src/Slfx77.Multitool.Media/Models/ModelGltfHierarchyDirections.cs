// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Connects authored lit vertex directions and their actual GLB storage to complete transport evidence.</summary>
internal static class ModelGltfHierarchyDirections
{
    internal const double MaximumDegrees = .1;

    /// <summary>Identifies material occurrences whose authored direction transport affects lighting.</summary>
    internal static bool IsLit(ModelDocument source, ScenePrimitive primitive)
    {
        return primitive.MaterialIndex is not { } material || !source.Materials[material].Unlit;
    }

    /// <summary>Refuses surface-derived directions until posed triangle-area error is also certified.</summary>
    internal static void Validate(ScenePrimitive primitive)
    {
        if (primitive.NormalMode != SceneNormalMode.Vertex)
        {
            throw new NotSupportedException(
                "Lit native GLB hierarchy surface-derived normals require posed triangle direction evidence.");
        }
    }

    /// <summary>Bounds one rigid vertex using actual prepared normal/tangent storage without constructing a vertex buffer.</summary>
    internal static double Enclose(SceneHierarchyNodeError hierarchy, ScenePrimitive primitive, int vertex,
        SceneHierarchyOutputTransform output, CancellationToken token)
    {
        var normal = primitive.Vertices[vertex].Normal;
        var tangent = primitive.Tangents?.Values[vertex];
        RequireAuthored(normal, tangent);
        return Maximum(SceneDirectionTransportCertificate.Enclose(hierarchy, normal, tangent, output,
            ModelGltfDirectionStorage.Normal(normal),
            tangent is { } value ? ModelGltfDirectionStorage.Tangent(value) : null,
            cancellationToken: token));
    }

    /// <summary>
    ///     Bounds one skin vertex after blending its complete palette, retaining source direction rounding before output
    ///     conversion.
    /// </summary>
    internal static double Enclose(SceneSkinLinearMapEvidence map, ScenePrimitive primitive, int vertex,
        SceneHierarchyOutputTransform output, CancellationToken token)
    {
        var normal = primitive.Vertices[vertex].Normal;
        var tangent = primitive.Tangents?.Values[vertex];
        RequireAuthored(normal, tangent);
        return Maximum(SceneDirectionTransportCertificate.Enclose(map, normal, tangent, output,
            ModelGltfDirectionStorage.Normal(normal),
            tangent is { } value ? ModelGltfDirectionStorage.Tangent(value) : null,
            cancellationToken: token));
    }

    /// <summary>Retains the worst independently bounded normal, tangent or bitangent direction.</summary>
    private static double Maximum(SceneDirectionTransportError result)
    {
        return Math.Max(result.Normal.MaximumErrorDegrees,
            Math.Max(result.Tangent?.MaximumErrorDegrees ?? 0, result.Bitangent?.MaximumErrorDegrees ?? 0));
    }

    /// <summary>Refuses absent authored directions instead of attaching a false angular bound to reconstructed storage.</summary>
    private static void RequireAuthored(Vector3 normal, Vector4? tangent)
    {
        if (normal == Vector3.Zero || (tangent is { } value && new Vector3(value.X, value.Y, value.Z) == Vector3.Zero))
        {
            throw new NotSupportedException(
                "Lit native GLB hierarchy has a missing authored direction; reconstruction has no source angular reference.");
        }
    }
}
