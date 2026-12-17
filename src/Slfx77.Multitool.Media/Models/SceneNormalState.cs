using System.Numerics;
using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.Media.Models;

/// <summary>One private publication bank; every field becomes visible together after successful evaluation.</summary>
internal sealed class SceneNormalState
{
    /// <summary>Allocates original-order normal arrays and one value diagnostic per selected draw.</summary>
    /// <param name="pose">The exact pose whose selected instance topology is retained.</param>
    /// <param name="hasTangents">Whether at least one selected primitive has authored tangent data.</param>
    /// <param name="cancellationToken">Cancellation observed between bounded allocations.</param>
    internal SceneNormalState(ScenePoseWorkspace pose, bool hasTangents, CancellationToken cancellationToken)
    {
        Normals = new Vector3[pose.Instances.Count][];
        Tangents = hasTangents ? new Vector3[pose.Instances.Count][] : [];
        Bitangents = hasTangents ? new Vector3[pose.Instances.Count][] : [];
        Diagnostics = new SceneNormalDiagnostic[pose.Instances.Count];
        for (var index = 0; index < Normals.Length; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var instance = pose.Instances[index];
            var primitive = pose.Document.Meshes[instance.MeshIndex].Primitives[instance.PrimitiveIndex];
            Normals[index] = new Vector3[primitive.Vertices.Count];
            if (hasTangents)
            {
                Tangents[index] = primitive.Tangents is null ? [] : new Vector3[primitive.Vertices.Count];
                Bitangents[index] = primitive.Tangents is null ? [] : new Vector3[primitive.Vertices.Count];
            }
        }
    }

    /// <summary>Original-order normal outputs for every selected instance.</summary>
    internal Vector3[][] Normals { get; }

    /// <summary>Raw forward-transformed authored tangents; empty outer storage when the complete domain has none.</summary>
    internal Vector3[][] Tangents { get; }

    /// <summary>Raw forward-transformed authored bitangents with the same optional storage and pose lifetime.</summary>
    internal Vector3[][] Bitangents { get; }

    /// <summary>Value diagnostics whose indices match the normal outputs.</summary>
    internal SceneNormalDiagnostic[] Diagnostics { get; }

    /// <summary>The successful normal publication ordinal.</summary>
    internal long Version { get; set; }

    /// <summary>The exact successful pose version sampled into this bank.</summary>
    internal long PoseVersion { get; set; }

    /// <summary>The exact borrowed presentation used for joint palettes, or null for ordinary pose evaluation.</summary>
    internal ScenePresentationWorkspace? Presentation { get; set; }

    /// <summary>The successful camera presentation sampled into this bank; zero for ordinary pose evaluation.</summary>
    internal long PresentationVersion { get; set; }

    /// <summary>The original sampled clip, or null for rest or an explicit layered pose.</summary>
    internal int? ClipIndex { get; set; }

    /// <summary>Whether this result was evaluated from an explicit animation blend.</summary>
    internal bool IsLayeredPose { get; set; }

    /// <summary>The unchanged absolute pose sample time.</summary>
    internal float SampleTimeSeconds { get; set; }

    /// <summary>The source clip's authored duration, without a new loop or clamp policy.</summary>
    internal float? AuthoredDurationSeconds { get; set; }
}
