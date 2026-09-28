using System.Buffers.Binary;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Media.Images;
using Slfx77.Multitool.Media.Models.Import;
using Xunit;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>Checks borrowed GLB input ranges, independently owned results and source-sized allocation growth.</summary>
public sealed class SceneGlbInputMemoryTests
{
    /// <summary>A sliced GLB ignores unrelated prefix/suffix bytes and neither parsing nor stream disposal modifies them.</summary>
    [Fact]
    public void ReadsExactArraySliceWithoutModifyingBackingStorage()
    {
        var encoded = GlbImportFixture.Encode(GlbImportFixture.Scene());
        var backing = new byte[encoded.Length + 47];
        backing.AsSpan().Fill(0xcd);
        encoded.CopyTo(backing, 19);
        var expected = (byte[])backing.Clone();
        var document = SceneGlbImporter.Read(backing.AsMemory(19, encoded.Length), "slice",
            cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal(expected, backing);
        Assert.Equal(1, document.DefaultSceneIndex);
        Assert.Equal(Vector3.UnitX, document.Meshes[0].Primitives[0].Vertices[1].Position);
        backing.AsSpan().Clear();
        Assert.Equal(Vector3.UnitX, document.Meshes[0].Primitives[0].Vertices[1].Position);
    }

    /// <summary>Non-array memory may be released after import; geometry, images, animation and metadata remain usable.</summary>
    [Fact]
    public void ReturnedSceneOutlivesNonArrayMemoryOwner()
    {
        var original = GlbImportFixture.Scene();
        var png = PngExporter.WritePngToMemory(1, 1, [17, 89, 241, 255]);
        var source = new ModelDocument("fixture", "owned", original.Scenes, original.Nodes, original.Meshes,
            materials: [new SceneMaterial("image", Vector4.One, new SceneTextureBinding(0, 0))],
            images: [new SceneImage("pixel", png)],
            samplers: [new SceneSampler(SceneTextureWrap.Repeat, SceneTextureWrap.Repeat)],
            animations: [new SceneAnimation("move", [], transformTracks:
                [new SceneTransformTrack(0, SceneTransformProperty.Translation, [0, 2], [2, 0, 0, 6, 0, 0])])],
            defaultSceneIndex: 1);
        var encoded = GlbImportFixture.Encode(source);
        var backing = new byte[encoded.Length + 29];
        encoded.CopyTo(backing, 13);
        using var owner = new GlbImportTestMemory(backing);
        ReadOnlyMemory<byte> memory = owner.Memory.Slice(13, encoded.Length);
        Assert.False(MemoryMarshal.TryGetArray(memory, out _));
        var document = SceneGlbImporter.Read(memory, "owned", cancellationToken: TestContext.Current.CancellationToken);
        Assert.False(owner.IsDisposed);
        ((IDisposable)owner).Dispose();

        Assert.Equal(png, Assert.Single(document.Images).CopyContent());
        Assert.Equal(Vector3.UnitX, document.Meshes[0].Primitives[0].Vertices[1].Position);
        using var metadata = JsonDocument.Parse(document.Nodes[0].ExtrasJson!);
        Assert.Equal(123, metadata.RootElement.GetProperty("glTFExtras").GetProperty("sourceId").GetInt32());
        var evaluator = new ScenePoseEvaluator(document, TestContext.Current.CancellationToken);
        var pose = evaluator.CreateWorkspace(1, TestContext.Current.CancellationToken);
        evaluator.EvaluateClip(pose, 0, 1, TestContext.Current.CancellationToken);
        Assert.Equal(new Vector3(4, 3, 0), Vector3.Transform(Vector3.Zero, pose.WorldMatrices.Span[0]));
        Assert.Equal(new Vector3(4.75f, 3, 0), pose.GetWorldPositions(0).Span[0]);
    }

    /// <summary>An unused BIN chunk incurs the parser's chunk storage but not a second whole-source clone.</summary>
    [Fact]
    public void LargeUnusedBinaryChunkDoesNotDuplicateWholeInput()
    {
        const int largeBytes = 8 * 1024 * 1024;
        var small = UnusedBinary(4);
        var large = UnusedBinary(largeBytes);
        var token = TestContext.Current.CancellationToken;
        _ = SceneGlbImporter.Read(small, "unused", cancellationToken: token);
        _ = SceneGlbImporter.Read(large, "unused", cancellationToken: token);
        var smallAllocated = MeasureImport(small, token);
        var largeAllocated = MeasureImport(large, token);
        var growth = largeAllocated - smallAllocated;
        TestContext.Current.TestOutputHelper!.WriteLine($"Unused BIN growth: {largeBytes - 4} source bytes, {growth} allocated bytes.");
        // Half a BIN plus 256 KiB allows parser/JSON bookkeeping changes while detecting another 8 MiB clone.
        Assert.InRange(growth, 0, (largeBytes - 4L) * 3 / 2 + 256 * 1024);
    }

    /// <summary>Measures only synchronous import allocations on the calling thread, excluding fixture construction.</summary>
    /// <param name="source">A warmed minimal GLB.</param>
    /// <param name="token">The current test's cancellation token.</param>
    /// <returns>Allocated bytes for one owned import.</returns>
    private static long MeasureImport(byte[] source, CancellationToken token)
    {
        var before = GC.GetAllocatedBytesForCurrentThread();
        var document = SceneGlbImporter.Read(source, "unused", cancellationToken: token);
        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        GC.KeepAlive(document);
        return allocated;
    }

    /// <summary>Builds a tiny independently authored scene with one unused standard BIN buffer.</summary>
    /// <param name="binaryLength">Positive four-byte-aligned BIN payload size.</param>
    /// <returns>A self-contained GLB with no geometry or image decode allocations.</returns>
    private static byte[] UnusedBinary(int binaryLength)
    {
        var json = Encoding.UTF8.GetBytes(FormattableString.Invariant(
            $"{{\"asset\":{{\"version\":\"2.0\"}},\"scene\":0,\"scenes\":[{{\"nodes\":[0]}}],\"nodes\":[{{\"name\":\"kept\"}}],\"buffers\":[{{\"byteLength\":{binaryLength}}}]}}"));
        var jsonLength = (json.Length + 3) & ~3;
        var result = new byte[28 + jsonLength + binaryLength];
        BinaryPrimitives.WriteUInt32LittleEndian(result, 0x46546c67);
        BinaryPrimitives.WriteUInt32LittleEndian(result.AsSpan(4), 2);
        BinaryPrimitives.WriteUInt32LittleEndian(result.AsSpan(8), (uint)result.Length);
        BinaryPrimitives.WriteUInt32LittleEndian(result.AsSpan(12), (uint)jsonLength);
        BinaryPrimitives.WriteUInt32LittleEndian(result.AsSpan(16), 0x4e4f534a);
        result.AsSpan(20, jsonLength).Fill(32);
        json.CopyTo(result, 20);
        BinaryPrimitives.WriteUInt32LittleEndian(result.AsSpan(20 + jsonLength), (uint)binaryLength);
        BinaryPrimitives.WriteUInt32LittleEndian(result.AsSpan(24 + jsonLength), 0x004e4942);
        return result;
    }
}
