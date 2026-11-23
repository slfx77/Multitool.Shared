using System.Buffers.Binary;
using System.Globalization;
using System.Numerics;
using System.Text.Json.Nodes;
using SharpGLTF.Memory;
using SharpGLTF.Schema2;
using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Writes exact skin palettes and vertex influences into the existing indexed graph.</summary>
internal static class SceneGltfSkinBuilder
{
    /// <summary>Seeds exact skin indices before constructing meshes without invoking the stricter skin-node setter.</summary>
    /// <param name="document">The validated source hierarchy and ordered skin palettes.</param>
    /// <param name="cancellationToken">Cancellation observed for every palette and joint.</param>
    /// <returns>Internal schema metadata whose inverse binds are filled before final graph validation.</returns>
    internal static JsonArray CreatePaletteMetadata(ModelDocument document, CancellationToken cancellationToken)
    {
        var result = new JsonArray();
        foreach (var skin in document.Skins)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var joints = new JsonArray();
            foreach (var joint in skin.JointNodeIndices)
            {
                cancellationToken.ThrowIfCancellationRequested();
                joints.Add((JsonNode)joint);
            }

            var item = new JsonObject { ["name"] = skin.Name, ["joints"] = joints };
            if (skin.SkeletonRootNodeIndex is { } skeleton)
            {
                item["skeleton"] = skeleton;
            }

            if (skin.ExtrasJson is not null)
            {
                item["extras"] = JsonNode.Parse(skin.ExtrasJson);
            }

            result.Add((JsonNode)item);
        }

        return result;
    }

    /// <summary>Preserves authored inverse binds and attaches skins by exact node index.</summary>
    /// <param name="model">The graph with all nodes already created in source order.</param>
    /// <param name="document">The validated immutable source.</param>
    /// <param name="cancellationToken">Cancellation observed during palette and instance traversal.</param>
    internal static void AddSkins(ModelRoot model, ModelDocument document, CancellationToken cancellationToken)
    {
        for (var skinIndex = 0; skinIndex < document.Skins.Count; skinIndex++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var source = document.Skins[skinIndex];
            var skin = model.LogicalSkins[skinIndex];
            var joints = new (Node, Matrix4x4)[source.JointNodeIndices.Count];
            for (var index = 0; index < joints.Length; index++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                joints[index] = (model.LogicalNodes[source.JointNodeIndices[index]], source.InverseBindMatrices[index]);
            }

            skin.BindJoints(joints);
            skin.Skeleton = source.SkeletonRootNodeIndex is { } root ? model.LogicalNodes[root] : null;
            if (source.ExtrasJson is not null)
            {
                skin.Extras = JsonNode.Parse(source.ExtrasJson);
            }
        }
    }

    /// <summary>Writes all authored influences in four-slot sets, padding only absent trailing slots with zero weight.</summary>
    /// <param name="model">The owning output graph.</param>
    /// <param name="output">The exact target primitive.</param>
    /// <param name="primitive">The validated source primitive and optional influences.</param>
    /// <param name="cancellationToken">Cancellation observed throughout buffer generation.</param>
    /// <exception cref="NotSupportedException">A joint index exceeds glTF's unsigned-short attribute domain.</exception>
    internal static void AddInfluences(ModelRoot model, MeshPrimitive output, ScenePrimitive primitive,
        CancellationToken cancellationToken)
    {
        if (primitive.SkinInfluences is not { } source)
        {
            return;
        }

        var sets = (source.InfluencesPerVertex - 1) / 4 + 1;
        for (var set = 0; set < sets; set++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var jointBytes = new byte[checked(primitive.Vertices.Count * 8)];
            var weightBytes = new byte[checked(primitive.Vertices.Count * 16)];
            for (var vertex = 0; vertex < primitive.Vertices.Count; vertex++)
            {
                if ((vertex & 1023) == 0)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                }

                for (var slot = 0; slot < 4; slot++)
                {
                    var influence = set * 4 + slot;
                    if (influence >= source.InfluencesPerVertex)
                    {
                        continue;
                    }

                    var offset = vertex * source.InfluencesPerVertex + influence;
                    var joint = source.JointIndices[offset];
                    if (joint > ushort.MaxValue)
                    {
                        throw new NotSupportedException(
                            "glTF skin joint attributes cannot address indices above 65535.");
                    }

                    BinaryPrimitives.WriteUInt16LittleEndian(jointBytes.AsSpan(vertex * 8 + slot * 2), (ushort)joint);
                    BinaryPrimitives.WriteSingleLittleEndian(weightBytes.AsSpan(vertex * 16 + slot * 4),
                        source.Weights[offset]);
                }
            }

            var suffix = set.ToString(CultureInfo.InvariantCulture);
            output.SetVertexAccessor("JOINTS_" + suffix,
                Attribute(model, jointBytes, primitive.Vertices.Count, EncodingType.UNSIGNED_SHORT));
            output.SetVertexAccessor("WEIGHTS_" + suffix,
                Attribute(model, weightBytes, primitive.Vertices.Count, EncodingType.FLOAT));
        }
    }

    /// <summary>Creates a nonnormalized four-component attribute over an owned encoded buffer.</summary>
    /// <param name="model">The owning graph.</param>
    /// <param name="bytes">The complete little-endian component buffer.</param>
    /// <param name="count">The exact vertex count.</param>
    /// <param name="encoding">Unsigned-short indices or floating-point weights.</param>
    /// <returns>The exact new accessor without reordering or normalization.</returns>
    private static Accessor Attribute(ModelRoot model, byte[] bytes, int count, EncodingType encoding)
    {
        var view = model.UseBufferView(bytes, target: BufferMode.ARRAY_BUFFER);
        var accessor = model.CreateAccessor();
        accessor.SetVertexData(view, 0, count, new AttributeFormat(DimensionType.VEC4, encoding, false));
        return accessor;
    }
}
