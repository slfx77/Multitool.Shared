// SPDX-License-Identifier: 0BSD

using System.Buffers.Binary;
using System.IO.Compression;
using System.Numerics;
using System.Text.Json.Nodes;
using SharpGLTF.Schema2;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Models;
using Xunit;

namespace Slfx77.Multitool.Media.Tests.Models;

/// <summary>Exercises registered GLB publication, semantic readback, exact destinations, and failure boundaries.</summary>
public sealed class ModelGlbWriterTests : IDisposable, IProgress<ModelWriteProgress>
{
    private readonly string _directory = Directory.CreateTempSubdirectory("mt-model-glb-writer-").FullName;
    private readonly List<string> _phases = [];
    private CancellationTokenSource? _cancelAtStage;

    /// <summary>Deletes only the uniquely created test-owned directory after verifying its temporary-root and name boundaries.</summary>
    public void Dispose()
    {
        var resolved = Path.GetFullPath(_directory);
        var root = Path.GetFullPath(Path.GetTempPath())
            .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
        if (!resolved.StartsWith(root, StringComparison.OrdinalIgnoreCase) ||
            !Path.GetFileName(resolved).StartsWith("mt-model-glb-writer-", StringComparison.Ordinal))
        {
            throw new InvalidOperationException(
                "Refusing to delete a directory outside this writer test's temporary ownership.");
        }

        Directory.Delete(resolved, true);
    }

    /// <summary>Records synchronous writer phases and performs a deterministic caller cancellation at the requested boundary.</summary>
    /// <param name="value">The writer's invariant progress phase.</param>
    void IProgress<ModelWriteProgress>.Report(ModelWriteProgress value)
    {
        _phases.Add(value.Phase);
        if (value.Phase == "stage")
        {
            _cancelAtStage?.Cancel();
        }
    }

    /// <summary>The registered writer publishes real geometry, PNG, TRS keys, optional skin bindings, and typed provenance.</summary>
    /// <param name="skinned">Whether the triangle is bound to an independently indexed animated joint.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task RegisteredWriterPublishesGeometryAnimationAndProvenance(bool skinned)
    {
        var source = Fixture(skinned: skinned);
        var registry = new ModelWriterRegistry([new ModelGlbWriter()]);
        var options = new ModelConvertOptions();
        var environment = await registry.PreflightAsync(options, TestContext.Current.CancellationToken);
        var plan = registry.Plan(source, environment, options, TestContext.Current.CancellationToken);
        var output = Path.Combine(_directory, "nested destination", "Requested Name.GLB");

        var result = await registry.WriteAsync(new ModelWriteRequest(plan, output, this),
            TestContext.Current.CancellationToken);

        Assert.Equal(ModelItemOutcome.Converted, result.Outcome);
        Assert.Equal(output, result.OutputPath);
        Assert.Equal(new FileInfo(output).Length, result.BytesWritten);
        Assert.True(result.BytesWritten > 0);
        Assert.Equal(0, result.Fidelity.PendingCount);
        Assert.Equal(plan.Fidelity.Rows.Count, result.Fidelity.Rows.Count);
        Assert.Equal([output], Directory.GetFiles(_directory, "*", SearchOption.AllDirectories));
        var graph = ModelRoot.Load(output);
        var primitive = Assert.Single(Assert.Single(graph.LogicalMeshes).Primitives);
        Assert.Equal(new uint[] { 0, 1, 2 }, primitive.GetIndices());
        Assert.Equal(source.Meshes[0].Primitives[0].Vertices.Select(vertex => vertex.Position),
            primitive.GetVertexAccessor("POSITION").AsVector3Array());
        Assert.Equal(source.Meshes[0].Primitives[0].Vertices.Select(vertex => vertex.Normal),
            primitive.GetVertexAccessor("NORMAL").AsVector3Array());
        Assert.Equal(Png(), Assert.Single(graph.LogicalImages).Content.Content.ToArray());
        Assert.Equal(source.Nodes[0].LocalTransform, graph.LogicalNodes[0].LocalMatrix);
        var animatedNode = skinned ? 1 : 0;
        var translation = Assert.Single(graph.LogicalAnimations)
            .FindTranslationChannel(graph.LogicalNodes[animatedNode])
            .GetTranslationSampler();
        Assert.Equal(new float[] { 0, 1 }, translation.GetLinearKeys().Select(key => key.Key));
        Assert.Equal(skinned ? new Vector3(0, 2, 0) : new Vector3(3, 4, 5),
            translation.CreateCurveSampler().GetPoint(1));
        var json = JsonNode.Parse(graph.GetJsonPreview())!;
        if (skinned)
        {
            Assert.Single(graph.LogicalSkins);
            Assert.Equal(0, json["nodes"]![0]!["skin"]!.GetValue<int>());
            Assert.Equal(1, json["skins"]![0]!["joints"]![0]!.GetValue<int>());
            Assert.Equal(new Vector4(1, 0, 0, 0), primitive.GetVertexAccessor("WEIGHTS_0").AsVector4Array()[0]);
        }
        else
        {
            Assert.Empty(graph.LogicalSkins);
        }

        var extras = json["extras"]!;
        Assert.Equal("models/example.nif", extras["multitoolSource"]!["relativePath"]!.GetValue<string>());
        Assert.Equal(new string('a', 64), extras["multitoolSource"]!["sha256"]!.GetValue<string>());
        Assert.Equal("ReaderSupplied", extras["multitoolFidelity"]!["sourceProvenance"]!.GetValue<string>());
        Assert.Null(extras["opaqueNativePayload"]);
        Assert.Equal(source.SourceProvenance, plan.Document.SourceProvenance);
        Assert.Equal(Png(), source.Images[0].CopyContent());
        Assert.Contains("lower", _phases);
        Assert.Contains("stage", _phases);
    }

    /// <summary>Finite out-of-range primary colors publish legal FLOAT colors with explicit loss and unchanged input data.</summary>
    [Fact]
    public async Task FinitePrimaryColorClippingPublishesDegradedEvidenceAndUnitRangeColors()
    {
        Vector4 raw = new(-0.125f, 16, 0.5f, 1.25f);
        var bytes = new byte[3 * 16];
        for (var vertex = 0; vertex < 3; vertex++)
        for (var channel = 0; channel < 4; channel++)
        {
            BinaryPrimitives.WriteSingleLittleEndian(bytes.AsSpan(vertex * 16 + channel * 4), raw[channel]);
        }

        var attribute = new SceneAttributeStream("source raw color", "primary", SceneAttributeDomain.Vertex,
            SceneAttributeComponentType.Float32, 4, 3, bytes,
            colorSpace: SceneColorSpace.Srgb, colorSpaceProvenance: SceneValueProvenance.Assumed);
        var source = Fixture(primaryColor: attribute);
        var originalVertices = source.Meshes[0].Primitives[0].Vertices.ToArray();
        var registry = new ModelWriterRegistry([new ModelGlbWriter()]);
        var options = new ModelConvertOptions();
        var environment = await registry.PreflightAsync(options, TestContext.Current.CancellationToken);
        var plan = registry.Plan(source, environment, options, TestContext.Current.CancellationToken);
        Assert.True(Assert.IsType<ModelGlbPlan>(plan).IsSupported);
        var plannedStorage = Assert.Single(plan.Fidelity.Rows, row => row.FeatureId == "vertex-colors/storage");
        Assert.Equal(ModelFidelityOutcome.Degraded, plannedStorage.Outcome);
        Assert.Equal("colors.unit-range-clipped", plannedStorage.ReasonCode);
        Assert.Equal(15, plannedStorage.Bounds!.ObservedError);
        Assert.Contains("9 component occurrences across 3 visible vertices", plannedStorage.Description,
            StringComparison.Ordinal);

        var output = Path.Combine(_directory, "clipped-colors.glb");
        var result =
            await registry.WriteAsync(new ModelWriteRequest(plan, output), TestContext.Current.CancellationToken);

        Assert.Equal(ModelItemOutcome.Converted, result.Outcome);
        Assert.Equal(0, result.Fidelity.PendingCount);
        Assert.Equal(plannedStorage,
            Assert.Single(result.Fidelity.Rows, row => row.FeatureId == "vertex-colors/storage"));
        var mapped = Assert.Single(result.Fidelity.Rows, row => row.FeatureId == "geometry/source-attributes/0");
        Assert.Equal(ModelFidelityOutcome.Degraded, mapped.Outcome);
        Assert.Equal(plannedStorage.Bounds, mapped.Bounds);
        var shading = Assert.Single(result.Fidelity.Rows, row => row.FeatureId == "vertex-colors/shading");
        Assert.Equal(ModelFidelityOutcome.Degraded, shading.Outcome);
        Assert.Equal("colors.shading-clipped-source", shading.ReasonCode);
        Assert.Null(shading.Bounds);
        Assert.Equal(ModelFidelityOutcome.Dropped, Assert.Single(result.Fidelity.Rows,
            row => row.FeatureId == "geometry/source-attributes/0/native-layout").Outcome);

        var graph = ModelRoot.Load(output);
        var primitive = Assert.Single(Assert.Single(graph.LogicalMeshes).Primitives);
        var colors = primitive.GetVertexAccessor("COLOR_0");
        Assert.Equal(EncodingType.FLOAT, colors.Encoding);
        Assert.All(colors.AsVector4Array(), color =>
            Assert.InRange(Vector4.Distance(new Vector4(0, 1, 0.21404114f, 1), color), 0, 0.0000001f));
        Assert.DoesNotContain(primitive.VertexAccessors.Keys, static name => name.StartsWith('_'));
        var extras = JsonNode.Parse(graph.GetJsonPreview())!["extras"]!;
        var rows = extras["multitoolFidelity"]!["rows"]!.AsArray();
        var stored = Assert.Single(rows, row => row!["featureId"]!.GetValue<string>() == "vertex-colors/storage")!;
        Assert.Equal("Degraded", stored["outcome"]!.GetValue<string>());
        Assert.Equal("colors.unit-range-clipped", stored["reasonCode"]!.GetValue<string>());
        Assert.Equal(15, stored["bounds"]!["observedError"]!.GetValue<double>());
        Assert.Equal("models/example.nif", extras["multitoolSource"]!["relativePath"]!.GetValue<string>());
        Assert.Null(extras["opaqueNativePayload"]);
        Assert.Equal(bytes, attribute.CopyContent());
        Assert.Equal(raw, ModelGltfVertexColors.ReadSourceColor(source.Meshes[0].Primitives[0], 0));
        Assert.Equal(originalVertices, source.Meshes[0].Primitives[0].Vertices);
    }

    /// <summary>
    ///     Existing output is skipped before pending pixel-dependent work, even when valid PNG chunks contain corrupt
    ///     zlib data.
    /// </summary>
    [Fact]
    public async Task ExistingOutputSkipsBeforePixelDecoding()
    {
        var corrupt = CorruptPngCompressedData();
        var source = Fixture(png: corrupt, sourceColors: true);
        var registry = new ModelWriterRegistry([new ModelGlbWriter()]);
        var options = new ModelConvertOptions();
        var environment = await registry.PreflightAsync(options, TestContext.Current.CancellationToken);
        var plan = registry.Plan(source, environment, options, TestContext.Current.CancellationToken);
        Assert.True(Assert.IsType<ModelGlbPlan>(plan).IsSupported);
        Assert.True(plan.Fidelity.PendingCount > 0);
        var output = Path.Combine(_directory, "existing.glb");
        byte[] previous = [4, 3, 2, 1];
        await File.WriteAllBytesAsync(output, previous, TestContext.Current.CancellationToken);

        var result = await registry.WriteAsync(new ModelWriteRequest(plan, output, this),
            TestContext.Current.CancellationToken);

        Assert.Equal(ModelItemOutcome.Skipped, result.Outcome);
        Assert.Equal(0, result.BytesWritten);
        Assert.Equal(previous, await File.ReadAllBytesAsync(output, TestContext.Current.CancellationToken));
        Assert.Equal(plan.Fidelity.PendingCount, result.Fidelity.PendingCount);
        Assert.Empty(_phases);
        Assert.Equal([output], Directory.GetFiles(_directory));
        // Independent negative control: the fixture's zeroed IDAT cannot be a valid zlib stream.
        using var bytes = new MemoryStream(new byte[13], false);
        using var zlib = new ZLibStream(bytes, CompressionMode.Decompress);
        Assert.Throws<InvalidDataException>(() => zlib.ReadByte());
    }

    /// <summary>An unsupported minimum blend equation cannot replace an earlier completed output.</summary>
    [Fact]
    public async Task UnsupportedMaterialPreservesPriorOutputWithoutStaging()
    {
        var equation = new SceneBlendEquation(SceneBlendTerm.One, SceneBlendTerm.One, SceneBlendOperation.Min);
        var source = Fixture(new SceneMaterial("minimum", Vector4.One, new SceneTextureBinding(0, 0))
        {
            RenderState = new SceneRenderState(new SceneBlendState(equation, equation),
                new SceneAlphaTest(SceneCompareFunction.Always, 0, enabled: false))
        });
        var registry = new ModelWriterRegistry([new ModelGlbWriter()]);
        var options = new ModelConvertOptions(overwrite: true);
        var environment = await registry.PreflightAsync(options, TestContext.Current.CancellationToken);
        var plan = registry.Plan(source, environment, options, TestContext.Current.CancellationToken);
        Assert.False(Assert.IsType<ModelGlbPlan>(plan).IsSupported);
        Assert.Contains(plan.Fidelity.Rows, row => row.ReasonCode == "material.alpha-lowering-unavailable");
        var output = Path.Combine(_directory, "prior.glb");
        byte[] previous = [19, 27, 35, 43];
        await File.WriteAllBytesAsync(output, previous, TestContext.Current.CancellationToken);

        await Assert.ThrowsAsync<NotSupportedException>(() => registry.WriteAsync(
            new ModelWriteRequest(plan, output, this),
            TestContext.Current.CancellationToken));

        Assert.Equal(previous, await File.ReadAllBytesAsync(output, TestContext.Current.CancellationToken));
        Assert.Equal([output], Directory.GetFiles(_directory));
        Assert.Empty(_phases);
    }

    /// <summary>Same-format writer instances still reject each other's environments and completed plans.</summary>
    [Fact]
    public async Task ForeignEnvironmentAndWriterPlanAreRejected()
    {
        var first = new ModelGlbWriter();
        var second = new ModelGlbWriter();
        var options = new ModelConvertOptions();
        var environment = await first.PreflightAsync(options.WriterOptions, TestContext.Current.CancellationToken);
        var source = Fixture();

        Assert.Throws<ArgumentException>(() =>
            second.Plan(source, environment, options, TestContext.Current.CancellationToken));
        var plan = first.Plan(source, environment, options, TestContext.Current.CancellationToken);
        var output = Path.Combine(_directory, "foreign.glb");
        await Assert.ThrowsAsync<ArgumentException>(() =>
            second.WriteAsync(new ModelWriteRequest(plan, output), TestContext.Current.CancellationToken));
        Assert.Empty(Directory.GetFiles(_directory));
        await Assert.ThrowsAsync<ArgumentException>(async () => await first.PreflightAsync(
            new Dictionary<string, string> { ["unknown"] = "value" }, TestContext.Current.CancellationToken));
    }

    /// <summary>Cancellation immediately before staging preserves prior output after real preparation has completed.</summary>
    [Fact]
    public async Task CancellationAtStagingBoundaryPreservesPriorOutput()
    {
        var registry = new ModelWriterRegistry([new ModelGlbWriter()]);
        var options = new ModelConvertOptions(overwrite: true);
        var environment = await registry.PreflightAsync(options, TestContext.Current.CancellationToken);
        var plan = registry.Plan(Fixture(), environment, options, TestContext.Current.CancellationToken);
        var output = Path.Combine(_directory, "cancel.glb");
        byte[] previous = [1, 3, 5, 7];
        await File.WriteAllBytesAsync(output, previous, TestContext.Current.CancellationToken);
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        _cancelAtStage = cancellation;

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            registry.WriteAsync(new ModelWriteRequest(plan, output, this), cancellation.Token));

        Assert.Contains("lower", _phases);
        Assert.Contains("stage", _phases);
        Assert.Equal(previous, await File.ReadAllBytesAsync(output, TestContext.Current.CancellationToken));
        Assert.Equal([output], Directory.GetFiles(_directory));
        _cancelAtStage = null;
    }

    /// <summary>Builds a real source triangle with authored units/basis, one PNG, and a standard translation animation.</summary>
    /// <param name="material">An optional explicit material variation.</param>
    /// <param name="png">Optional encoded PNG bytes, including structurally valid corrupt compressed data.</param>
    /// <param name="skinned">Whether node one is a joint used by node zero's mesh.</param>
    /// <param name="sourceColors">Whether exact sRGB source colors require pixel-dependent shading evidence.</param>
    /// <param name="primaryColor">Optional exact primary source stream replacing the default source-color fixture.</param>
    /// <returns>An immutable source whose ordinary data are accepted without fixture or external-tool dependencies.</returns>
    private static ModelDocument Fixture(SceneMaterial? material = null, byte[]? png = null,
        bool skinned = false, bool sourceColors = false, SceneAttributeStream? primaryColor = null)
    {
        SceneVertex[] vertices =
        [
            new(Vector3.Zero, Vector3.UnitZ, Vector4.One, Vector2.Zero),
            new(Vector3.UnitX, Vector3.UnitZ, Vector4.One, Vector2.UnitX),
            new(Vector3.UnitY, Vector3.UnitZ, Vector4.One, Vector2.UnitY)
        ];
        var selectedColor = primaryColor ?? (sourceColors
            ? new SceneAttributeStream("source-color", "primary", SceneAttributeDomain.Vertex,
                SceneAttributeComponentType.UInt8, 4, 3, [128, 128, 128, 255, 128, 128, 128, 255, 128, 128, 128, 255],
                true, SceneColorSpace.Srgb, SceneValueProvenance.Authored)
            : null);
        var primitive = new ScenePrimitive("triangle", vertices, [0, 1, 2], 0,
            skinInfluences: skinned ? new SceneSkinInfluences(1, [0, 0, 0], [1, 1, 1]) : null)
        {
            Attributes = selectedColor is null ? [] : [selectedColor],
            PrimaryColorAttributeIndex = selectedColor is null ? null : 0
        };
        var nodes = new List<SceneNode>
        {
            new("mesh", new SceneTrs(new Vector3(2, 3, 4), Quaternion.Identity, Vector3.One), meshIndex: 0,
                skinIndex: skinned ? 0 : null)
        };
        if (skinned)
        {
            nodes.Add(new SceneNode("joint", new SceneTrs(new Vector3(0, 1, 0), Quaternion.Identity, Vector3.One))
                { Role = SceneNodeRole.Joint });
        }

        var track = new SceneTransformTrack(skinned ? 1 : 0, SceneTransformProperty.Translation, [0, 1],
            skinned ? [0, 1, 0, 0, 2, 0] : [2, 3, 4, 3, 4, 5]);
        return new ModelDocument("fixture", "writer triangle", [new SceneDefinition("scene", skinned ? [0, 1] : [0])],
                nodes, [new SceneMesh("mesh", [primitive])],
                [material ?? new SceneMaterial("unlit", Vector4.One, new SceneTextureBinding(0, 0))],
                [new SceneImage("pixel", png ?? Png())],
                [new SceneSampler(SceneTextureWrap.Repeat, SceneTextureWrap.Repeat)],
                [new SceneAnimation("translate", [], transformTracks: [track])],
                extrasJson: "{\"opaqueNativePayload\":\"do not copy\"}",
                skins: skinned ? [new SceneSkin("skin", [1], [Matrix4x4.Identity], 1)] : [],
                units: new SceneUnits(1, SceneValueProvenance.Authored),
                sourceBasis: new SceneSourceBasis(Vector3.UnitY, -Vector3.UnitZ, SceneHandedness.RightHanded,
                    provenance: SceneValueProvenance.Authored))
            { SourceProvenance = new SceneSourceProvenance("models/example.nif", new string('a', 64)) };
    }

    /// <summary>Returns an independently encoded one-pixel PNG with verified chunk CRCs and zlib checksum.</summary>
    /// <returns>A complete valid RGBA8 PNG whose bytes should survive ordinary writer publication.</returns>
    private static byte[] Png()
    {
        return Convert.FromBase64String(
            "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR4nGP4z8DwHwAFAAH/iZk9HQAAAABJRU5ErkJggg==");
    }

    /// <summary>Corrupts only compressed pixel data while preserving complete PNG structure and recomputing its chunk CRC.</summary>
    /// <returns>A metadata-admissible PNG whose zeroed IDAT cannot decode as zlib.</returns>
    private static byte[] CorruptPngCompressedData()
    {
        var png = Png();
        for (var offset = 8; offset < png.Length;)
        {
            var length = checked((int)BinaryPrimitives.ReadUInt32BigEndian(png.AsSpan(offset, 4)));
            if (png.AsSpan(offset + 4, 4).SequenceEqual("IDAT"u8))
            {
                png.AsSpan(offset + 8, length).Clear();
                var crc = uint.MaxValue;
                foreach (var value in png.AsSpan(offset + 4, length + 4))
                {
                    crc ^= value;
                    for (var bit = 0; bit < 8; bit++)
                    {
                        crc = (crc >> 1) ^ ((crc & 1) == 0 ? 0u : 0xEDB88320u);
                    }
                }

                BinaryPrimitives.WriteUInt32BigEndian(png.AsSpan(offset + 8 + length, 4), ~crc);
                return png;
            }

            offset = checked(offset + length + 12);
        }

        throw new InvalidOperationException("The writer test PNG lacks an IDAT chunk.");
    }
}
