// SPDX-License-Identifier: 0BSD

using System.Globalization;
using System.Numerics;
using System.Text;
using System.Text.Json;
using Slfx77.Multitool.Core.Assets;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Core.Models.Inspection;
using Slfx77.Multitool.Core.Models.Sources;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks source-domain model accounting and payload-free invariant inspection output.</summary>
public sealed class ModelInfoFormatterTests
{
    /// <summary>Unresolved interpretation stays visible without writer registration and cannot inject extra text rows.</summary>
    [Fact]
    public void MaterialPreparationIsReportedWithoutWriterPlans()
    {
        const string reason = "Decode source alpha\nthen resolve the selected occurrence.";
        var source = new SceneMaterialSource(Vector4.One, true, SceneLightingModel.Lambert,
            requiredPreparation: new SceneMaterialPreparationRequirement("fixture.alpha", reason));
        var document = new ModelDocument("fixture", "requirements", [new SceneDefinition("scene", [])], [], [],
            [new SceneMaterial("same", Vector4.One), SceneMaterial.FromSource("same", source)]);
        var result = Result(document);

        var text = Text(result);
        using var json = Json(result);

        Assert.Empty(result.Writers);
        Assert.Contains("material[1].preparation: fixture.alpha", text, StringComparison.Ordinal);
        Assert.DoesNotContain("\nthen resolve", text, StringComparison.Ordinal);
        var item = Assert.Single(json.RootElement.GetProperty("materialPreparation").EnumerateArray());
        Assert.Equal(1, item.GetProperty("materialIndex").GetInt32());
        Assert.Equal("fixture.alpha", item.GetProperty("requirement").GetProperty("code").GetString());
        Assert.Equal(reason, item.GetProperty("requirement").GetProperty("reason").GetString());
    }

    /// <summary>Completed inputs preserve the existing text and JSON field shape.</summary>
    [Fact]
    public void CompleteInterpretationDoesNotAddPreparationOutput()
    {
        var result = Result(Document());
        using var json = Json(result);

        Assert.False(json.RootElement.TryGetProperty("materialPreparation", out _));
        Assert.DoesNotContain(".preparation:", Text(result), StringComparison.Ordinal);
    }

    /// <summary>Unused source points and n-gons count once per primitive definition, independent of node instances.</summary>
    [Fact]
    public void SourceGeometryCountsPreserveUnusedPointsAndPolygons()
    {
        SceneVertex[] vertices = [Vertex(0, 0), Vertex(1, 0), Vertex(1, 1), Vertex(0, 1)];
        var exact = new ScenePrimitive("quad", vertices, [0, 1, 2, 0, 2, 3])
        {
            PointIndices = new ScenePointIndices(7, [0, 1, 2, 3]),
            Faces = new SceneFaceList([4], [0, 1, 2, 3])
        };
        var legacy = new ScenePrimitive("legacy", vertices, [0, 1, 2, 0, 2, 3]);
        var transform = new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One);
        var document = new ModelDocument("fixture", "instanced", [new SceneDefinition("scene", [0, 1])],
            [new SceneNode("first", transform, meshIndex: 0), new SceneNode("second", transform, meshIndex: 0)],
            [new SceneMesh("shared mesh", [exact, legacy])], animations:
            [
                new SceneAnimation("motion", [],
                    transformTracks:
                    [new SceneTransformTrack(0, SceneTransformProperty.Translation, [0, 1], [0, 0, 0, 1, 0, 0])])
            ]);

        var info = new ModelInfoDocument(document, TestContext.Current.CancellationToken);

        Assert.Equal(11, info.Vertices);
        Assert.Equal(3, info.Faces);
        Assert.True(info.IsAnimated);
        Assert.Equal(1, info.NumAnimations);
    }

    /// <summary>Only an explicitly declared Joint role establishes a skeleton, independently of a skin palette.</summary>
    /// <param name="joint">Whether the sole node explicitly declares itself a joint.</param>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void SkeletonFlagUsesNodeRoleRatherThanSkinCount(bool joint)
    {
        var node = new SceneNode("joint-like name", Matrix4x4.Identity) { Role = joint ? SceneNodeRole.Joint : null };
        var document = new ModelDocument("fixture", "roles", [new SceneDefinition("scene", [0])], [node], [],
            skins: joint ? [] : [new SceneSkin("palette", [0], [Matrix4x4.Identity])]);

        var info = new ModelInfoDocument(document, TestContext.Current.CancellationToken);

        Assert.Equal(joint, info.HasSkeleton);
        Assert.False(info.IsAnimated);
        Assert.Equal(0, info.NumAnimations);
    }

    /// <summary>An arithmetic factor of one with unknown provenance never becomes an established meter declaration.</summary>
    [Fact]
    public void UnknownUnitsRemainUnknownInBothFormats()
    {
        var result = Result(Document(SceneUnits.Unknown));

        var text = Text(result);
        using var json = Json(result);

        Assert.Contains("units: Unknown | Unknown | ?", text, StringComparison.Ordinal);
        Assert.DoesNotContain("1 m per unit", text, StringComparison.Ordinal);
        Assert.False(json.RootElement.GetProperty("unitsEstablished").GetBoolean());
        Assert.Equal(1, json.RootElement.GetProperty("units").GetProperty("metersPerUnit").GetDouble());
        Assert.Equal("Unknown", json.RootElement.GetProperty("units").GetProperty("provenance").GetString());
    }

    /// <summary>Stored BC5 channels, partial dimensions, missing images, and duplicate labels retain distinct rows.</summary>
    [Fact]
    public void TextureRowsPreserveStoredAndUnknownMetadata()
    {
        var descriptor = new SceneTextureDescriptor(16, 8, bitsPerPixel: 8, channels: SceneTextureChannels.Rg,
            compression: "BC5");
        var result = Result(Document(images:
        [
            Image("same.dds", descriptor),
            Image("same.dds", new SceneTextureDescriptor()),
            Image("partial.dds", new SceneTextureDescriptor(16)),
            new SceneImage("missing.dds",
                new SceneImageSource("DDS", descriptor, null, missingReason: "companion absent")),
            new SceneImage("header.dds", new SceneImageSource("DDS", new SceneTextureDescriptor(16, 8,
                mipLevels: [new SceneTextureMip(0, SceneTextureMipPresence.Authored, 16, 8)],
                bitsPerPixel: 8, channels: SceneTextureChannels.Rg, compression: "BC5"), null,
                missingReason: "encoded payload omitted")),
            new SceneImage("partial-missing.dds",
                new SceneImageSource("DDS", new SceneTextureDescriptor(16), null, missingReason: "companion absent")),
            new SceneImage("unresolved.dds",
                new SceneImageSource("DDS", new SceneTextureDescriptor(), null, missingReason: "companion absent"))
        ]));

        var text = Text(result);
        using var json = Json(result);

        Assert.Contains("  same.dds 16x8 8bpp RG BC5\n", text, StringComparison.Ordinal);
        Assert.Contains("  same.dds ? ? ? ?\n", text, StringComparison.Ordinal);
        Assert.Contains("  partial.dds 16x? ? ? ?\n", text, StringComparison.Ordinal);
        Assert.Contains("  missing.dds 16x8 8bpp RG BC5 missing\n", text, StringComparison.Ordinal);
        Assert.Contains("  header.dds 16x8 8bpp RG BC5\n", text, StringComparison.Ordinal);
        Assert.Contains("  partial-missing.dds 16x? ? ? ? missing\n", text, StringComparison.Ordinal);
        Assert.Contains("  unresolved.dds missing\n", text, StringComparison.Ordinal);
        Assert.Contains("texture[4].missingReason: encoded payload omitted\n", Text(result, true), StringComparison.Ordinal);
        var textures = json.RootElement.GetProperty("textures");
        Assert.Equal(7, textures.GetArrayLength());
        Assert.Equal(0, textures[0].GetProperty("index").GetInt32());
        Assert.Equal(1, textures[1].GetProperty("index").GetInt32());
        Assert.Equal(textures[0].GetProperty("name").GetString(), textures[1].GetProperty("name").GetString());
        Assert.Equal("Rg", textures[0].GetProperty("channels").GetString());
        Assert.Equal(JsonValueKind.Null, textures[1].GetProperty("bitsPerPixel").ValueKind);
        Assert.Equal("companion absent", textures[3].GetProperty("missingReason").GetString());
    }

    /// <summary>Text and JSON numbers remain invariant even when the ambient culture uses decimal commas.</summary>
    [Fact]
    public void DecimalAndVectorFormattingIsCultureInvariant()
    {
        var previous = CultureInfo.CurrentCulture;
        var previousUi = CultureInfo.CurrentUICulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("fr-FR");
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("fr-FR");
            var result = Result(Document(new SceneUnits(0.125, SceneValueProvenance.Authored, "header"),
                Basis(), [Image("fractional", new SceneTextureDescriptor(3, 5, bitsPerPixel: 0.5))]));

            var text = Text(result, true);
            using var json = Json(result, true);

            Assert.Contains("units: 0.125 m per unit", text, StringComparison.Ordinal);
            Assert.Contains("up 0,1.25,0 | forward 0,0,-2.5 | right 3.75,0,0", text, StringComparison.Ordinal);
            Assert.Contains("  fractional 3x5 0.5bpp ? ?", text, StringComparison.Ordinal);
            Assert.Equal(0.125, json.RootElement.GetProperty("units").GetProperty("metersPerUnit").GetDouble());
            Assert.Equal(1.25, json.RootElement.GetProperty("basis").GetProperty("up").GetProperty("y").GetDouble());
            Assert.Equal(-2.5,
                json.RootElement.GetProperty("basis").GetProperty("forward").GetProperty("z").GetDouble());
            Assert.Equal(3.75, json.RootElement.GetProperty("basis").GetProperty("right").GetProperty("x").GetDouble());
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
            CultureInfo.CurrentUICulture = previousUi;
        }
    }

    /// <summary>Whitespace and control characters are quoted inside one texture-name field without injected output lines.</summary>
    [Fact]
    public void TextureNamesAndCompressionRemainSingleFields()
    {
        var image = Image("textures/face name\nline\t.dds", new SceneTextureDescriptor(4, 4, bitsPerPixel: 8,
            channels: SceneTextureChannels.Rg, compression: "platform code"));

        var text = Text(Result(Document(images: [image])));

        var row = Assert.Single(text.Split('\n'), line => line.StartsWith("  ", StringComparison.Ordinal));
        Assert.Equal("  \"textures/face name\\nline\\t.dds\" 4x4 8bpp RG \"platform code\"", row);
        Assert.DoesNotContain('\t', row);
    }

    /// <summary>Verbose JSON carries exact identity, provenance, basis, layers and coverage while excluding source payloads.</summary>
    [Fact]
    public void VerboseJsonPreservesSourceEvidenceWithoutPayloads()
    {
        var input = Input();
        var coverage = new ModelSourceCoverage(input.Source.Reference, "header block table",
            [new ModelSourceElement("block0", "geometry"), new ModelSourceElement("block1", "controller")],
            [
                new ModelSourceClassification("block0", ModelSourceCoverageKind.Typed),
                new ModelSourceClassification("block1", ModelSourceCoverageKind.NativeOnly, "cut 1b")
            ],
            TestContext.Current.CancellationToken);
        var document = Document(basis: Basis(),
            layers: [new SceneLayerSet("lod0", "Finest", [0, 0], true, "NiLODNode", "lod")],
            images: [Image("original", new SceneTextureDescriptor(8, 8))],
            nativeStates:
            [
                new SceneNativeState(new SceneElementRef(SceneElementKind.Document), "fixture.native", 1,
                    "{\"privateNativeMarker\":42}", rawBytes: "privateRawMarker"u8.ToArray())
            ]);
        var result = Result(document, input, coverage);

        using var json = Json(result, true);
        var root = json.RootElement;

        Assert.Equal("multitool.mesh-info/1", root.GetProperty("schema").GetString());
        Assert.Equal("planner-fixture", root.GetProperty("source").GetProperty("sourceId").GetString());
        Assert.Equal("meshes/item.nif", root.GetProperty("source").GetProperty("path").GetString());
        Assert.Equal("entry#2", root.GetProperty("source").GetProperty("occurrenceId").GetString());
        Assert.Equal("archive offset 64", root.GetProperty("source").GetProperty("provenance").GetString());
        Assert.Equal("document-identity", root.GetProperty("documentIdentity").GetString());
        Assert.True(root.GetProperty("basis").GetProperty("normalizedByReader").GetBoolean());
        Assert.Equal("axis declaration", root.GetProperty("basis").GetProperty("evidence").GetString());
        Assert.Equal(2, root.GetProperty("layers")[0].GetProperty("members").GetArrayLength());
        Assert.Equal("lod", root.GetProperty("layers")[0].GetProperty("exclusiveGroup").GetString());
        Assert.Equal(1, root.GetProperty("nativeStateCount").GetInt32());
        Assert.Equal(2, root.GetProperty("coverage").GetProperty("total").GetInt32());
        Assert.Equal(2, root.GetProperty("coverage").GetProperty("elements").GetArrayLength());
        Assert.Equal("cut 1b",
            root.GetProperty("coverage").GetProperty("classifications")[1].GetProperty("reason").GetString());
        var encoded = root.GetRawText();
        Assert.DoesNotContain("privateNativeMarker", encoded, StringComparison.Ordinal);
        Assert.DoesNotContain("privateRawMarker", encoded, StringComparison.Ordinal);
        Assert.DoesNotContain("privateEncodedMarker", encoded, StringComparison.Ordinal);
        Assert.False(root.TryGetProperty("meshes", out _));
        Assert.False(root.TryGetProperty("nativeStates", out _));
        Assert.False(root.GetProperty("textures")[0].TryGetProperty("original", out _));
        Assert.False(root.GetProperty("textures")[0].TryGetProperty("content", out _));
    }

    /// <summary>Pending rows remain unclassified, complete verbose rows retain bounds, and summary output retains all counts.</summary>
    [Fact]
    public void FidelityCountsAndVerboseRowsRemainDistinct()
    {
        var fidelity = new ModelFidelityReport(
        [
            new ModelFidelityRow(new SceneElementRef(SceneElementKind.Primitive, 0, 1), "geometry",
                ModelFidelityOutcome.Exact, "preserved", "All points retained."),
            new ModelFidelityRow(new SceneElementRef(SceneElementKind.Image, 0), "alpha", null, "pending-decode",
                "pending decode",
                new ModelFidelityBounds("alpha", "alpha", 0.01))
        ], TestContext.Current.CancellationToken);
        var result = Result(Document(), writers:
        [
            new ModelInfoWriterResult("glb", fidelity, new ModelWriterContractTestEnvironment(), null),
            new ModelInfoWriterResult("blend", null, null, "Blender path unavailable")
        ]);

        var ordinaryText = Text(result);
        var verboseText = Text(result, true);
        using var ordinary = Json(result);
        using var verbose = Json(result, true);

        Assert.Contains("glb exact 1", ordinaryText, StringComparison.Ordinal);
        Assert.Contains("pending 1", ordinaryText, StringComparison.Ordinal);
        Assert.DoesNotContain("pending decode", ordinaryText, StringComparison.Ordinal);
        Assert.Contains("pending-decode | pending decode", verboseText, StringComparison.Ordinal);
        Assert.Contains("observed ? | maximum 0.01 alpha", verboseText, StringComparison.Ordinal);
        Assert.Equal(1, ordinary.RootElement.GetProperty("exitCode").GetInt32());
        var counts = ordinary.RootElement.GetProperty("writers")[0].GetProperty("fidelity");
        Assert.Equal(1, counts.GetProperty("exact").GetInt32());
        Assert.Equal(1, counts.GetProperty("pending").GetInt32());
        Assert.False(counts.TryGetProperty("rows", out _));
        var rows = verbose.RootElement.GetProperty("writers")[0].GetProperty("fidelity").GetProperty("rows");
        Assert.Equal(2, rows.GetArrayLength());
        Assert.Equal(1, rows[0].GetProperty("target").GetProperty("primitiveIndex").GetInt32());
        Assert.Equal(JsonValueKind.Null, rows[1].GetProperty("outcome").ValueKind);
        Assert.Equal(JsonValueKind.Null, rows[1].GetProperty("bounds").GetProperty("observedError").ValueKind);
        Assert.Equal("Blender path unavailable",
            verbose.RootElement.GetProperty("writers")[1].GetProperty("failure").GetString());
    }

    /// <summary>Tool location is additive metadata distinct from pure fidelity, optional tools and failed discovery.</summary>
    [Fact]
    public void ExecutableAvailabilityPreservesFidelityAndExistingWriterFields()
    {
        var fidelity = new ModelFidelityReport(
        [
            new ModelFidelityRow(new SceneElementRef(SceneElementKind.Image, 0), "alpha", null, "pending-decode",
                "pending decode")
        ], TestContext.Current.CancellationToken);
        var path = Path.Combine(Path.GetTempPath(), "model-info-tools", "blender.exe");
        var result = Result(Document(), writers:
        [
            new ModelInfoWriterResult("glb", fidelity, new ModelWriterContractTestEnvironment(), null),
            new ModelInfoWriterResult("blend", fidelity,
                new ModelWriterContractTestEnvironment("blend", requiresExecutable: true), null),
            new ModelInfoWriterResult("located", fidelity,
                new ModelWriterContractTestEnvironment("located", requiresExecutable: true, executablePath: path),
                null),
            new ModelInfoWriterResult("failed", null, null, "Tool discovery failed.")
        ]);

        var text = Text(result);
        using var json = Json(result);
        var writers = json.RootElement.GetProperty("writers");

        Assert.Contains("glb.executableAvailability: not required", text, StringComparison.Ordinal);
        Assert.Contains("blend.executableAvailability: not located", text, StringComparison.Ordinal);
        Assert.Contains("located.executableAvailability: located (not runtime-verified)", text,
            StringComparison.Ordinal);
        Assert.Contains("failed.executableAvailability: unknown", text, StringComparison.Ordinal);
        Assert.False(writers[0].GetProperty("requiresExecutable").GetBoolean());
        Assert.False(writers[0].GetProperty("executableLocated").GetBoolean());
        Assert.True(writers[1].GetProperty("requiresExecutable").GetBoolean());
        Assert.False(writers[1].GetProperty("executableLocated").GetBoolean());
        Assert.Equal(JsonValueKind.Null, writers[1].GetProperty("failure").ValueKind);
        Assert.Equal(JsonValueKind.Null, writers[1].GetProperty("executablePath").ValueKind);
        Assert.Equal(1, writers[1].GetProperty("fidelity").GetProperty("pending").GetInt32());
        Assert.True(writers[2].GetProperty("executableLocated").GetBoolean());
        Assert.Equal(path, writers[2].GetProperty("executablePath").GetString());
        Assert.Equal(JsonValueKind.Null, writers[2].GetProperty("executableVersion").ValueKind);
        Assert.Equal(JsonValueKind.Null, writers[3].GetProperty("requiresExecutable").ValueKind);
        Assert.Equal(JsonValueKind.Null, writers[3].GetProperty("executableLocated").ValueKind);
        Assert.Equal("Tool discovery failed.", writers[3].GetProperty("failure").GetString());
    }

    /// <summary>Failure and caller cancellation preserve their own status and code alongside independent retirement errors.</summary>
    /// <param name="status">The terminal execution status.</param>
    /// <param name="exitCode">The required shell exit code.</param>
    [Theory]
    [InlineData(ModelInfoStatus.Failed, 1)]
    [InlineData(ModelInfoStatus.Canceled, 130)]
    public void ExecutionAndCleanupFailuresRemainSeparate(ModelInfoStatus status, int exitCode)
    {
        var result = new ModelInfoResult(Input(), status, "read stopped", cleanupFailure: "input retirement failed");

        var text = Text(result);
        using var json = Json(result);

        Assert.Contains("reason: read stopped", text, StringComparison.Ordinal);
        Assert.Contains("cleanupFailure: input retirement failed", text, StringComparison.Ordinal);
        Assert.Equal(status.ToString(), json.RootElement.GetProperty("status").GetString());
        Assert.Equal("read stopped", json.RootElement.GetProperty("reason").GetString());
        Assert.Equal("input retirement failed", json.RootElement.GetProperty("cleanupFailure").GetString());
        Assert.Equal(exitCode, json.RootElement.GetProperty("exitCode").GetInt32());
        Assert.False(json.RootElement.TryGetProperty("textures", out _));
    }

    /// <summary>Both formatters borrow their writers and permit the caller to append further output after formatting.</summary>
    [Fact]
    public void BorrowedWritersRemainOpenAndJsonCanBeEmbedded()
    {
        var result = Result(Document());
        using var text = new StringWriter(CultureInfo.InvariantCulture);
        ModelInfoTextFormatter.Write(text, result, cancellationToken: TestContext.Current.CancellationToken);
        text.Write("tail");
        Assert.EndsWith("tail", text.ToString(), StringComparison.Ordinal);
        using var stream = new MemoryStream();
        using var writer = new Utf8JsonWriter(stream);
        writer.WriteStartArray();
        ModelInfoJsonFormatter.Write(writer, result, cancellationToken: TestContext.Current.CancellationToken);
        writer.WriteNullValue();
        writer.WriteEndArray();
        writer.Flush();
        using var json = JsonDocument.Parse(stream.ToArray());
        Assert.Equal(2, json.RootElement.GetArrayLength());
        Assert.Equal(JsonValueKind.Null, json.RootElement[1].ValueKind);
        Assert.True(stream.CanWrite);
    }

    /// <summary>A canceled output request propagates the exact token before either borrowed destination is changed.</summary>
    [Fact]
    public void CanceledFormattingDoesNotStartOutput()
    {
        var result = Result(Document());
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        using var text = new StringWriter(CultureInfo.InvariantCulture);
        using var stream = new MemoryStream();
        using var writer = new Utf8JsonWriter(stream);

        var textFailure = Assert.Throws<OperationCanceledException>(() => ModelInfoTextFormatter.Write(text, result,
            cancellationToken: cancellation.Token));
        var jsonFailure = Assert.Throws<OperationCanceledException>(() => ModelInfoJsonFormatter.Write(writer, result,
            cancellationToken: cancellation.Token));

        Assert.Equal(cancellation.Token, textFailure.CancellationToken);
        Assert.Equal(cancellation.Token, jsonFailure.CancellationToken);
        Assert.Equal("", text.ToString());
        Assert.Equal(0, stream.Length);
    }

    /// <summary>Storage failures propagate through both formatters without becoming source or cleanup statuses.</summary>
    [Fact]
    public void OutputFailuresPropagateWithoutChangingResult()
    {
        var result = Result(Document());
        using var jsonStream = new ModelReportTestStream { FailWrites = true };
        using var jsonWriter = new Utf8JsonWriter(jsonStream);
        try
        {
            Assert.Throws<IOException>(() => ModelInfoJsonFormatter.Write(jsonWriter, result,
                cancellationToken: TestContext.Current.CancellationToken));
        }
        finally
        {
            jsonStream.FailWrites = false;
        }

        using var textStream = new ModelReportTestStream();
        using var textWriter = new StreamWriter(textStream, new UTF8Encoding(false), leaveOpen: true)
            { AutoFlush = true };
        textStream.FailWrites = true;
        try
        {
            Assert.Throws<IOException>(() => ModelInfoTextFormatter.Write(textWriter, result,
                cancellationToken: TestContext.Current.CancellationToken));
        }
        finally
        {
            textStream.FailWrites = false;
        }

        Assert.Equal(ModelInfoStatus.Completed, result.Status);
        Assert.Null(result.Reason);
        Assert.Null(result.CleanupFailure);
        Assert.Equal(0, result.ExitCode);
    }

    /// <summary>Creates a vertex in a simple planar source domain without inferred welding.</summary>
    /// <param name="x">The source horizontal coordinate.</param>
    /// <param name="y">The source vertical coordinate.</param>
    /// <returns>An opaque white vertex with a unit normal and zero UV coordinate.</returns>
    private static SceneVertex Vertex(float x, float y)
    {
        return new SceneVertex(new Vector3(x, y, 0), Vector3.UnitZ, Vector4.One, Vector2.Zero);
    }

    /// <summary>Creates metadata-rich exact source directions whose fractional coordinates expose culture-sensitive output.</summary>
    /// <returns>Independent authored up, forward, and right directions with explicit normalization evidence.</returns>
    private static SceneSourceBasis Basis()
    {
        return new SceneSourceBasis(new Vector3(0, 1.25f, 0), new Vector3(0, 0, -2.5f),
            SceneHandedness.RightHanded, true, SceneValueProvenance.Authored,
            "axis declaration", new Vector3(3.75f, 0, 0));
    }

    /// <summary>Creates a minimal document with caller-selected metadata and no hidden source or parser handles.</summary>
    /// <param name="units">Optional exact unit evidence.</param>
    /// <param name="basis">Optional exact coordinate declarations.</param>
    /// <param name="images">Optional original texture metadata and owned encoded payloads.</param>
    /// <param name="layers">Optional exact node membership declarations.</param>
    /// <param name="nativeStates">Optional private source state that must not reach inspection output.</param>
    /// <returns>A one-node document with the requested metadata.</returns>
    private static ModelDocument Document(SceneUnits? units = null, SceneSourceBasis? basis = null,
        IEnumerable<SceneImage>? images = null, IEnumerable<SceneLayerSet>? layers = null,
        IEnumerable<SceneNativeState>? nativeStates = null)
    {
        return new ModelDocument("fixture.format", "source label", [new SceneDefinition("scene", [0])],
            [new SceneNode("root", Matrix4x4.Identity)], [], images: images, units: units, sourceBasis: basis,
            sourceIdentity: "document-identity", layerSets: layers, nativeStates: nativeStates);
    }

    /// <summary>Creates owned source bytes whose marker must never appear in formatted inspection output.</summary>
    /// <param name="name">The exact texture label.</param>
    /// <param name="descriptor">The original stored image declarations.</param>
    /// <returns>A source-form image requiring no pixel decode for metadata inspection.</returns>
    private static SceneImage Image(string name, SceneTextureDescriptor descriptor)
    {
        return new SceneImage(name,
            new SceneImageSource("DDS", descriptor, new SceneImagePayload("DDS", "privateEncodedMarker"u8)));
    }

    /// <summary>Creates a borrowed archive occurrence without opening a stream or touching the filesystem.</summary>
    /// <returns>An explicitly requested input with separate occurrence and provenance fields.</returns>
    private static ModelInputItem Input()
    {
        var source = new ModelOutputTestSource();
        var original = source.Add("meshes/item.nif", occurrence: "entry#2");
        var item = new ModelSourceItem(source, new AssetEntry(original.Reference, 4, Provenance: "archive offset 64"));
        return ModelInputItem.ContainerEntry(item, Path.Combine(Path.GetTempPath(), "model-info-fixture.bsa"),
            explicitlyNamed: true);
    }

    /// <summary>Freezes a completed document inspection without retaining the original payload graph.</summary>
    /// <param name="document">The source metadata to freeze.</param>
    /// <param name="input">An optional exact source occurrence.</param>
    /// <param name="coverage">Optional independent source census and classifications.</param>
    /// <param name="writers">Optional independent writer plans or failures.</param>
    /// <returns>A completed result suitable for either output formatter.</returns>
    private static ModelInfoResult Result(ModelDocument document, ModelInputItem? input = null,
        ModelSourceCoverage? coverage = null, IReadOnlyList<ModelInfoWriterResult>? writers = null)
    {
        return new ModelInfoResult(input ?? Input(), ModelInfoStatus.Completed,
            document: new ModelInfoDocument(document, TestContext.Current.CancellationToken),
            formatEvidence: "recognized content header", coverage: coverage, writers: writers,
            elapsed: TimeSpan.FromSeconds(1.25));
    }

    /// <summary>Formats one result with a deterministic newline while retaining ownership of the text writer.</summary>
    /// <param name="result">The retired inspection result.</param>
    /// <param name="verbose">Whether to include source and writer detail rows.</param>
    /// <returns>The formatted invariant text.</returns>
    private static string Text(ModelInfoResult result, bool verbose = false)
    {
        using var writer = new StringWriter(CultureInfo.InvariantCulture) { NewLine = "\n" };
        ModelInfoTextFormatter.Write(writer, result, verbose, TestContext.Current.CancellationToken);
        return writer.ToString();
    }

    /// <summary>Formats and parses one JSON object without exposing a writer or stream beyond its lifetime.</summary>
    /// <param name="result">The retired inspection result.</param>
    /// <param name="verbose">Whether to include source and writer detail arrays.</param>
    /// <returns>A parsed JSON document owned by the calling test.</returns>
    private static JsonDocument Json(ModelInfoResult result, bool verbose = false)
    {
        using var stream = new MemoryStream();
        using var writer = new Utf8JsonWriter(stream);
        ModelInfoJsonFormatter.Write(writer, result, verbose, TestContext.Current.CancellationToken);
        return JsonDocument.Parse(stream.ToArray());
    }
}
