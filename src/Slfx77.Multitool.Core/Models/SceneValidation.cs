using System.Numerics;

namespace Slfx77.Multitool.Core.Models;

/// <summary>Validates exact indexed graph and buffer domains before a media writer allocates output.</summary>
public static class SceneValidation
{
    /// <summary>Rejects invalid references, topology, transforms, materials and morph timing.</summary>
    public static void Validate(SceneDocument document, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(document);
        cancellationToken.ThrowIfCancellationRequested();
        RequireIndex(document.DefaultSceneIndex, document.Scenes.Count, "default scene");
        ValidateHierarchy(document, cancellationToken);
        ValidateMaterials(document, cancellationToken);
        var targetCounts = new int[document.Meshes.Count];
        for (var meshIndex = 0; meshIndex < document.Meshes.Count; meshIndex++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var mesh = document.Meshes[meshIndex];
            if (mesh.Primitives.Count == 0) Fail($"Mesh {meshIndex} has no primitives.");
            targetCounts[meshIndex] = mesh.Primitives[0].MorphTargets.Count;
            foreach (var primitive in mesh.Primitives)
                ValidatePrimitive(primitive, document.Materials.Count, targetCounts[meshIndex], cancellationToken);
        }

        ValidateAnimations(document, targetCounts, cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();
    }

    /// <summary>Counts triangle instances reachable from any declared scene without double-counting shared roots.</summary>
    /// <remarks>The document must have passed <see cref="Validate"/> before this method is called.</remarks>
    public static int CountSceneTriangles(SceneDocument document, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(document);
        cancellationToken.ThrowIfCancellationRequested();
        var visited = new bool[document.Nodes.Count];
        var pending = new Stack<int>(document.Scenes.SelectMany(static scene => scene.RootNodeIndices));
        var perMesh = document.Meshes.Select(static mesh =>
            mesh.Primitives.Sum(static primitive => primitive.Indices.Count / 3)).ToArray();
        var count = 0;
        while (pending.TryPop(out var index))
        {
            cancellationToken.ThrowIfCancellationRequested();
            RequireIndex(index, document.Nodes.Count, "scene node");
            if (visited[index]) continue;
            visited[index] = true;
            var node = document.Nodes[index];
            if (node.MeshIndex is { } mesh)
            {
                RequireIndex(mesh, perMesh.Length, "node mesh");
                count = checked(count + perMesh[mesh]);
            }
            foreach (var child in node.Children) pending.Push(child);
        }
        return count;
    }

    /// <summary>Validates parent identity and rejects cycles iteratively, including unreachable components.</summary>
    private static void ValidateHierarchy(SceneDocument document, CancellationToken cancellationToken)
    {
        var parents = new int[document.Nodes.Count];
        foreach (var node in document.Nodes)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!IsFiniteAffine(node.LocalTransform)) Fail("Node transforms must be finite affine matrices.");
            if (node.MeshIndex is { } mesh) RequireIndex(mesh, document.Meshes.Count, "node mesh");
            foreach (var child in node.Children)
            {
                RequireIndex(child, parents.Length, "child node");
                if (++parents[child] != 1) Fail("A node has more than one parent or a repeated child reference.");
            }
        }

        foreach (var scene in document.Scenes)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var roots = new HashSet<int>();
            foreach (var root in scene.RootNodeIndices)
            {
                RequireIndex(root, parents.Length, "scene root");
                if (parents[root] != 0 || !roots.Add(root)) Fail("Scene roots must be distinct topological roots.");
            }
        }

        var ready = new Queue<int>();
        for (var index = 0; index < parents.Length; index++)
            if (parents[index] == 0) ready.Enqueue(index);
        var visited = 0;
        while (ready.TryDequeue(out var index))
        {
            cancellationToken.ThrowIfCancellationRequested();
            visited++;
            foreach (var child in document.Nodes[index].Children)
                if (--parents[child] == 0) ready.Enqueue(child);
        }
        if (visited != document.Nodes.Count) Fail("The scene graph contains a cycle.");
    }

    /// <summary>Validates encoded-image format, sampling values and material bindings.</summary>
    private static void ValidateMaterials(SceneDocument document, CancellationToken cancellationToken)
    {
        foreach (var image in document.Images)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!image.HasPngSignature()) Fail("This scene increment requires encoded PNG images.");
        }
        foreach (var sampler in document.Samplers)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!Enum.IsDefined(sampler.WrapU) || !Enum.IsDefined(sampler.WrapV) ||
                !Enum.IsDefined(sampler.MinFilter) || !Enum.IsDefined(sampler.MagFilter))
                Fail("Unknown texture sampling policy.");
        }
        foreach (var material in document.Materials)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!IsUnitColor(material.BaseColor) || !Enum.IsDefined(material.AlphaMode) ||
                !float.IsFinite(material.AlphaCutoff) || material.AlphaCutoff is < 0 or > 1)
                Fail("Materials require finite unit-range colors and valid portable alpha values.");
            if (material.Texture is not { } texture) continue;
            RequireIndex(texture.ImageIndex, document.Images.Count, "material image");
            RequireIndex(texture.SamplerIndex, document.Samplers.Count, "material sampler");
        }
    }

    /// <summary>Checks complete triangle indices and all parallel vertex and morph buffers without deduplication.</summary>
    private static void ValidatePrimitive(ScenePrimitive primitive, int materialCount, int targetCount,
        CancellationToken cancellationToken)
    {
        if (primitive.MaterialIndex is { } material) RequireIndex(material, materialCount, "primitive material");
        if (!Enum.IsDefined(primitive.ColorEncoding)) Fail("Unknown vertex color encoding.");
        if (primitive.Vertices.Count == 0 || primitive.Indices.Count == 0 || primitive.Indices.Count % 3 != 0)
            Fail("Triangle primitives require vertices and complete nonempty index triples.");
        if (primitive.MorphTargets.Count != targetCount)
            Fail("Every primitive in a mesh must carry the same target count and order.");
        for (var index = 0; index < primitive.Indices.Count; index++)
        {
            if ((index & 1023) == 0) cancellationToken.ThrowIfCancellationRequested();
            RequireIndex(primitive.Indices[index], primitive.Vertices.Count, "triangle vertex");
        }
        for (var index = 0; index < primitive.Vertices.Count; index++)
        {
            if ((index & 1023) == 0) cancellationToken.ThrowIfCancellationRequested();
            var vertex = primitive.Vertices[index];
            if (!IsFinite(vertex.Position) || !IsFinite(vertex.Normal) || !IsUnitColor(vertex.Color) ||
                !float.IsFinite(vertex.TexCoord.X) || !float.IsFinite(vertex.TexCoord.Y))
                Fail("Vertices must be finite, with unit-range portable colors.");
            // Native adapters normalize before this boundary. Permit single-precision roundoff,
            // but never invent a direction for a zero vector or silently rescale authored data.
            if (MathF.Abs(vertex.Normal.LengthSquared() - 1) > 0.0001f)
                Fail("Vertex normals must be unit length within 0.0001 squared-length tolerance.");
        }
        foreach (var target in primitive.MorphTargets)
        {
            if (target.PositionDeltas.Count != primitive.Vertices.Count)
                Fail("Morph deltas must match the exact primitive vertex domain.");
            for (var index = 0; index < target.PositionDeltas.Count; index++)
            {
                if ((index & 1023) == 0) cancellationToken.ThrowIfCancellationRequested();
                if (!IsFinite(target.PositionDeltas[index])) Fail("Morph deltas must be finite.");
            }
        }
    }

    /// <summary>Checks exact node targets, strict time order and complete key-major weight buffers.</summary>
    private static void ValidateAnimations(SceneDocument document, int[] targetCounts,
        CancellationToken cancellationToken)
    {
        foreach (var animation in document.Animations)
        {
            if (animation.MorphTracks.Count == 0) Fail("Animation clips require at least one channel.");
            var nodes = new HashSet<int>();
            foreach (var track in animation.MorphTracks)
            {
                cancellationToken.ThrowIfCancellationRequested();
                RequireIndex(track.NodeIndex, document.Nodes.Count, "animation node");
                if (!nodes.Add(track.NodeIndex)) Fail("A clip cannot repeat a node's morph channel.");
                if (document.Nodes[track.NodeIndex].MeshIndex is not { } mesh ||
                    track.TargetCount <= 0 || targetCounts[mesh] != track.TargetCount)
                    Fail("A morph channel must match the target node's exact mesh target domain.");
                if (!Enum.IsDefined(track.Interpolation)) Fail("Unsupported morph interpolation.");
                if (track.Times.Count == 0 || (long)track.Times.Count * track.TargetCount != track.Weights.Count)
                    Fail("Morph weights must contain one complete target vector per time.");
                for (var index = 0; index < track.Times.Count; index++)
                {
                    if ((index & 1023) == 0) cancellationToken.ThrowIfCancellationRequested();
                    var time = track.Times[index];
                    if (!float.IsFinite(time) || time < 0 || (index > 0 && time <= track.Times[index - 1]))
                        Fail("Morph times must be finite, nonnegative and strictly increasing.");
                }
                for (var index = 0; index < track.Weights.Count; index++)
                {
                    if ((index & 1023) == 0) cancellationToken.ThrowIfCancellationRequested();
                    if (!float.IsFinite(track.Weights[index])) Fail("Morph weights must be finite.");
                }
            }
        }
    }

    /// <summary>Checks a signed index without accepting negative values through unsigned conversion.</summary>
    private static void RequireIndex(int index, int count, string role)
    {
        if ((uint)index >= (uint)count) Fail($"Invalid {role} index {index} for {count} entries.");
    }

    /// <summary>Reports invalid normalized data without silently selecting a less strict exporter.</summary>
    private static void Fail(string message) => throw new InvalidDataException(message);

    /// <summary>Checks all vector components without normalization.</summary>
    private static bool IsFinite(Vector3 value) =>
        float.IsFinite(value.X) && float.IsFinite(value.Y) && float.IsFinite(value.Z);

    /// <summary>Checks finite standard glTF color factors without clamping native values.</summary>
    private static bool IsUnitColor(Vector4 value) =>
        value.X is >= 0 and <= 1 && value.Y is >= 0 and <= 1 &&
        value.Z is >= 0 and <= 1 && value.W is >= 0 and <= 1;

    /// <summary>Checks the full authored affine matrix; shear and singular scales are retained.</summary>
    private static bool IsFiniteAffine(Matrix4x4 matrix) =>
        IsFinite(new Vector3(matrix.M11, matrix.M12, matrix.M13)) &&
        IsFinite(new Vector3(matrix.M21, matrix.M22, matrix.M23)) &&
        IsFinite(new Vector3(matrix.M31, matrix.M32, matrix.M33)) &&
        IsFinite(new Vector3(matrix.M41, matrix.M42, matrix.M43)) &&
        matrix.M14 == 0 && matrix.M24 == 0 && matrix.M34 == 0 && matrix.M44 == 1;
}
