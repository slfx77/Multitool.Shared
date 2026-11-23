// SPDX-License-Identifier: 0BSD

using System.Globalization;
using System.Text;
using System.Text.Json;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Catalog;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Core.Models.Sources;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks invariant static catalog output, explicit unknown metadata and borrowed formatter destinations.</summary>
public sealed class ModelFormatFormatterTests
{
    /// <summary>Unknown units and missing metadata remain explicit without turning fallback arithmetic into a meter claim.</summary>
    [Fact]
    public void ReportsExactSchemaAndUnknownUnitsWithoutInventingMetadata()
    {
        var catalog = Catalog();
        var text = Text(catalog);
        using var json = JsonDocument.Parse(Json(catalog));
        var root = json.RootElement;
        Assert.Equal(["schema", "readers", "writers"], root.EnumerateObject().Select(property => property.Name));
        Assert.Equal("multitool.mesh-formats/1", root.GetProperty("schema").GetString());
        var readers = root.GetProperty("readers");
        Assert.Equal(2, readers.GetArrayLength());
        Assert.Equal("fixture.described", readers[0].GetProperty("formatId").GetString());
        Assert.True(readers[0].GetProperty("supportsInspectionWithoutPixelDecoding").GetBoolean());
        Assert.True(readers[0].GetProperty("metadataAvailable").GetBoolean());
        var metadata = readers[0].GetProperty("metadata");
        Assert.Equal("Format\nforged-header", metadata.GetProperty("displayName").GetString());
        Assert.Equal(["revision 1", "revision 2"],
            metadata.GetProperty("supportedVariants").EnumerateArray().Select(value => value.GetString()));
        Assert.Equal(1, metadata.GetProperty("defaultUnits").GetProperty("metersPerUnit").GetDouble());
        Assert.Equal("Unknown", metadata.GetProperty("defaultUnits").GetProperty("provenance").GetString());
        Assert.Equal(JsonValueKind.Null, metadata.GetProperty("defaultUnits").GetProperty("evidence").ValueKind);
        Assert.Equal("Use source evidence before establishing scale.", metadata.GetProperty("unitPolicy").GetString());
        var rule = Assert.Single(metadata.GetProperty("admissionRules").EnumerateArray());
        Assert.Equal("revision/check", rule.GetProperty("id").GetString());
        Assert.Equal("Known revision\nwith supported layout.", rule.GetProperty("condition").GetString());
        Assert.Equal("Read only implemented layouts.", rule.GetProperty("handling").GetString());
        Assert.False(readers[1].GetProperty("metadataAvailable").GetBoolean());
        Assert.Equal(JsonValueKind.Null, readers[1].GetProperty("metadata").ValueKind);
        Assert.False(readers[1].GetProperty("supportsInspectionWithoutPixelDecoding").GetBoolean());
        var writers = root.GetProperty("writers");
        Assert.Equal(["blend", "glb"],
            writers.EnumerateArray().Select(writer => writer.GetProperty("format").GetString()));
        Assert.True(writers[0].GetProperty("supportsResolvedFidelity").GetBoolean());
        Assert.False(writers[1].GetProperty("supportsResolvedFidelity").GetBoolean());
        Assert.False(writers[1].GetProperty("metadataAvailable").GetBoolean());
        Assert.Equal(JsonValueKind.Null, writers[1].GetProperty("metadata").ValueKind);
        Assert.Contains("  units: Unknown", text, StringComparison.Ordinal);
        Assert.Contains("  unitProvenance: Unknown", text, StringComparison.Ordinal);
        Assert.Contains("  metadata: unavailable", text, StringComparison.Ordinal);
        Assert.DoesNotContain("1 meters per source unit", text, StringComparison.Ordinal);
        Assert.DoesNotContain("\nforged-header", text, StringComparison.Ordinal);
        Assert.DoesNotContain("\nwith supported layout.", text, StringComparison.Ordinal);
    }

    /// <summary>Decimal output and machine fields remain invariant while the application's display culture changes.</summary>
    [Fact]
    public void FormattingRemainsInvariantUnderCommaDecimalCulture()
    {
        var catalog = Catalog(new SceneUnits(.125, SceneValueProvenance.Authored, "Source scale field."));
        var previous = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("en-US");
            var expectedText = Text(catalog);
            var expectedJson = Json(catalog);
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("fr-FR");
            Assert.Equal(expectedText, Text(catalog));
            Assert.Equal(expectedJson, Json(catalog));
            Assert.Contains("0.125 meters per source unit", Text(catalog), StringComparison.Ordinal);
            using var json = JsonDocument.Parse(expectedJson);
            Assert.Equal(.125, json.RootElement.GetProperty("readers")[0].GetProperty("metadata")
                .GetProperty("defaultUnits").GetProperty("metersPerUnit").GetDouble());
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
        }
    }

    /// <summary>Text and JSON writers remain caller-owned, and JSON output can occupy one element of a larger document.</summary>
    [Fact]
    public void BorrowedDestinationsRemainOpenAndJsonCanBeEmbedded()
    {
        var catalog = Catalog();
        using var text = new StringWriter(CultureInfo.InvariantCulture);
        ModelFormatTextFormatter.Write(text, catalog, TestContext.Current.CancellationToken);
        text.Write("tail");
        Assert.EndsWith("tail", text.ToString(), StringComparison.Ordinal);
        using var stream = new MemoryStream();
        using var writer = new Utf8JsonWriter(stream);
        writer.WriteStartArray();
        ModelFormatJsonFormatter.Write(writer, catalog, TestContext.Current.CancellationToken);
        writer.WriteNullValue();
        writer.WriteEndArray();
        writer.Flush();
        using var json = JsonDocument.Parse(stream.ToArray());
        Assert.Equal(2, json.RootElement.GetArrayLength());
        Assert.Equal("multitool.mesh-formats/1", json.RootElement[0].GetProperty("schema").GetString());
        Assert.Equal(JsonValueKind.Null, json.RootElement[1].ValueKind);
        Assert.True(stream.CanWrite);
    }

    /// <summary>Already-requested cancellation leaves both borrowed destinations unchanged and preserves the caller token.</summary>
    [Fact]
    public void CanceledFormattingDoesNotStartOutput()
    {
        var catalog = Catalog();
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        cancellation.Cancel();
        using var text = new StringWriter(CultureInfo.InvariantCulture);
        using var stream = new MemoryStream();
        using var writer = new Utf8JsonWriter(stream);
        var textFailure =
            Assert.ThrowsAny<OperationCanceledException>(() =>
                ModelFormatTextFormatter.Write(text, catalog, cancellation.Token));
        var jsonFailure = Assert.ThrowsAny<OperationCanceledException>(() =>
            ModelFormatJsonFormatter.Write(writer, catalog, cancellation.Token));
        Assert.Equal(cancellation.Token, textFailure.CancellationToken);
        Assert.Equal(cancellation.Token, jsonFailure.CancellationToken);
        Assert.Equal("", text.ToString());
        Assert.Equal(0, stream.Length);
    }

    /// <summary>Destination failures propagate directly and leave the immutable catalog usable for another output.</summary>
    [Fact]
    public void OutputFailuresPropagateWithoutChangingCatalog()
    {
        var catalog = Catalog();
        var expected = Json(catalog);
        using var jsonStream = new ModelReportTestStream { FailWrites = true };
        using var jsonWriter = new Utf8JsonWriter(jsonStream);
        try
        {
            Assert.Throws<IOException>(() =>
                ModelFormatJsonFormatter.Write(jsonWriter, catalog, TestContext.Current.CancellationToken));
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
            Assert.Throws<IOException>(() =>
                ModelFormatTextFormatter.Write(textWriter, catalog, TestContext.Current.CancellationToken));
        }
        finally
        {
            textStream.FailWrites = false;
        }

        Assert.Equal(expected, Json(catalog));
    }

    /// <summary>Creates a small mixed catalog with authored text and optional explicit unit evidence.</summary>
    /// <param name="units">Default reader units; null preserves unknown physical scale.</param>
    /// <returns>A complete owned catalog with both described and undescribed registrations.</returns>
    private static ModelFormatCatalog Catalog(SceneUnits? units = null)
    {
        var metadata = new ModelSourceFormatMetadata("Format\nforged-header", ["revision 1", "revision 2"],
            units ?? SceneUnits.Unknown,
            "Use source evidence before establishing scale.",
            [
                new ModelStaticAdmissionRule("revision/check", "Known revision\nwith supported layout.",
                    "Read only implemented layouts.")
            ]);
        return ModelFormatCatalog.Capture(new ModelSourceRegistry(
                [
                    new ModelCatalogTestReader("fixture.described", metadata),
                    new ModelOutputTestReader("fixture.unknown")
                ],
                TestContext.Current.CancellationToken), new ModelWriterRegistry(
                [new ModelCatalogTestWriter("blend"), new ModelWriterContractTestWriter()]),
            TestContext.Current.CancellationToken);
    }

    /// <summary>Formats exact catalog text into a caller-owned in-memory writer.</summary>
    /// <param name="catalog">The immutable static catalog.</param>
    /// <returns>The complete invariant formatted text.</returns>
    private static string Text(ModelFormatCatalog catalog)
    {
        using var writer = new StringWriter(CultureInfo.CurrentCulture);
        ModelFormatTextFormatter.Write(writer, catalog, TestContext.Current.CancellationToken);
        return writer.ToString();
    }

    /// <summary>Formats one complete catalog object into bounded fixture memory.</summary>
    /// <param name="catalog">The immutable static catalog.</param>
    /// <returns>The exact compact UTF-8 JSON bytes.</returns>
    private static byte[] Json(ModelFormatCatalog catalog)
    {
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream))
        {
            ModelFormatJsonFormatter.Write(writer, catalog, TestContext.Current.CancellationToken);
        }

        return stream.ToArray();
    }
}
