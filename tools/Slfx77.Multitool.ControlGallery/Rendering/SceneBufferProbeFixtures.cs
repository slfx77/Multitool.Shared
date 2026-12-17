using System.Buffers.Binary;
using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.WinUI.Direct3D12.Scenes;

namespace Slfx77.Multitool.ControlGallery.Rendering;

/// <summary>Generates exact indexed inputs and an independent byte oracle for native buffer tests.</summary>
internal static class SceneBufferProbeFixtures
{
    /// <summary>Creates repeated placements, content-equal distinct primitives and a 65537-vertex primitive.</summary>
    /// <returns>An immutable scene with five source-indexed placements and three unique index identities.</returns>
    internal static ModelDocument Create()
    {
        var small = Vertices(257);
        var indices = Enumerable.Range(0, 258).Select(static index => (index % 3) switch { 0 => 0, 1 => 1, _ => 256 }).ToArray();
        return new ModelDocument("native-buffer-fixture", "same",
            [new SceneDefinition("same", [0, 1, 2])],
            [new SceneNode("same", Matrix4x4.Identity, meshIndex: 0),
             new SceneNode("same", Matrix4x4.CreateTranslation(10, -20, 30), meshIndex: 0),
             new SceneNode("same", Matrix4x4.CreateTranslation(-4, 8, 16), meshIndex: 1)],
            [new SceneMesh("same", [new ScenePrimitive("same", small, indices),
                 new ScenePrimitive("same", small, indices)]),
             new SceneMesh("same", [new ScenePrimitive("same", Vertices(65537), [0, 65536, 256, 65536, 1, 255])])]);
    }

    /// <summary>Creates an empty but valid scene whose zero-instance transactions still require final cancellation checks.</summary>
    /// <returns>An immutable document with one empty scene definition.</returns>
    internal static ModelDocument Empty() => new("native-buffer-fixture", "empty",
        [new SceneDefinition("empty", [])], [], []);

    /// <summary>Generates source attributes with fractional float colors, nontrivial UVs and exact chunk boundaries.</summary>
    /// <param name="count">Complete vertex count, including vertices not referenced by every triangle.</param>
    /// <returns>Owned source-order vertices.</returns>
    private static SceneVertex[] Vertices(int count) => Enumerable.Range(0, count).Select(static index =>
        new SceneVertex(new Vector3(index * 0.125f, index % 7 * 0.25f, -index * 0.0625f),
            Vector3.UnitZ, new Vector4(0.1234567f, 0.3456789f, (index % 17 + 1) / 19f, 0.7654321f),
            new Vector2(-0.375f + index * 0.03125f, 1.125f))).ToArray();

    /// <summary>Copies complete posed positions and adds the transaction-specific fixture displacement.</summary>
    /// <param name="pose">Already sampled immutable-source pose workspace.</param>
    /// <param name="instance">Exact source-indexed placement.</param>
    /// <param name="delta">Distinct A, B or C fixture displacement.</param>
    /// <returns>Owned positions used as input to the native packer.</returns>
    internal static Vector3[] Positions(ScenePoseWorkspace pose, int instance, float delta) =>
        pose.GetWorldPositions(instance).ToArray().Select(point => point + new Vector3(delta, -delta, delta * 2)).ToArray();

    /// <summary>Supplies explicit prepared normals, including a zero sentinel, without claiming normal evaluation.</summary>
    /// <param name="count">Exact vertex domain.</param>
    /// <returns>Owned float normals deliberately retaining their supplied components.</returns>
    internal static Vector3[] Normals(int count) => Enumerable.Range(0, count)
        .Select(static index => index % 257 == 0 ? Vector3.Zero : new Vector3(0.25f, -0.5f, 0.75f)).ToArray();

    /// <summary>Encodes original geometry, six identical UV0 map domains and zero tangent lanes without calling the native packer.</summary>
    /// <param name="pose">Exact immutable source and sampled position domain.</param>
    /// <param name="instance">Exact placement index.</param>
    /// <param name="delta">Expected fixture displacement for the selected transaction.</param>
    /// <returns>Independent expected bytes for the entire buffer, including chunk and high-index tails.</returns>
    internal static byte[] ExpectedVertices(ScenePoseWorkspace pose, int instance, float delta)
    {
        var identity = pose.Instances[instance];
        var vertices = pose.Document.Meshes[identity.MeshIndex].Primitives[identity.PrimitiveIndex].Vertices;
        var positions = Positions(pose, instance, delta);
        var normals = Normals(vertices.Count);
        var bytes = new byte[checked(vertices.Count * SceneGpuVertex.Stride)];
        // This fixture authors no tangents: the appended tangent/bitangent lanes remain zero.
        for (var index = 0; index < vertices.Count; index++)
        {
            var offset = checked(index * SceneGpuVertex.Stride);
            var p = positions[index]; var n = normals[index]; var c = vertices[index].Color; var uv = vertices[index].TexCoord;
            WriteFloat(bytes, offset, p.X); WriteFloat(bytes, offset + 4, p.Y); WriteFloat(bytes, offset + 8, p.Z);
            WriteFloat(bytes, offset + 12, n.X); WriteFloat(bytes, offset + 16, n.Y); WriteFloat(bytes, offset + 20, n.Z);
            WriteFloat(bytes, offset + 24, c.X); WriteFloat(bytes, offset + 28, c.Y);
            WriteFloat(bytes, offset + 32, c.Z); WriteFloat(bytes, offset + 36, c.W);
            WriteFloat(bytes, offset + 40, uv.X); WriteFloat(bytes, offset + 44, uv.Y);
            for (var coordinateOffset = 72; coordinateOffset < SceneGpuVertex.Stride; coordinateOffset += 8)
            {
                WriteFloat(bytes, offset + coordinateOffset, uv.X);
                WriteFloat(bytes, offset + coordinateOffset + 4, uv.Y);
            }
        }
        return bytes;
    }

    /// <summary>Writes one expected IEEE Float32 lane with an explicit byte order.</summary>
    /// <param name="bytes">Owned expected output.</param>
    /// <param name="offset">Exact ABI byte offset.</param>
    /// <param name="value">Unquantized expected component.</param>
    private static void WriteFloat(byte[] bytes, int offset, float value) =>
        BinaryPrimitives.WriteSingleLittleEndian(bytes.AsSpan(offset, 4), value);

    /// <summary>Encodes original uint32 triangle order independently of the native index writer.</summary>
    /// <param name="primitive">Exact source primitive identity.</param>
    /// <returns>Owned expected R32_UINT bytes.</returns>
    internal static byte[] ExpectedIndices(ScenePrimitive primitive)
    {
        var bytes = new byte[checked(primitive.Indices.Count * 4)];
        for (var index = 0; index < primitive.Indices.Count; index++)
            BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(index * 4, 4), checked((uint)primitive.Indices[index]));
        return bytes;
    }
}
