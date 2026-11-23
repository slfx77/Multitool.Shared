using System.Numerics;
using System.Text;
using System.Text.Json.Nodes;
using SharpGLTF.Schema2;
using Slfx77.Multitool.Media.Models;
using Xunit;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>Checks the actual GLB boundary against hierarchy, deformation, metadata and ownership regressions.</summary>
public sealed class GltfExporterTests
{
    /// <summary>Round-trips an independently assembled skinned and morphed fixture through the shared writer.</summary>
    [Fact]
    public void EncodingPreservesHierarchySkinMorphAnimationAndNativeExtras()
    {
        var document = CreateDocument();
        var encoded = GltfExporter.Encode(document, TestContext.Current.CancellationToken);
        var restored = ModelRoot.ParseGLB(encoded);
        var json = JsonNode.Parse(restored.GetJsonPreview())!;
        Assert.Equal("root", json["nodes"]![0]!["name"]!.GetValue<string>());
        Assert.Equal(2, json["nodes"]![0]!["children"]!.AsArray().Count);
        Assert.Single(restored.LogicalSkins);
        Assert.Equal(1, json["skins"]![0]!["joints"]![0]!.GetValue<int>());
        Assert.Equal(0, json["nodes"]![2]!["skin"]!.GetValue<int>());
        Assert.Single(json["meshes"]![0]!["primitives"]![0]!["targets"]!.AsArray());
        Assert.Equal(2, json["animations"]![0]!["channels"]!.AsArray().Count);
        Assert.Equal("weights", json["animations"]![0]!["channels"]![1]!["target"]!["path"]!.GetValue<string>());
        Assert.Equal("source-animation", json["animations"]![0]!["extras"]!["nativeTrack"]!.GetValue<string>());
        Assert.Equal("add", json["materials"]![0]!["extras"]!["nativeBlend"]!.GetValue<string>());
        Assert.NotNull(json["materials"]![0]!["extensions"]!["KHR_materials_unlit"]);
        Assert.Equal(77, json["extras"]!["sourceMetadata"]!["nativeId"]!.GetValue<int>());
        Assert.Equal(new Vector3(1, 0, 0), restored.LogicalNodes[1].LocalTransform.Translation);
        Assert.Equal("fixture", document.SourceFormat);
        Assert.Equal(GltfExportIntent.Viewer, document.Intent);
    }

    /// <summary>Leaves a caller-owned output open and closes a transferred output after serialization.</summary>
    [Fact]
    public void WritingHonorsStreamOwnership()
    {
        var document = CreateDocument();
        using var retained = new MemoryStream();
        GltfExporter.Write(document, retained, true, TestContext.Current.CancellationToken);
        Assert.True(retained.CanWrite);
        Assert.NotEmpty(retained.ToArray());
        var transferred = new MemoryStream();
        GltfExporter.Write(document, transferred, false, TestContext.Current.CancellationToken);
        Assert.False(transferred.CanWrite);
    }

    /// <summary>Observes cancellation during encoding while preserving the explicitly retained stream.</summary>
    [Fact]
    public void CancellationDuringSerializationDoesNotReturnSuccessfulOutput()
    {
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        using var stream = new CancelOnFirstWriteStream(cancellation);
        Assert.Throws<OperationCanceledException>(() =>
            GltfExporter.Write(CreateDocument(), stream, true, cancellation.Token));
        Assert.True(stream.CanWrite);
        Assert.True(stream.Length > 0);
    }

    /// <summary>Protects an existing file until successful explicit replacement and cleans temporary files.</summary>
    [Fact]
    public void SavingRequiresExplicitReplacementAndKeepsCancelledDestination()
    {
        var directory = Path.Combine(Path.GetTempPath(), "multitool-gltf-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            var path = Path.Combine(directory, "model.glb");
            File.WriteAllBytes(path, [1, 2, 3]);
            Assert.Throws<IOException>(() => GltfExporter.Save(CreateDocument(), directory, "model",
                cancellationToken: TestContext.Current.CancellationToken));
            Assert.Equal(new byte[] { 1, 2, 3 }, File.ReadAllBytes(path));
            using var cancellation = new CancellationTokenSource();
            cancellation.Cancel();
            Assert.Throws<OperationCanceledException>(() =>
                GltfExporter.Save(CreateDocument(), directory, "model", true, cancellation.Token));
            Assert.Equal(new byte[] { 1, 2, 3 }, File.ReadAllBytes(path));
            Assert.Equal(path,
                GltfExporter.Save(CreateDocument(), directory, "model", true, TestContext.Current.CancellationToken));
            Assert.Single(ModelRoot.Load(path).LogicalSkins);
            Assert.Single(Directory.GetFiles(directory));
        }
        finally
        {
            RemoveOwnedFixture(directory);
        }
    }

    /// <summary>Encoded GLB data uses the same replacement protection and atomic cleanup without changing payload bytes.</summary>
    [Fact]
    public void EncodedPublicationIsExactAndRequiresReplacementPermission()
    {
        var directory = Path.Combine(Path.GetTempPath(), "multitool-gltf-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            var encoded = GltfExporter.Encode(CreateDocument(), TestContext.Current.CancellationToken);
            var output = GltfExporter.SaveEncoded(encoded, directory, "model",
                cancellationToken: TestContext.Current.CancellationToken);
            Assert.Equal(encoded, File.ReadAllBytes(output));
            byte[] original = [1, 2, 3];
            File.WriteAllBytes(output, original);
            Assert.Throws<IOException>(() => GltfExporter.SaveEncoded(encoded, directory, "model",
                cancellationToken: TestContext.Current.CancellationToken));
            Assert.Equal(original, File.ReadAllBytes(output));
            using var cancellation = new CancellationTokenSource();
            cancellation.Cancel();
            Assert.Throws<OperationCanceledException>(() =>
                GltfExporter.SaveEncoded(encoded, directory, "model", true, cancellation.Token));
            Assert.Equal(original, File.ReadAllBytes(output));
            GltfExporter.SaveEncoded(encoded, directory, "model", true, TestContext.Current.CancellationToken);
            Assert.Equal(encoded, File.ReadAllBytes(output));
            Assert.Single(Directory.GetFiles(directory));
        }
        finally
        {
            RemoveOwnedFixture(directory);
        }
    }

    /// <summary>Encoded bytes cannot bypass the document exporter's portable output-name rules.</summary>
    [Theory]
    [InlineData("../escape")]
    [InlineData("nested\\escape")]
    [InlineData("NUL")]
    [InlineData("invalid:name")]
    public void EncodedPublicationRejectsNonportableOutputNames(string stem)
    {
        var encoded = GltfExporter.Encode(CreateDocument(), TestContext.Current.CancellationToken);
        Assert.Throws<ArgumentException>(() => GltfExporter.SaveEncoded(encoded, Path.GetTempPath(), stem,
            cancellationToken: TestContext.Current.CancellationToken));
    }

    /// <summary>Deletes only the verified, unique fixture directory under this test suite's owned root.</summary>
    private static void RemoveOwnedFixture(string directory)
    {
        var ownedRoot = Path.GetFullPath(Path.Combine(Path.GetTempPath(), "multitool-gltf-tests")) +
                        Path.DirectorySeparatorChar;
        if (!Path.GetFullPath(directory).StartsWith(ownedRoot, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("Fixture escaped its owned temporary root.");
        }

        Directory.Delete(directory, true);
    }

    /// <summary>Rejects output names that could escape the chosen directory or change meaning across platforms.</summary>
    [Theory]
    [InlineData("../escape")]
    [InlineData("nested\\escape")]
    [InlineData("NUL")]
    [InlineData("invalid:name")]
    public void SavingRejectsNonportableOutputNames(string stem)
    {
        Assert.Throws<ArgumentException>(() => GltfExporter.Save(CreateDocument(), Path.GetTempPath(), stem,
            cancellationToken: TestContext.Current.CancellationToken));
    }

    /// <summary>Builds an independent glTF 2.0 binary fixture so assertions do not mirror the writer's implementation.</summary>
    private static GltfDocument CreateDocument()
    {
        using var payload = new MemoryStream();
        using (var writer = new BinaryWriter(payload, Encoding.UTF8, true))
        {
            foreach (var value in new float[] { 0, 0, 0, 1, 0, 0, 0, 1, 0 })
            {
                writer.Write(value);
            }

            foreach (var value in new float[] { 0, 0, 1, 0, 0, 1, 0, 0, 1 })
            {
                writer.Write(value);
            }

            for (var index = 0; index < 12; index++)
            {
                writer.Write((ushort)0);
            }

            for (var index = 0; index < 3; index++)
            {
                foreach (var value in new float[] { 1, 0, 0, 0 })
                {
                    writer.Write(value);
                }
            }

            writer.Write((ushort)0);
            writer.Write((ushort)1);
            writer.Write((ushort)2);
            writer.Write((ushort)0);
            foreach (var value in new float[] { 0, 0, 1, 0, 0, 1, 0, 0, 1 })
            {
                writer.Write(value);
            }

            for (var index = 0; index < 16; index++)
            {
                writer.Write(index % 5 == 0 ? 1f : 0f);
            }

            writer.Write(0f);
            writer.Write(1f);
            foreach (var value in new float[] { 1, 0, 0, 2, 0, 0 })
            {
                writer.Write(value);
            }

            writer.Write(0f);
            writer.Write(1f);
        }

        const string fixtureJson = """
                                   {
                                     "asset":{"version":"2.0"},"extensionsUsed":["KHR_materials_unlit"],
                                     "extras":{"sourceMetadata":{"nativeId":77}},
                                     "scene":0,"scenes":[{"nodes":[0]}],
                                     "nodes":[{"name":"root","children":[1,2]},{"name":"joint","translation":[1,0,0]},
                                              {"name":"mesh","mesh":0,"skin":0}],
                                     "skins":[{"joints":[1],"inverseBindMatrices":6}],
                                     "materials":[{"name":"native","extensions":{"KHR_materials_unlit":{}},"extras":{"nativeBlend":"add"}}],
                                     "meshes":[{"weights":[0],"primitives":[{"attributes":{"POSITION":0,"NORMAL":1,"JOINTS_0":2,"WEIGHTS_0":3},
                                                 "indices":4,"material":0,"targets":[{"POSITION":5}]}]}],
                                     "animations":[{"name":"move","extras":{"nativeTrack":"source-animation"},
                                       "samplers":[{"input":7,"output":8},{"input":7,"output":9}],
                                       "channels":[{"sampler":0,"target":{"node":1,"path":"translation"}},
                                                   {"sampler":1,"target":{"node":2,"path":"weights"}}]}],
                                     "buffers":[{"byteLength":292}],
                                     "bufferViews":[{"buffer":0,"byteOffset":0,"byteLength":36},{"buffer":0,"byteOffset":36,"byteLength":36},
                                       {"buffer":0,"byteOffset":72,"byteLength":24},{"buffer":0,"byteOffset":96,"byteLength":48},
                                       {"buffer":0,"byteOffset":144,"byteLength":6},{"buffer":0,"byteOffset":152,"byteLength":36},
                                       {"buffer":0,"byteOffset":188,"byteLength":64},{"buffer":0,"byteOffset":252,"byteLength":8},
                                       {"buffer":0,"byteOffset":260,"byteLength":24},{"buffer":0,"byteOffset":284,"byteLength":8}],
                                     "accessors":[
                                       {"bufferView":0,"componentType":5126,"count":3,"type":"VEC3","min":[0,0,0],"max":[1,1,0]},
                                       {"bufferView":1,"componentType":5126,"count":3,"type":"VEC3"},
                                       {"bufferView":2,"componentType":5123,"count":3,"type":"VEC4"},
                                       {"bufferView":3,"componentType":5126,"count":3,"type":"VEC4"},
                                       {"bufferView":4,"componentType":5123,"count":3,"type":"SCALAR"},
                                       {"bufferView":5,"componentType":5126,"count":3,"type":"VEC3","min":[0,0,1],"max":[0,0,1]},
                                       {"bufferView":6,"componentType":5126,"count":1,"type":"MAT4"},
                                       {"bufferView":7,"componentType":5126,"count":2,"type":"SCALAR","min":[0],"max":[1]},
                                       {"bufferView":8,"componentType":5126,"count":2,"type":"VEC3"},
                                       {"bufferView":9,"componentType":5126,"count":2,"type":"SCALAR"}]
                                   }
                                   """;
        var json = Encoding.UTF8.GetBytes(fixtureJson);
        var jsonLength = (json.Length + 3) & ~3;
        using var binary = new MemoryStream();
        using (var writer = new BinaryWriter(binary, Encoding.UTF8, true))
        {
            writer.Write(0x46546C67);
            writer.Write(2);
            writer.Write(12 + 8 + jsonLength + 8 + (int)payload.Length);
            writer.Write(jsonLength);
            writer.Write(0x4E4F534A);
            writer.Write(json);
            for (var index = json.Length; index < jsonLength; index++)
            {
                writer.Write((byte)' ');
            }

            writer.Write((int)payload.Length);
            writer.Write(0x004E4942);
            writer.Write(payload.ToArray());
        }

        return new GltfDocument(ModelRoot.ParseGLB(binary.ToArray()), "fixture", "deforming triangle",
            GltfExportIntent.Viewer);
    }

    /// <summary>Cancels immediately after the serializer's first physical write.</summary>
    private sealed class CancelOnFirstWriteStream(CancellationTokenSource cancellation) : MemoryStream
    {
        /// <summary>Writes the first block and then signals cancellation for the next operation.</summary>
        public override void Write(byte[] buffer, int offset, int count)
        {
            base.Write(buffer, offset, count);
            cancellation.Cancel();
        }

        /// <summary>Writes a span and then signals cancellation for the next operation.</summary>
        public override void Write(ReadOnlySpan<byte> buffer)
        {
            base.Write(buffer);
            cancellation.Cancel();
        }
    }
}
