// SPDX-License-Identifier: 0BSD

using System.Buffers.Binary;
using System.Numerics;
using System.Text.Json;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Core.Models.Inspection.Dump;
using Slfx77.Multitool.Media.Blender.Package;
using Xunit;

namespace Slfx77.Multitool.Media.Blender.Tests;

/// <summary>Specifies independently encoded source data that native Blender geometry cannot completely represent.</summary>
public sealed class BlendSourceCarrierTests
{
    /// <summary>The original package, not a filtered native mesh, supplies ordered faces and distinct per-domain values.</summary>
    [Fact]
    public async Task OriginalPackageRetainsNonrepresentableFacesAndOrderedAttributes()
    {
        using var tree = new BlendTestTree();
        using var package = await BlendTestPackage.WriteAsync(tree, Document());
        var primitive = package.Root.GetProperty("meshes")[0].GetProperty("primitives")[0];
        var faces = primitive.GetProperty("faces");
        Assert.Equal([3, 4], package.Ints(faces.GetProperty("sizes").GetProperty("path").GetString()!));
        Assert.Equal([0, 1, 2, 0, 1, 1, 2], package.Ints(faces.GetProperty("corners").GetProperty("path").GetString()!));
        var attributes = primitive.GetProperty("attributes");
        Assert.Equal("Face", attributes[0].GetProperty("domain").GetString());
        Assert.Equal([11, 29], package.Ints(attributes[0].GetProperty("stream").GetProperty("path").GetString()!));
        Assert.Equal("FaceCorner", attributes[1].GetProperty("domain").GetString());
        Assert.Equal([101, 102, 103, 104, 105, 106, 107],
            package.Ints(attributes[1].GetProperty("stream").GetProperty("path").GetString()!));
        Assert.Equal("shadowkey-fixture/source.sur#ordered", package.Root.GetProperty("sourceIdentity").GetString());
    }

    /// <summary>Unused surfaces and unbound images retain their original indices and bytes without assigning new triangles.</summary>
    [Fact]
    public async Task UnusedSurfaceMappingsAndUnboundImageBytesRemainOriginal()
    {
        using var tree = new BlendTestTree();
        using var package = await BlendTestPackage.WriteAsync(tree, Document());
        var root = package.Root;
        var materials = root.GetProperty("materials");
        Assert.Equal(2, materials.GetArrayLength());
        Assert.Equal(1, materials[1].GetProperty("texture").GetProperty("image").GetInt32());
        Assert.Equal(7, materials[1].GetProperty("extras").GetProperty("surOrdinal").GetInt32());
        Assert.Equal(0, root.GetProperty("meshes")[0].GetProperty("primitives")[0].GetProperty("material").GetInt32());
        var images = root.GetProperty("images");
        Assert.Equal(3, images.GetArrayLength());
        for (var index = 0; index < images.GetArrayLength(); index++)
        {
            Assert.Equal(ImageBytes(index), package.Read(images[index].GetProperty("path").GetString()!));
        }
    }

    /// <summary>Selected PNG pixels do not replace the unused image's original bytes or its separately produced payload.</summary>
    [Fact]
    public async Task OriginalStandardAndDerivedPayloadsHaveIndependentSourceRoles()
    {
        using var tree = new BlendTestTree();
        var document = Document();
        using var original = new MemoryStream();
        ModelDocumentJsonWriter.Write(original, document, TestContext.Current.CancellationToken);
        using var package = await BlendTestPackage.WriteAsync(tree, document);
        Assert.Equal(1, package.Root.GetProperty("sourceSnapshotSchemaVersion").GetInt32());
        var snapshot = package.Read(package.Root.GetProperty("sourceSnapshotPath").GetString()!);
        Assert.Equal(original.ToArray(), snapshot);
        using var json = JsonDocument.Parse(snapshot);
        AssertSourceLiterals(json.RootElement.GetProperty("document"));
    }

    /// <summary>
    ///     The snapshot retains the typed palette, so the plan reports it as carrier Metadata at its exact index and never
    ///     as the interchange omission a writer without a source carrier reports.
    /// </summary>
    [Fact]
    public async Task RetainedPaletteIsCarrierMetadataNotDropped()
    {
        using var tree = new BlendTestTree();
        var plan = await BlendTestWriter.PlanAsync(tree, Document());
        var row = Assert.Single(plan.Fidelity.Rows, candidate => candidate.Target.Kind == SceneElementKind.Palette);
        Assert.Equal(new SceneElementRef(SceneElementKind.Palette, 0), row.Target);
        Assert.Equal("source/palette", row.FeatureId);
        Assert.Equal(ModelFidelityOutcome.Metadata, row.Outcome);
        Assert.Equal(BlendReasonCodes.PaletteSourceCarrier, row.ReasonCode);
        Assert.DoesNotContain(plan.Fidelity.Rows, candidate => candidate.ReasonCode == "source.palette-provenance-omitted");
        Assert.DoesNotContain(plan.Fidelity.Rows, candidate => candidate.Outcome == ModelFidelityOutcome.Dropped &&
                                                               candidate.Target.Kind == SceneElementKind.Palette);
    }

    /// <summary>Original slots remain independent of native emitted-lane selection and repeated zero-weight slots.</summary>
    [Fact]
    public async Task SnapshotRetainsEveryOriginalSkinSlot()
    {
        using var tree = new BlendTestTree();
        using var package = await BlendTestPackage.WriteAsync(tree, BlendTestScenes.Rich());
        using var snapshot = JsonDocument.Parse(package.Read("source/model-document.json"));
        var lanes = snapshot.RootElement.GetProperty("document").GetProperty("meshes")[2]
            .GetProperty("primitives")[0].GetProperty("skinInfluences");
        Assert.Equal(6, lanes.GetProperty("influencesPerVertex").GetInt32());
        Assert.Equal(Enumerable.Repeat(0, 24), lanes.GetProperty("jointIndices").EnumerateArray().Select(value => value.GetInt32()));
        Assert.Equal(Enumerable.Range(0, 24).Select(index => index % 6 == 0 ? 1f : 0f),
            lanes.GetProperty("weights").EnumerateArray().Select(value => value.GetSingle()));
    }

    /// <summary>Each small member fits by itself; combined writes must fail before exceeding the shared allowance.</summary>
    [Fact]
    public void AggregateBudgetSpansMembersWithoutClosingBorrowedDestinations()
    {
        var budget = new BlenderPackageSourceSnapshot.Budget(["first", "second"], CancellationToken.None, 5);
        using var first = new MemoryStream();
        using var second = new MemoryStream();
        using (var bounded = budget.Borrow(first, CancellationToken.None)) bounded.Write([1, 2, 3]);
        using (var bounded = budget.Borrow(second, CancellationToken.None))
        {
            Assert.Throws<NotSupportedException>(() => bounded.Write(new byte[] { 4, 5, 6 }));
        }
        Assert.True(first.CanWrite && second.CanWrite);
        Assert.Equal(new byte[] { 1, 2, 3 }, first.ToArray());
        Assert.Equal(0, second.Length);
    }

    /// <summary>Source serialization propagates cancellation and byte refusal without closing the caller's destination.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SnapshotFailurePreservesBorrowedStreamOwnership(bool canceled)
    {
        using var cancellation = new CancellationTokenSource();
        var budget = new BlenderPackageSourceSnapshot.Budget(["source/model-document.json"], CancellationToken.None, 128);
        using var destination = new MemoryStream();
        using (var bounded = budget.Borrow(destination, cancellation.Token))
        {
            if (canceled) await cancellation.CancelAsync();
            var entry = BlenderPackageSourceSnapshot.CreateEntry(Document());
            Func<Task> write = async () => await entry.Write(bounded, cancellation.Token);
            if (canceled)
                await Assert.ThrowsAsync<OperationCanceledException>(write);
            else
                await Assert.ThrowsAsync<NotSupportedException>(write);
        }
        Assert.True(destination.CanWrite);
        Assert.Equal(0, destination.Length);
    }

    /// <summary>Checks independently authored values beyond the prepared package's selected native representation.</summary>
    internal static void AssertSourceLiterals(JsonElement document)
    {
        var image = document.GetProperty("images")[1].GetProperty("source");
        Assert.Equal(new byte[] { 41, 120, 200, 255 }, image.GetProperty("original").GetProperty("content").GetBytesFromBase64());
        Assert.Equal(ImageBytes(1), image.GetProperty("standardPayload").GetProperty("payload").GetProperty("content").GetBytesFromBase64());
        Assert.Equal(BlendTestPng.Create(99, 120, 200), image.GetProperty("derivation").GetProperty("payload").GetProperty("content").GetBytesFromBase64());
        Assert.Equal("literal original RGBA", image.GetProperty("standardPayload").GetProperty("evidence").GetString());
        var palette = document.GetProperty("palettes")[0];
        Assert.Equal(new byte[] { 1, 2, 3, 7 }, palette.GetProperty("originalContent").GetBytesFromBase64());
        Assert.Equal(new byte[] { 9, 8, 7 }, palette.GetProperty("auxiliaryTables")[0].GetProperty("content").GetBytesFromBase64());
        Assert.Equal("literal expansion", palette.GetProperty("expansionRule").GetProperty("evidence").GetString());
        Assert.Equal(new byte[] { 31, 17, 4 }, document.GetProperty("nativeStates")[0].GetProperty("rawContent").GetBytesFromBase64());
        var primitive = document.GetProperty("meshes")[0].GetProperty("primitives")[0];
        Assert.Equal(0.25f, primitive.GetProperty("vertices")[0].GetProperty("color")[0].GetSingle());
        Assert.Equal(2, primitive.GetProperty("primaryColorAttributeIndex").GetInt32());
        Assert.Equal([3, 4], primitive.GetProperty("faces").GetProperty("faceSizes").EnumerateArray().Select(value => value.GetInt32()));
        Assert.Equal([0, 1, 2, 0, 1, 1, 2], primitive.GetProperty("faces").GetProperty("cornerIndices").EnumerateArray().Select(value => value.GetInt32()));
        Assert.Equal(Ints(11, 29), primitive.GetProperty("attributes")[0].GetProperty("data").GetBytesFromBase64());
        Assert.Equal(Ints(101, 102, 103, 104, 105, 106, 107), primitive.GetProperty("attributes")[1].GetProperty("data").GetBytesFromBase64());
        Assert.Equal("shadowkey-fixture/source.sur#ordered", document.GetProperty("sourceIdentity").GetString());
    }

    /// <summary>Creates a valid triangle plus a repeated-corner polygon, domain attributes and unused source resources.</summary>
    /// <returns>The exact independent source used by portable and saved-file controls.</returns>
    internal static ModelDocument Document()
    {
        var vertices = BlendTestScenes.QuadVertices().Select(vertex => vertex with { Color = new Vector4(0.25f, 0.5f, 0.75f, 1) });
        var primitive = new ScenePrimitive("ordered source", vertices, [0, 1, 2, 0, 2, 3], 0)
        {
            Faces = new SceneFaceList([3, 4], [0, 1, 2, 0, 1, 1, 2]),
            PointIndices = new ScenePointIndices(5, [0, 1, 2, 3]),
            Attributes =
            [
                new SceneAttributeStream("face_id", "source face", SceneAttributeDomain.Face,
                    SceneAttributeComponentType.Int32, 1, 2, Ints(11, 29)),
                new SceneAttributeStream("corner_id", "source corner", SceneAttributeDomain.FaceCorner,
                    SceneAttributeComponentType.Int32, 1, 7, Ints(101, 102, 103, 104, 105, 106, 107)),
                new SceneAttributeStream("display color", "COLOR", SceneAttributeDomain.Vertex,
                    SceneAttributeComponentType.UInt8, 4, 4, Enumerable.Repeat((byte)255, 16).ToArray(),
                    normalized: true, colorSpace: SceneColorSpace.Linear)
            ],
            PrimaryColorAttributeIndex = 2
        };
        return new ModelDocument("Shadowkey synthetic", "source carrier",
            [new SceneDefinition("scene", [0])], [new SceneNode("node", Matrix4x4.Identity, meshIndex: 0)],
            [new SceneMesh("mesh", [primitive])],
            [new SceneMaterial("same surface", Vector4.One, new SceneTextureBinding(0, 0), extrasJson: "{\"surOrdinal\":3}"),
             new SceneMaterial("same surface", Vector4.One, new SceneTextureBinding(1, 0), extrasJson: "{\"surOrdinal\":7}")],
            [new SceneImage("same image", ImageBytes(0)), UnusedSourceImage(),
             new SceneImage("unused image", ImageBytes(2))],
            [new SceneSampler(SceneTextureWrap.Repeat, SceneTextureWrap.Repeat)],
            sourceIdentity: "shadowkey-fixture/source.sur#ordered", units: BlendTestScenes.NifUnits,
            sourceBasis: BlendTestScenes.ZUp,
            nativeStates: [new SceneNativeState(new SceneElementRef(SceneElementKind.Document), "test.source.raw", 1,
                "{\"native\":17}", rawBytes: new byte[] { 31, 17, 4 })],
            palettes: [new ScenePalette("unused palette", ScenePaletteEncoding.Rgba8, "synthetic.pal",
                new byte[] { 1, 2, 3, 7 }, [new ScenePaletteEntry(1, 2, 3, 7)],
                new ScenePaletteRule("literal", SceneValueProvenance.Authored, "literal expansion"),
                auxiliaryTables: [new ScenePaletteTable("unused table", "byte", "synthetic.zlu", [9, 8, 7])])]);
    }

    /// <summary>Independent valid PNG payloads discriminate identity swaps even when dimensions and lengths agree.</summary>
    /// <param name="index">The source image ordinal.</param><returns>The original encoded bytes.</returns>
    internal static byte[] ImageBytes(int index) => BlendTestPng.Create((byte)(40 + index), 120, 200);

    /// <summary>Retains original bytes plus distinct standard and derived payloads on a material unused by geometry.</summary>
    private static SceneImage UnusedSourceImage()
    {
        var descriptor = BlendTestScenes.PngImage("descriptor").Source!.Descriptor;
        return new SceneImage("same image", new SceneImageSource("synthetic-rgba8", descriptor,
            new SceneImagePayload("synthetic-rgba8", [41, 120, 200, 255]),
            standardPayload: new SceneStandardImagePayload(new SceneImagePayload("png", ImageBytes(1)),
                descriptor, "RGBA to PNG", "literal original RGBA"),
            derivation: new SceneImageDerivation("independent diagnostic", [0],
                payload: new SceneImagePayload("png", BlendTestPng.Create(99, 120, 200)), descriptor: descriptor),
            origin: SceneImageOrigin.SourceReference));
    }

    /// <summary>Encodes literal integer source data without a production package writer.</summary>
    private static byte[] Ints(params int[] values)
    {
        var bytes = new byte[values.Length * sizeof(int)];
        for (var index = 0; index < values.Length; index++)
        {
            BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(index * sizeof(int)), values[index]);
        }
        return bytes;
    }
}
