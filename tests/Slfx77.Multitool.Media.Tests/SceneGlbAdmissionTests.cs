using System.Text.Json.Nodes;
using Slfx77.Multitool.Media.Models.Import;
using Xunit;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>Exercises malformed input, explicit unsupported behavior, budgets and cancellation before publication.</summary>
public sealed class SceneGlbAdmissionTests
{
    /// <summary>Missing required properties and duplicate JSON names are malformed, independent of parser exception types.</summary>
    [Fact]
    public void MissingRequiredPropertiesAndDuplicateMembersAreInvalidData()
    {
        var source = GlbImportFixture.Encode(GlbImportFixture.Scene());
        var missing = GlbImportFixture.Edit(source, root => root.Remove("asset"));
        Assert.Throws<InvalidDataException>(() => SceneGlbImporter.Read(missing, "missing", cancellationToken: TestContext.Current.CancellationToken));
        var duplicate = GlbImportFixture.ReplaceJson(source, "{\"asset\":{\"version\":\"2.0\",\"version\":\"2.0\"}}");
        Assert.Throws<InvalidDataException>(() => SceneGlbImporter.Read(duplicate, "duplicate", cancellationToken: TestContext.Current.CancellationToken));
        Assert.Throws<InvalidDataException>(() => SceneGlbImporter.Read(source.AsMemory(0, source.Length - 1), "truncated", cancellationToken: TestContext.Current.CancellationToken));
    }

    /// <summary>Unsupported optional extensions are rejected as well as required ones, rather than silently losing behavior.</summary>
    [Theory]
    [InlineData("extensionsUsed")]
    [InlineData("extensionsRequired")]
    public void UnknownExtensionIsAnExplicitCapabilityFailure(string list)
    {
        var bytes = GlbImportFixture.Edit(GlbImportFixture.Encode(GlbImportFixture.Scene()), root =>
            root[list] = new JsonArray("MULTITOOL_unknown_required"));
        var error = Assert.Throws<NotSupportedException>(() => SceneGlbImporter.Read(bytes, "extension", cancellationToken: TestContext.Current.CancellationToken));
        Assert.Contains("MULTITOOL_unknown_required", error.Message);
    }

    /// <summary>Even a fully qualified external URI is declined before the schema reader can request a resource.</summary>
    [Theory]
    [InlineData("file:///C:/not-accessed.bin")]
    [InlineData("https://invalid.example/not-accessed.bin")]
    [InlineData("../not-accessed.bin")]
    public void ExternalResourcesAreNeverResolved(string uri)
    {
        var bytes = GlbImportFixture.Edit(GlbImportFixture.Encode(GlbImportFixture.Scene()), root => root["buffers"]![0]!["uri"] = uri);
        Assert.Throws<NotSupportedException>(() => SceneGlbImporter.Read(bytes, "external", cancellationToken: TestContext.Current.CancellationToken));
    }

    /// <summary>Unsupported primitive topology and coordinate sets retain explicit failure paths.</summary>
    [Fact]
    public void NontriangleTopologyAndAdditionalUvSetsDoNotDisappear()
    {
        var source = GlbImportFixture.Encode(GlbImportFixture.Scene());
        var lines = GlbImportFixture.Edit(source, root => root["meshes"]![0]!["primitives"]![0]!["mode"] = 0);
        Assert.Throws<NotSupportedException>(() => SceneGlbImporter.Read(lines, "points", cancellationToken: TestContext.Current.CancellationToken));
        var extraUv = GlbImportFixture.Edit(source, root =>
        {
            var attributes = root["meshes"]![0]!["primitives"]![0]!["attributes"]!;
            attributes["TEXCOORD_1"] = attributes["TEXCOORD_0"]!.DeepClone();
        });
        Assert.Throws<NotSupportedException>(() => SceneGlbImporter.Read(extraUv, "uv", cancellationToken: TestContext.Current.CancellationToken));
    }

    /// <summary>Huge sparse/zero accessor declarations are stopped before allocating their claimed decoded data.</summary>
    [Fact]
    public void BudgetsAndCancellationStopImportWithoutReturningPartialScenes()
    {
        var bytes = GlbImportFixture.Encode(GlbImportFixture.Scene());
        Assert.Throws<InvalidDataException>(() => SceneGlbImporter.Read(bytes, "input", limits: new() { MaximumInputBytes = 20 }, cancellationToken: TestContext.Current.CancellationToken));
        Assert.Throws<InvalidDataException>(() => SceneGlbImporter.Read(bytes, "decoded", limits: new() { MaximumDecodedBytes = 64 }, cancellationToken: TestContext.Current.CancellationToken));
        var oversized = GlbImportFixture.Edit(bytes, root => root["accessors"]![0]!["count"] = int.MaxValue);
        Assert.Throws<InvalidDataException>(() => SceneGlbImporter.Read(oversized, "oversized", cancellationToken: TestContext.Current.CancellationToken));
        using var canceled = new CancellationTokenSource(); canceled.Cancel();
        Assert.Throws<OperationCanceledException>(() => SceneGlbImporter.Read(bytes, "canceled", cancellationToken: canceled.Token));
    }

    /// <summary>Authored duration metadata cannot silently fall back to keys when its declared value is invalid.</summary>
    [Theory]
    [InlineData("-1")]
    [InlineData("null")]
    [InlineData("\"2\"")]
    [InlineData("1e999")]
    public void MalformedAuthoredDurationIsInvalidData(string literal)
    {
        var bytes = GlbImportFixture.Edit(GlbImportFixture.Encode(SceneSampleTestScenes.Animated()), root =>
            root["animations"]![0]!["extras"]!["multitoolDurationSeconds"] = JsonNode.Parse(literal));
        var error = Assert.Throws<InvalidDataException>(() => SceneGlbImporter.Read(bytes, "duration",
            cancellationToken: TestContext.Current.CancellationToken));
        Assert.Contains("multitoolDurationSeconds", error.Message);
    }

    /// <summary>Duplicate authored duration declarations fail explicitly instead of choosing the last JSON value.</summary>
    [Theory]
    [InlineData(9)]
    [InlineData(2)]
    public void DuplicateDurationDeclarationsAreRejected(int secondDuration)
    {
        var bytes = GlbImportFixture.Encode(SceneSampleTestScenes.Animated());
        using var stream = new MemoryStream(bytes, writable: false);
        var json = Slfx77.Multitool.Core.Models.SceneJson.Serialize(
            JsonNode.Parse(SharpGLTF.Schema2.ReadContext.ReadJson(stream))!);
        const string first = "\"multitoolDurationSeconds\":9";
        Assert.Contains(first, json);
        var duplicate = json.Replace(first, first + ",\"multitoolDurationSeconds\":" +
            secondDuration.ToString(System.Globalization.CultureInfo.InvariantCulture), StringComparison.Ordinal);
        var input = GlbImportFixture.ReplaceJson(bytes, duplicate);
        var error = Assert.Throws<InvalidDataException>(() => SceneGlbImporter.Read(input, "duplicate-duration",
            cancellationToken: TestContext.Current.CancellationToken));
        Assert.Contains("multitoolDurationSeconds", error.Message);
    }
}
