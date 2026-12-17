// SPDX-License-Identifier: 0BSD

using System.Globalization;
using System.Numerics;
using System.Text;
using System.Text.Json.Nodes;
using Slfx77.Multitool.Core.Documents;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Composition;
using Xunit;
using Xunit.Sdk;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks source-reference metadata through the public composer against literal source declarations and ranges.</summary>
public sealed class ModelCompositionMetadataTests
{
    private const string Digest = "bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb";
    private const string Opaque = "{ \"z\" : [2,1], \"a\" : \"quote\\\" slash\\\\ tab\\t unicode\\u0041\" }";
    private const string TextLimitMessage = "Original composition metadata exceeds one Mi UTF-16 characters.";

    private static readonly string[] RangeNames =
    [
        "nodes", "meshes", "materials", "images", "palettes", "cameras", "samplers", "skins", "animations",
        "scenes", "nativeStates", "diagnostics"
    ];

    /// <summary>One source survives 1,210 placements without repeated evidence charges or lost instance scopes.</summary>
    [Fact]
    public void RepeatedSource1210RetainsOneDeclarationAndEveryOriginalRange()
    {
        var source = CompleteSource();
        var placements = Enumerable.Range(0, 1210).Select(index => Placement(
            index.ToString("D4", CultureInfo.InvariantCulture), source, index % 2)).ToArray();
        var result = Compose(placements);
        var carrier = Carrier(result);
        Assert.Equal(2, carrier["version"]!.GetValue<int>());
        AssertSource(Assert.Single(carrier["sources"]!.AsArray())!, Opaque);
        var rows = carrier["placements"]!.AsArray();
        Assert.Equal(1210, rows.Count);
        for (var index = 0; index < 1210; index++)
        {
            AssertPlacement(rows[index]!, index.ToString("D4", CultureInfo.InvariantCulture), 0, index % 2,
                index, 0);
            Assert.Equal(new SceneElementRef(SceneElementKind.Document),
                result.Document.NativeStates[index * 2].Target);
            Assert.Equal(new SceneElementRef(SceneElementKind.Node, index * 4),
                result.Document.NativeStates[index * 2 + 1].Target);
            Assert.Equal(index * 4 + 2 + index % 2, result.Document.Scenes[0].RootNodeIndices[index]);
        }

        Assert.Equal(4840, result.Document.Nodes.Count);
        Assert.Equal(2421, result.Document.Scenes.Count);
        Assert.Single(result.Document.Meshes);
        Assert.Single(result.Document.Images);
        Assert.Equal(1210, result.Document.Skins.Count);
        Assert.Equal(1210, result.Document.Animations.Count);
        Assert.Same(source.Meshes[0].Primitives[0].Vertices, result.Document.Meshes[0].Primitives[0].Vertices);
        AssertSourceUnchanged(source);
    }

    /// <summary>Equal values never merge separate document references, and A/B/A order never becomes A/A/B.</summary>
    [Fact]
    public void InterleavedEqualDeclarationsUseReferenceIdentityAndPerPlacementScenes()
    {
        var first = CompleteSource();
        var second = CompleteSource();
        Assert.NotSame(first, second);
        var result = Compose(Placement("a", first, 1), Placement("b", second), Placement("c", first, 1));
        AssertInterleaved(Carrier(result));
        Assert.Equal(2, result.Document.Meshes.Count);
        Assert.Equal([3, 6, 11], result.Document.Scenes[0].RootNodeIndices);
        AssertSourceUnchanged(first);
        AssertSourceUnchanged(second);
    }

    /// <summary>Distinct opaque text stays with its original source even when every identity and digest is equal.</summary>
    [Fact]
    public void SameSourceIdentityDoesNotMergeDifferentOpaquePayloads()
    {
        const string secondOpaque = "{\"a\":0, \"z\": [1,2]}";
        var first = CompleteSource();
        var second = CompleteSource(secondOpaque);
        var carrier = Carrier(Compose(Placement("a", first), Placement("b", second), Placement("c", first)));
        var sources = carrier["sources"]!.AsArray();
        Assert.Equal(2, sources.Count);
        AssertSource(sources[0]!, Opaque);
        AssertSource(sources[1]!, secondOpaque);
        AssertPlacement(carrier["placements"]![0]!, "a", 0, 0, 0, 0);
        AssertPlacement(carrier["placements"]![1]!, "b", 1, 0, 1, 1);
        AssertPlacement(carrier["placements"]![2]!, "c", 0, 0, 2, 0);
        Assert.Equal(Opaque, first.ExtrasJson);
        Assert.Equal(secondOpaque, second.ExtrasJson);
    }

    /// <summary>Absent declarations remain explicit nulls rather than inferred or empty metadata.</summary>
    [Fact]
    public void NullDeclarationsRemainExplicitlyPresentAndNull()
    {
        var carrier = Carrier(Compose(Placement("p", Tiny())));
        var source = Assert.Single(carrier["sources"]!.AsArray())!.AsObject();
        Assert.Equal(7, source.Count);
        Assert.Equal("f", source["sourceFormat"]!.GetValue<string>());
        Assert.Equal("", source["sourceName"]!.GetValue<string>());
        Assert.True(source.ContainsKey("sourceIdentity"));
        Assert.Null(source["sourceIdentity"]);
        Assert.True(source.ContainsKey("sourceExtrasJson"));
        Assert.Null(source["sourceExtrasJson"]);
        Assert.True(source.ContainsKey("sourceProvenance"));
        Assert.Null(source["sourceProvenance"]);
        Assert.True(source.ContainsKey("sourceUnits"));
        Assert.Null(source["sourceUnits"]);
        Assert.True(source.ContainsKey("sourceBasis"));
        Assert.Null(source["sourceBasis"]);
        Assert.Equal(12, carrier["placements"]![0]!["ranges"]!.AsObject().Count);
    }

    /// <summary>Empty identity/evidence and an explicitly unknown basis remain distinct from absent declarations.</summary>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void EmptyStringsAndUnknownDirectionsAreNotReplacedWithNullOrGuessedAxes(string? evidence)
    {
        var model = new ModelDocument("f", "", [new SceneDefinition("", [0])],
            [new SceneNode("", Matrix4x4.Identity)], [], sourceIdentity: "", extrasJson: "{ }",
            units: new SceneUnits(.5, SceneValueProvenance.Unknown, evidence),
            sourceBasis: new SceneSourceBasis(null, null, evidence: evidence));
        var row = Assert.Single(Carrier(Compose(Placement("p", model)))["sources"]!.AsArray())!;
        Assert.Equal("", row["sourceIdentity"]!.GetValue<string>());
        Assert.Equal("{ }", row["sourceExtrasJson"]!.GetValue<string>());
        Assert.Equal(.5, row["sourceUnits"]!["metersPerUnit"]!.GetValue<double>());
        Assert.Equal("Unknown", row["sourceUnits"]!["provenance"]!.GetValue<string>());
        Assert.True(row["sourceUnits"]!.AsObject().ContainsKey("evidence"));
        Assert.Equal(evidence, row["sourceUnits"]!["evidence"]?.GetValue<string>());
        var basis = row["sourceBasis"]!.AsObject();
        Assert.Equal(7, basis.Count);
        Assert.True(basis.ContainsKey("up"));
        Assert.Null(basis["up"]);
        Assert.True(basis.ContainsKey("forward"));
        Assert.Null(basis["forward"]);
        Assert.True(basis.ContainsKey("right"));
        Assert.Null(basis["right"]);
        Assert.Equal("Unknown", basis["handedness"]!.GetValue<string>());
        Assert.Equal("Unknown", basis["provenance"]!.GetValue<string>());
        Assert.False(basis["normalizedByReader"]!.GetValue<bool>());
        Assert.True(basis.ContainsKey("evidence"));
        Assert.Equal(evidence, basis["evidence"]?.GetValue<string>());
    }

    /// <summary>The literal sum 73 plus 1,048,503 admits the exact inclusive UTF-16 boundary.</summary>
    [Fact]
    public void ExactCombinedSourceAndPlacementCharacterBoundaryIsAccepted()
    {
        var source = BoundarySource();
        var result = Compose(Placement("a", source));
        var row = Assert.Single(Carrier(result)["sources"]!.AsArray())!;
        Assert.Equal(new string('x', 1_048_503), row["sourceUnits"]!["evidence"]!.GetValue<string>());
        Assert.Equal(Digest, row["sourceProvenance"]!["sha256"]!.GetValue<string>());
        Assert.Equal("{ }", row["sourceExtrasJson"]!.GetValue<string>());
        Assert.Equal(new string('x', 1_048_503), source.Units!.Evidence);
    }

    /// <summary>Omitting any independently varied source field or placement identity from accounting admits these overflows.</summary>
    [Theory]
    [InlineData("format")]
    [InlineData("name")]
    [InlineData("identity")]
    [InlineData("extras")]
    [InlineData("path")]
    [InlineData("units")]
    [InlineData("basis")]
    [InlineData("placement")]
    public void OneAdditionalCharacterInAnyChargedFieldIsRejected(string field)
    {
        var source = BoundarySource(field);
        var identity = field == "placement" ? "aa" : "a";
        AssertTextLimit(() => Compose(Placement(identity, source)));
        Assert.Equal(field == "extras" ? "{  }" : "{ }", source.ExtrasJson);
    }

    /// <summary>Repeating a source cannot hide its own oversized declaration or the second placement's identity.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void RepetitionStillChargesEveryIdentityAndRejectsAnOversizedSingleSource(bool oversizedSource)
    {
        var source = BoundarySource(oversizedSource ? "units" : "");
        AssertTextLimit(() => Compose(Placement("a", source), Placement("b", source)));
    }

    /// <summary>Two equal-content object references each charge their source strings at the exact aggregate boundary.</summary>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void DistinctEqualSourcesDoNotEvadeAggregateCharacterLimit(int excess)
    {
        var first = Tiny(new string('x', 524_286));
        var second = Tiny(new string('x', 524_286 + excess));
        Assert.NotSame(first, second);
        // Two one-character format names + two one-character identities + both evidence strings.
        if (excess != 0)
        {
            AssertTextLimit(() => Compose(Placement("a", first), Placement("b", second)));
            return;
        }

        var sources = Carrier(Compose(Placement("a", first), Placement("b", second)))["sources"]!.AsArray();
        Assert.Equal(2, sources.Count);
        Assert.Equal(new string('x', 524_286), sources[0]!["sourceUnits"]!["evidence"]!.GetValue<string>());
        Assert.Equal(new string('x', 524_286), sources[1]!["sourceUnits"]!["evidence"]!.GetValue<string>());
    }

    /// <summary>Individually legal identities can jointly exhaust the same carrier budget without large source evidence.</summary>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void PlacementIdentitiesShareTheAggregateCharacterLimit(int excess)
    {
        var source = Tiny();
        var placements = Enumerable.Range(0, 256).Select(index => Placement(
            index.ToString("D4", CultureInfo.InvariantCulture) + new string('x', index == 255 ? 4091 + excess : 4092),
            source)).ToArray();
        // 255 * 4096 + 4095 identity characters + one source-format character = 1,048,576.
        if (excess != 0)
        {
            AssertTextLimit(() => Compose(placements));
            return;
        }

        var rows = Carrier(Compose(placements))["placements"]!.AsArray();
        Assert.Equal(256, rows.Count);
        for (var index = 0; index < 256; index++)
        {
            Assert.Equal(placements[index].Identity, rows[index]!["identity"]!.GetValue<string>());
            Assert.Equal(0, rows[index]!["source"]!.GetValue<int>());
        }
    }

    /// <summary>Both maximum-size tables coexist with exact text accounting and six-byte escaped source characters.</summary>
    [Fact]
    public void MaximumSourceAndPlacementTablesRetainEscapesWithinUnchangedOutputLimit()
    {
        // Per distinct source: 1+1+1+3+1+64+180+1 = 252 characters; each identity adds four.
        // 4096 * 256 = 1,048,576. Each U+0001 requires six JSON bytes, independently of carrier helpers.
        var evidence = new string('\u0001', 180);
        var placements = Enumerable.Range(0, 4096).Select(index => Placement(
            index.ToString("D4", CultureInfo.InvariantCulture), BoundarySource(evidence: evidence))).ToArray();
        var result = Compose(placements);
        var carrier = Carrier(result);
        var sources = carrier["sources"]!.AsArray();
        var rows = carrier["placements"]!.AsArray();
        Assert.Equal(4096, sources.Count);
        Assert.Equal(4096, rows.Count);
        for (var index = 0; index < 4096; index++)
        {
            Assert.Equal(evidence, sources[index]!["sourceUnits"]!["evidence"]!.GetValue<string>());
            Assert.Equal(Digest, sources[index]!["sourceProvenance"]!["sha256"]!.GetValue<string>());
            Assert.Equal(index, rows[index]!["source"]!.GetValue<int>());
            Assert.Equal(index.ToString("D4", CultureInfo.InvariantCulture),
                rows[index]!["identity"]!.GetValue<string>());
            Assert.Equal(index * 2, rows[index]!["ranges"]!["nodes"]![0]!.GetValue<int>());
        }

        Assert.Contains("\\u0001", result.Document.ExtrasJson!, StringComparison.Ordinal);
        Assert.InRange(Encoding.UTF8.GetByteCount(result.Document.ExtrasJson!), 1, 16 * 1024 * 1024);
        Assert.Equal(8192, result.Document.Nodes.Count);
        Assert.Equal(4097, result.Document.Scenes.Count);
        Assert.Equal(4096, ModelSceneComposer.MaximumPlacements);
        var extra = placements.Append(Placement("over-limit", Tiny())).ToArray();
        Assert.Equal("The composition exceeds its bounded row, reference, palette or native-state budget.",
            Assert.Throws<NotSupportedException>(() => Compose(extra)).Message);
    }

    /// <summary>Same-count reference, evidence, numeric and range corruptions are rejected by the literal comparison.</summary>
    [Theory]
    [InlineData("references")]
    [InlineData("evidence")]
    [InlineData("units")]
    [InlineData("range")]
    public void LiteralComparisonRejectsSameCountCorruption(string mutation)
    {
        var first = CompleteSource();
        var carrier = Carrier(Compose(Placement("a", first, 1), Placement("b", CompleteSource()),
            Placement("c", first, 1)));
        AssertInterleaved(carrier);
        var changed = carrier.DeepClone();
        switch (mutation)
        {
            case "references":
                changed["placements"]![1]!["source"] = 0;
                changed["placements"]![2]!["source"] = 1;
                break;
            case "evidence":
                changed["sources"]![1]!["sourceUnits"]!["evidence"] = new string('q', 1024);
                break;
            case "units":
                changed["sources"]![1]!["sourceUnits"]!["metersPerUnit"] = .5;
                break;
            case "range":
                changed["placements"]![2]!["ranges"]!["meshes"]![0] = 1;
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(mutation));
        }

        Assert.ThrowsAny<XunitException>(() => AssertInterleaved(changed));
        AssertInterleaved(carrier);
        AssertSourceUnchanged(first);
    }

    /// <summary>Pre-cancellation never enumerates placements or returns a partially composed document.</summary>
    [Fact]
    public void PreCancellationPreventsEnumerationAndPublication()
    {
        var source = CompleteSource();
        var enumerated = false;
        ModelCompositionResult? result = null;
        Assert.Throws<OperationCanceledException>(() => result = ModelSceneComposer.Compose("canceled", Placements(),
            new SceneUnits(1, SceneValueProvenance.Authored), cancellationToken: new CancellationToken(true)));
        Assert.Null(result);
        Assert.False(enumerated);
        AssertSourceUnchanged(source);

        // <summary>Marks enumeration as entered before yielding the captured source placement.</summary>
        // <returns>A single placement that a pre-canceled composition must never request.</returns>
        IEnumerable<ModelScenePlacement> Placements()
        {
            enumerated = true;
            yield return Placement("p", source);
        }
    }

    /// <summary>Cancellation during bounded enumeration disposes the producer and leaves all source declarations untouched.</summary>
    [Fact]
    public void EnumerationCancellationDisposesProducerWithoutPublication()
    {
        var source = CompleteSource();
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var disposed = false;
        var produced = 0;
        ModelCompositionResult? result = null;
        Assert.Throws<OperationCanceledException>(() => result = ModelSceneComposer.Compose("canceled", Placements(),
            new SceneUnits(1, SceneValueProvenance.Authored), cancellationToken: cancellation.Token));
        Assert.Null(result);
        Assert.True(disposed);
        Assert.Equal(2, produced);
        AssertSourceUnchanged(source);

        // <summary>Yields two counted placements with cancellation between them and records iterator cleanup in a finally block.</summary>
        // <returns>The placement sequence used to refuse publication during enumeration.</returns>
        IEnumerable<ModelScenePlacement> Placements()
        {
            try
            {
                produced++;
                yield return Placement("a", source);
                cancellation.Cancel();
                produced++;
                yield return Placement("b", source);
            }
            finally
            {
                disposed = true;
            }
        }
    }

    /// <summary>Extracts the actual public carrier without calling internal accounting or serialization helpers.</summary>
    private static JsonNode Carrier(ModelCompositionResult result)
    {
        return JsonNode.Parse(result.Document.ExtrasJson!)!["multitoolComposition"]!;
    }

    /// <summary>Composes supplied source references with explicit output declarations unrelated to source metadata.</summary>
    private static ModelCompositionResult Compose(params ModelScenePlacement[] placements)
    {
        return ModelSceneComposer.Compose("combined", placements, new SceneUnits(1, SceneValueProvenance.Authored),
            cancellationToken: TestContext.Current.CancellationToken);
    }

    /// <summary>Supplies an explicit identity, transform and original scene ordinal.</summary>
    private static ModelScenePlacement Placement(string identity, ModelDocument source, int scene = 0)
    {
        return new ModelScenePlacement(identity, source, Matrix4x4.Identity, scene);
    }

    /// <summary>Checks the specific metadata refusal rather than accepting unrelated structural or row-budget failures.</summary>
    private static void AssertTextLimit(Action action)
    {
        Assert.Equal(TextLimitMessage, Assert.Throws<NotSupportedException>(action).Message);
    }

    /// <summary>Checks exact A/B/A source assignment, complete declarations, selections and every original range.</summary>
    private static void AssertInterleaved(JsonNode carrier)
    {
        Assert.Equal(2, carrier["version"]!.GetValue<int>());
        var sources = carrier["sources"]!.AsArray();
        Assert.Equal(2, sources.Count);
        AssertSource(sources[0]!, Opaque);
        AssertSource(sources[1]!, Opaque);
        var rows = carrier["placements"]!.AsArray();
        Assert.Equal(3, rows.Count);
        AssertPlacement(rows[0]!, "a", 0, 1, 0, 0);
        AssertPlacement(rows[1]!, "b", 1, 0, 1, 1);
        AssertPlacement(rows[2]!, "c", 0, 1, 2, 0);
    }

    /// <summary>Compares original declarations against literals, including opaque text and non-unit nonorthogonal axes.</summary>
    private static void AssertSource(JsonNode row, string opaque)
    {
        Assert.Equal(7, row.AsObject().Count);
        Assert.Equal("fixture", row["sourceFormat"]!.GetValue<string>());
        Assert.Equal("same", row["sourceName"]!.GetValue<string>());
        Assert.Equal("same:identity", row["sourceIdentity"]!.GetValue<string>());
        Assert.Equal(opaque, row["sourceExtrasJson"]!.GetValue<string>());
        Assert.Equal(2, row["sourceProvenance"]!.AsObject().Count);
        Assert.Equal("level/source.fixture", row["sourceProvenance"]!["relativePath"]!.GetValue<string>());
        Assert.Equal(Digest, row["sourceProvenance"]!["sha256"]!.GetValue<string>());
        var units = row["sourceUnits"]!;
        Assert.Equal(3, units.AsObject().Count);
        Assert.Equal(.25, units["metersPerUnit"]!.GetValue<double>());
        Assert.Equal("ReverseEngineered", units["provenance"]!.GetValue<string>());
        Assert.Equal(new string('e', 1024), units["evidence"]!.GetValue<string>());
        var basis = row["sourceBasis"]!;
        Assert.Equal(7, basis.AsObject().Count);
        Assert.Equal([0f, 2f, 0f], basis["up"]!.AsArray().Select(value => value!.GetValue<float>()));
        Assert.Equal([1f, 0f, 3f], basis["forward"]!.AsArray().Select(value => value!.GetValue<float>()));
        Assert.Equal([-4f, 0f, 0f], basis["right"]!.AsArray().Select(value => value!.GetValue<float>()));
        Assert.Equal("LeftHanded", basis["handedness"]!.GetValue<string>());
        Assert.True(basis["normalizedByReader"]!.GetValue<bool>());
        Assert.Equal("Assumed", basis["provenance"]!.GetValue<string>());
        Assert.Equal(" basis\tproof\n", basis["evidence"]!.GetValue<string>());
    }

    /// <summary>Uses fixed source cardinalities and authored ordinal formulas, never production map offsets.</summary>
    private static void AssertPlacement(JsonNode row, string identity, int source, int scene, int ordinal, int resource)
    {
        Assert.Equal(4, row.AsObject().Count);
        Assert.Equal(identity, row["identity"]!.GetValue<string>());
        Assert.Equal(source, row["source"]!.GetValue<int>());
        Assert.Equal(scene, row["selectedScene"]!.GetValue<int>());
        var ranges = row["ranges"]!.AsObject();
        Assert.Equal(RangeNames, ranges.Select(pair => pair.Key));
        AssertRange(ranges, "nodes", ordinal * 4, 2);
        AssertRange(ranges, "meshes", resource, 1);
        AssertRange(ranges, "materials", resource, 1);
        AssertRange(ranges, "images", resource, 1);
        AssertRange(ranges, "palettes", resource, 1);
        AssertRange(ranges, "cameras", resource, 1);
        AssertRange(ranges, "samplers", resource, 1);
        AssertRange(ranges, "skins", ordinal, 1);
        AssertRange(ranges, "animations", ordinal, 1);
        AssertRange(ranges, "scenes", ordinal * 2 + 1, 2);
        AssertRange(ranges, "nativeStates", ordinal * 2, 2);
        AssertRange(ranges, "diagnostics", ordinal, 1);
    }

    /// <summary>Requires exact two-element ranges so altered counts or added domain values cannot pass.</summary>
    private static void AssertRange(JsonObject ranges, string name, int offset, int count)
    {
        Assert.Equal([offset, count], ranges[name]!.AsArray().Select(value => value!.GetValue<int>()));
    }

    /// <summary>Checks source-owned identity, opaque bytes, declarations and graph references after public operations.</summary>
    private static void AssertSourceUnchanged(ModelDocument source)
    {
        Assert.Equal(Opaque, source.ExtrasJson);
        Assert.Equal("same:identity", source.SourceIdentity);
        Assert.Equal(Digest, source.SourceProvenance!.Sha256);
        Assert.Equal(new string('e', 1024), source.Units!.Evidence);
        Assert.Equal(.25, source.Units.MetersPerUnit);
        Assert.Equal(new Vector3(0, 2, 0), source.SourceBasis!.Up);
        Assert.Equal(2, source.Nodes.Count);
        Assert.Null(source.Nodes[0].MeshIndex);
        Assert.Null(source.Nodes[0].SkinIndex);
        Assert.Equal(0, source.Nodes[1].MeshIndex);
        Assert.Equal(0, source.Nodes[1].SkinIndex);
        Assert.Equal([0], source.Scenes[0].RootNodeIndices);
        Assert.Equal([1], source.Scenes[1].RootNodeIndices);
        Assert.Equal([1], source.Skins[0].JointNodeIndices);
        Assert.Equal(1, source.Animations[0].TransformTracks[0].NodeIndex);
        Assert.Equal(new SceneElementRef(SceneElementKind.Node, 0), source.NativeStates[1].Target);
        Assert.Equal(new byte[] { 9, 8, 7 }, source.NativeStates[1].CopyRawContent());
        Assert.Equal("{\"sourceNode\":0}", source.NativeStates[1].PayloadJson);
    }

    /// <summary>Creates an independently owned one-node source with no hidden metadata characters.</summary>
    private static ModelDocument Tiny(string? evidence = null)
    {
        return new ModelDocument("f", "", [new SceneDefinition("", [0])],
            [new SceneNode("", Matrix4x4.Identity)], [],
            units: evidence is null ? null : new SceneUnits(1, SceneValueProvenance.Authored, evidence));
    }

    /// <summary>Supplies literal field lengths for the exact text boundary; each selected mutation adds one UTF-16 unit.</summary>
    private static ModelDocument BoundarySource(string extraField = "", string? evidence = null)
    {
        var unitEvidence = evidence ?? new string('x', 1_048_503);
        if (extraField == "units")
        {
            unitEvidence += "x";
        }

        return new ModelDocument(extraField == "format" ? "ff" : "f", extraField == "name" ? "nn" : "n",
            [new SceneDefinition("", [0])], [new SceneNode("", Matrix4x4.Identity)], [],
            sourceIdentity: extraField == "identity" ? "ss" : "s", extrasJson: extraField == "extras" ? "{  }" : "{ }",
            units: new SceneUnits(1, SceneValueProvenance.Authored, unitEvidence),
            sourceBasis: new SceneSourceBasis(null, null, evidence: extraField == "basis" ? "bb" : "b"))
        {
            SourceProvenance = new SceneSourceProvenance(extraField == "path" ? "pp" : "p", Digest)
        };
    }

    /// <summary>Authors all twelve nonempty range domains, two forest roots and two alternative scenes from literals.</summary>
    private static ModelDocument CompleteSource(string opaque = Opaque)
    {
        SceneVertex[] vertices =
        [
            new(Vector3.Zero, Vector3.UnitZ, Vector4.One, Vector2.Zero),
            new(Vector3.UnitX, Vector3.UnitZ, Vector4.One, Vector2.UnitX),
            new(Vector3.UnitY, Vector3.UnitZ, Vector4.One, Vector2.UnitY)
        ];
        var mesh = new SceneMesh("same", [
            new ScenePrimitive("same", vertices, [0, 1, 2], 0,
                skinInfluences: new SceneSkinInfluences(1, [0, 0, 0], [1, 1, 1]))
        ]);
        var image = new SceneImage("same", new SceneImageSource("IMG", new SceneTextureDescriptor(),
            new SceneImagePayload("IMG", [0]), paletteIndex: 0));
        var palette = new ScenePalette("same", ScenePaletteEncoding.Unknown, "fixture", null,
            [new ScenePaletteEntry(1, 2, 3, 4)], new ScenePaletteRule("literal", SceneValueProvenance.Authored));
        return new ModelDocument("fixture", "same",
            [new SceneDefinition("same", [0]), new SceneDefinition("same", [1])],
            [
                new SceneNode("same", Matrix4x4.Identity),
                new SceneNode("same", new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One),
                    meshIndex: 0, skinIndex: 0, cameraIndex: 0)
            ], [mesh],
            [new SceneMaterial("same", Vector4.One, new SceneTextureBinding(0, 0))], [image],
            [new SceneSampler(SceneTextureWrap.Repeat, SceneTextureWrap.Repeat)],
            [
                new SceneAnimation("same", [], transformTracks:
                    [new SceneTransformTrack(1, SceneTransformProperty.Translation, [0, 1], [0, 0, 0, 1, 2, 3])])
            ],
            sourceIdentity: "same:identity", extrasJson: opaque,
            skins: [new SceneSkin("same", [1], [Matrix4x4.Identity], 1)],
            diagnostics: [new SceneDiagnostic("fixture.notice", DocumentText.Raw("Original diagnostic."))],
            units: new SceneUnits(.25, SceneValueProvenance.ReverseEngineered, new string('e', 1024)),
            sourceBasis: new SceneSourceBasis(new Vector3(0, 2, 0), new Vector3(1, 0, 3), SceneHandedness.LeftHanded,
                true, SceneValueProvenance.Assumed, " basis\tproof\n", new Vector3(-4, 0, 0)),
            nativeStates:
            [
                new SceneNativeState(new SceneElementRef(SceneElementKind.Document), "fixture.document", 1,
                    "{\"sourceNode\":0}"),
                new SceneNativeState(new SceneElementRef(SceneElementKind.Node, 0), "fixture.node", 1,
                    "{\"sourceNode\":0}",
                    new SceneSourceLocation("same:identity", "node:0", 5, 3), new byte[] { 9, 8, 7 })
            ], palettes: [palette], cameras: [new SceneCamera("same", new ScenePerspectiveCamera(1, .1))])
        {
            SourceProvenance = new SceneSourceProvenance("level/source.fixture", Digest)
        };
    }
}
