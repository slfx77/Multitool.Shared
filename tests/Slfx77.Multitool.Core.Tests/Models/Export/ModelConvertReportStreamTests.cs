// SPDX-License-Identifier: 0BSD

using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Core.Models.Sources;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Exercises borrowed detailed-report streams alongside real conversion outputs and optional report files.</summary>
public sealed class ModelConvertReportStreamTests : IDisposable
{
    private readonly string _directory = Path.GetFullPath(Path.Combine(Path.GetTempPath(),
        "multitool-model-report-stream-" + Guid.NewGuid().ToString("N")));

    /// <summary>Removes only this test instance's verified unique temporary directory.</summary>
    public void Dispose()
    {
        var relative = Path.GetRelativePath(Path.GetFullPath(Path.GetTempPath()), _directory);
        Assert.False(Path.IsPathRooted(relative));
        Assert.StartsWith("multitool-model-report-stream-", relative, StringComparison.Ordinal);
        Assert.DoesNotContain(Path.DirectorySeparatorChar.ToString(), relative, StringComparison.Ordinal);
        Assert.DoesNotContain(Path.AltDirectorySeparatorChar.ToString(), relative, StringComparison.Ordinal);
        if (Directory.Exists(_directory))
        {
            Directory.Delete(_directory, true);
        }
    }

    /// <summary>
    ///     Each item's complete report reaches the borrowed stream before the next full read, without requiring a report
    ///     pathname.
    /// </summary>
    [Fact]
    public async Task StreamOnlyWritesDetailedItemsProgressivelyAndStaysOpen()
    {
        await using var source = new ModelOutputTestSource();
        var inputs = new[] { Input(source, "a.nif"), Input(source, "b.nif") };
        using var report = new ModelReportTestStream();
        var observedFirstItem = false;
        var reader = new ModelConversionTestReader
        {
            OnRead = (item, context, token) =>
            {
                if (item.Reference.Path == "b.nif")
                {
                    Assert.True(report.WriteCount > 0);
                    var partial = Encoding.UTF8.GetString(report.ToArray());
                    Assert.Contains("Exact source occurrence retained.", partial, StringComparison.Ordinal);
                    Assert.Contains("block:2", partial, StringComparison.Ordinal);
                    Assert.ThrowsAny<JsonException>(() =>
                    {
                        using var unfinished = JsonDocument.Parse(partial);
                    });
                    observedFirstItem = true;
                }

                return ModelConversionTestReader.ReadModel(item, context, token);
            }
        };
        var request = Request(inputs, report);
        Assert.Same(report, request.ReportStream);
        var result = await Operation(reader, Writer()).ExecuteAsync(request, TestContext.Current.CancellationToken);

        Assert.True(observedFirstItem);
        Assert.Equal(0, result.ExitCode);
        Assert.Null(result.ReportPath);
        Assert.Null(result.ReportFailure);
        Assert.True(report.CanWrite);
        Assert.Equal(0, source.SourceDisposals);
        AssertConvertedOutputs(result, 2);
        using var json = JsonDocument.Parse(report.ToArray());
        AssertDetailedItems(json.RootElement, 2);
        Assert.False(json.RootElement.TryGetProperty("reportPath", out _));
        Assert.All(result.Items, item =>
        {
            Assert.Equal(3, item.Coverage!.Total);
            Assert.Equal(1, item.Fidelity!.Count(ModelFidelityOutcome.Exact));
        });
        report.WriteByte((byte)' ');
    }

    /// <summary>
    ///     File and stream destinations receive the same detailed JSON schema and values, apart from final elapsed
    ///     observations.
    /// </summary>
    [Fact]
    public async Task FileAndStreamReportsHaveEquivalentDetailedContent()
    {
        await using var source = new ModelOutputTestSource();
        var inputs = new[] { Input(source, "a.nif"), Input(source, "b.nif") };
        using var report = new ModelReportTestStream();
        var path = At("reports/conversion.json");
        var result = await Operation(new ModelConversionTestReader(), Writer())
            .ExecuteAsync(Request(inputs, report, path), TestContext.Current.CancellationToken);

        Assert.Equal(0, result.ExitCode);
        Assert.Null(result.ReportFailure);
        Assert.Equal(path, result.ReportPath);
        Assert.True(report.CanWrite);
        AssertConvertedOutputs(result, 2);
        var fileBytes = await File.ReadAllBytesAsync(path, TestContext.Current.CancellationToken);
        using var file = JsonDocument.Parse(fileBytes);
        using var stream = JsonDocument.Parse(report.ToArray());
        AssertDetailedItems(file.RootElement, 2);
        AssertDetailedItems(stream.RootElement, 2);
        Assert.True(JsonNode.DeepEquals(WithoutElapsed(fileBytes), WithoutElapsed(report.ToArray())));
    }

    /// <summary>
    ///     A stream failure during the second item preserves both converted files and the independently completed file
    ///     report.
    /// </summary>
    [Fact]
    public async Task FailedStreamDoesNotStopConversionOrHealthyFileReport()
    {
        await using var source = new ModelOutputTestSource();
        var inputs = new[] { Input(source, "a.nif"), Input(source, "b.nif") };
        using var report = new ModelReportTestStream();
        var writer = Writer();
        var publish = writer.OnWrite!;
        writer.OnWrite = async (request, token) =>
        {
            var converted = await publish(request, token);
            if (request.Plan.Document.Name == "b.nif")
            {
                report.FailWrites = true;
            }

            return converted;
        };
        var path = At("reports/conversion.json");
        var result = await Operation(new ModelConversionTestReader(), writer)
            .ExecuteAsync(Request(inputs, report, path), TestContext.Current.CancellationToken);

        Assert.Equal(1, result.ExitCode);
        Assert.Contains("The report destination failed.", result.ReportFailure, StringComparison.Ordinal);
        Assert.Equal(path, result.ReportPath);
        AssertConvertedOutputs(result, 2);
        Assert.True(report.CanWrite);
        Assert.True(report.WriteCount > 0);
        using var json = JsonDocument.Parse(await File.ReadAllBytesAsync(path, TestContext.Current.CancellationToken));
        AssertDetailedItems(json.RootElement, 2);
        Assert.Equal(1, json.RootElement.GetProperty("exitCode").GetInt32());
        Assert.Contains("The report destination failed.", json.RootElement.GetProperty("reportFailure").GetString(),
            StringComparison.Ordinal);
        report.FailWrites = false;
        report.WriteByte((byte)' ');
    }

    /// <summary>An unusable report-file parent does not prevent detailed streaming or successful model publication.</summary>
    [Fact]
    public async Task FailedFilePublicationDoesNotStopHealthyReportStream()
    {
        await using var source = new ModelOutputTestSource();
        var inputs = new[] { Input(source, "a.nif"), Input(source, "b.nif") };
        var writer = Writer();
        writer.OnPreflight = async (options, token) =>
        {
            // Report-path planning precedes dependency preflight; this models a later filesystem change.
            Directory.CreateDirectory(_directory);
            await File.WriteAllTextAsync(At("reports"), "Parent is a file.", token);
            return new ModelWriterContractTestEnvironment("glb", options);
        };
        using var report = new ModelReportTestStream();
        var result = await Operation(new ModelConversionTestReader(), writer).ExecuteAsync(
            Request(inputs, report, At("reports/conversion.json")),
            TestContext.Current.CancellationToken);

        Assert.Equal(1, result.ExitCode);
        Assert.NotNull(result.ReportFailure);
        Assert.Null(result.ReportPath);
        AssertConvertedOutputs(result, 2);
        Assert.True(report.CanWrite);
        using var json = JsonDocument.Parse(report.ToArray());
        AssertDetailedItems(json.RootElement, 2);
        Assert.Equal(1, json.RootElement.GetProperty("exitCode").GetInt32());
        Assert.False(string.IsNullOrEmpty(json.RootElement.GetProperty("reportFailure").GetString()));
        Assert.Equal("Parent is a file.",
            await File.ReadAllTextAsync(At("reports"), TestContext.Current.CancellationToken));
    }

    /// <summary>
    ///     Post-commit cancellation finalizes valid detailed JSON with converted and canceled terminal items using an
    ///     independent report lifetime.
    /// </summary>
    [Fact]
    public async Task CancellationPreservesPartialSuccessAndFinalizesBorrowedStream()
    {
        await using var source = new ModelOutputTestSource();
        var inputs = new[] { Input(source, "a.nif"), Input(source, "b.nif"), Input(source, "c.nif") };
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        using var report = new ModelReportTestStream();
        var reader = new ModelConversionTestReader();
        var writer = Writer();
        var publish = writer.OnWrite!;
        writer.OnWrite = async (request, token) =>
        {
            var converted = await publish(request, token);
            cancellation.Cancel();
            return converted;
        };
        var result = await Operation(reader, writer).ExecuteAsync(Request(inputs, report), cancellation.Token);

        Assert.Equal(130, result.ExitCode);
        Assert.True(result.Canceled);
        Assert.Null(result.ReportFailure);
        Assert.Null(result.ReportPath);
        Assert.Equal([ModelItemOutcome.Converted, ModelItemOutcome.Canceled, ModelItemOutcome.Canceled],
            result.Items.Select(static item => item.Outcome));
        Assert.Single(reader.Reads);
        Assert.Equal(1, writer.WriteCalls);
        Assert.True(File.Exists(At("output/a.glb")));
        Assert.False(File.Exists(At("output/b.glb")));
        Assert.False(File.Exists(At("output/c.glb")));
        Assert.True(report.CanWrite);
        using var json = JsonDocument.Parse(report.ToArray());
        var root = json.RootElement;
        Assert.True(root.GetProperty("canceled").GetBoolean());
        Assert.Equal(130, root.GetProperty("exitCode").GetInt32());
        Assert.Equal(1, root.GetProperty("totals").GetProperty("Converted").GetInt64());
        Assert.Equal(2, root.GetProperty("totals").GetProperty("Canceled").GetInt64());
        var items = root.GetProperty("items");
        Assert.Equal(3, items.GetArrayLength());
        Assert.Equal("Converted", items[0].GetProperty("outcome").GetString());
        Assert.Equal("Canceled", items[1].GetProperty("outcome").GetString());
        Assert.Equal("Canceled", items[2].GetProperty("outcome").GetString());
        Assert.Equal(3, items[0].GetProperty("coverage").GetProperty("total").GetInt32());
        Assert.Equal(JsonValueKind.Null, items[1].GetProperty("coverage").ValueKind);
        Assert.Equal(JsonValueKind.Null, items[2].GetProperty("fidelity").ValueKind);
        report.WriteByte((byte)' ');
    }

    /// <summary>A read-only stream reports its independent failure while conversion and the healthy report file complete.</summary>
    [Fact]
    public async Task ReadOnlyStreamFailurePreservesConversionAndHealthyFile()
    {
        await using var source = new ModelOutputTestSource();
        var input = Input(source, "a.nif");
        using var report = new MemoryStream(new byte[1], false);
        var path = At("reports/conversion.json");
        var result = await Operation(new ModelConversionTestReader(), Writer())
            .ExecuteAsync(Request([input], report, path), TestContext.Current.CancellationToken);
        Assert.Equal(1, result.ExitCode);
        Assert.NotNull(result.ReportFailure);
        Assert.Equal(path, result.ReportPath);
        AssertConvertedOutputs(result, 1);
        Assert.True(report.CanRead);
        Assert.Equal(0, report.Position);
        Assert.NotEmpty(source.Opened);
        Assert.Equal(0, source.SourceDisposals);
        using var json = JsonDocument.Parse(await File.ReadAllBytesAsync(path, TestContext.Current.CancellationToken));
        AssertDetailedItems(json.RootElement, 1);
        Assert.Equal(1, json.RootElement.GetProperty("exitCode").GetInt32());
    }

    /// <summary>Checks full source census and per-feature evidence rather than accepting compact summary-only JSON.</summary>
    /// <param name="root">One finalized report root.</param>
    /// <param name="count">The exact expected number of converted items.</param>
    private static void AssertDetailedItems(JsonElement root, int count)
    {
        Assert.Equal(1, root.GetProperty("version").GetInt32());
        var items = root.GetProperty("items");
        Assert.Equal(count, items.GetArrayLength());
        foreach (var item in items.EnumerateArray())
        {
            Assert.Equal("Converted", item.GetProperty("outcome").GetString());
            var coverage = item.GetProperty("coverage");
            Assert.Equal(3, coverage.GetProperty("total").GetInt32());
            Assert.Equal(["block:0", "block:1", "block:2"], coverage.GetProperty("elements").EnumerateArray()
                .Select(static element => element.GetProperty("identity").GetString()));
            Assert.Equal("Opaque extension retained verbatim.",
                coverage.GetProperty("classifications")[1].GetProperty("reason").GetString());
            Assert.Equal("The source record is malformed.",
                coverage.GetProperty("classifications")[2].GetProperty("reason").GetString());
            var feature = Assert.Single(item.GetProperty("fidelity").GetProperty("rows").EnumerateArray());
            Assert.Equal("source.identity", feature.GetProperty("featureId").GetString());
            Assert.Equal("Exact", feature.GetProperty("outcome").GetString());
            Assert.Equal("Exact source occurrence retained.", feature.GetProperty("description").GetString());
        }
    }

    /// <summary>Requires converted statuses to correspond to real nonempty published fixture outputs.</summary>
    /// <param name="result">The completed shared operation.</param>
    /// <param name="count">The number of expected successful publications.</param>
    private void AssertConvertedOutputs(ModelConvertResult result, int count)
    {
        Assert.Equal(count, result.Items.Count);
        foreach (var item in result.Items)
        {
            Assert.Equal(ModelItemOutcome.Converted, item.Outcome);
            var path = At("output/" + Path.GetFileNameWithoutExtension(item.Item.Input.RelativePath) + ".glb");
            Assert.Equal("converted report fixture", File.ReadAllText(path));
        }
    }

    /// <summary>Removes only elapsed observations when comparing independent report-finalization calls from one run.</summary>
    /// <param name="bytes">Complete report JSON in the existing detailed schema.</param>
    /// <returns>A parsed root retaining every field except root and per-item elapsed seconds.</returns>
    private static JsonNode WithoutElapsed(byte[] bytes)
    {
        var root = JsonNode.Parse(bytes)!.AsObject();
        root.Remove("elapsedSeconds");
        foreach (var item in root["items"]!.AsArray())
        {
            item!.AsObject().Remove("elapsedSeconds");
        }

        return root;
    }

    /// <summary>Creates one exact borrowed input with the existing source fixture's valid model signature.</summary>
    /// <param name="source">The caller-owned source, retained until the operation returns.</param>
    /// <param name="name">The selected relative filename.</param>
    /// <returns>The explicitly named model input.</returns>
    private ModelInputItem Input(ModelOutputTestSource source, string name)
    {
        return ModelInputItem.File(source.Add(name), At("input/" + name));
    }

    /// <summary>Combines a borrowed stream and optional report path with fresh per-item cache scopes.</summary>
    /// <param name="inputs">The captured serial input order.</param>
    /// <param name="report">The caller-owned report destination.</param>
    /// <param name="path">An independent optional file publication destination.</param>
    /// <returns>The operation request using an explicit small source estimate.</returns>
    private ModelConvertRequest Request(IEnumerable<ModelInputItem> inputs, Stream report, string? path = null)
    {
        return new ModelConvertRequest(new ModelOutputRequest(inputs, At("output"), reportPath: path),
            item => new ModelConversionTestCache(item.RelativePath, []),
            static item =>
                new ModelMemoryEstimate(item.Source.Entry.Length!.Value, 0, "Known fixture length; no companions."),
            reportStream: report);
    }

    /// <summary>Creates an executor using the existing reader/writer fixtures and a synthetic ample memory observation.</summary>
    /// <param name="reader">The source reader that records full reads and complete coverage.</param>
    /// <param name="writer">The fixture writer publishing actual small files.</param>
    /// <returns>A shared operation whose tests do not depend on the host's current memory pressure.</returns>
    private static ModelConvertOperation Operation(ModelConversionTestReader reader,
        ModelWriterContractTestWriter writer)
    {
        var writers = new ModelWriterRegistry([writer]);
        return new ModelConvertOperation(new ModelOutputPlanner(new ModelSourceRegistry([reader]), writers), writers,
            new ModelMemoryGate(static () =>
                new ModelMemorySample(128L * 1024 * 1024 * 1024, 32L * 1024 * 1024, 64L * 1024 * 1024)));
    }

    /// <summary>Publishes real fixture bytes and one complete source-identity fidelity row through the existing writer helper.</summary>
    /// <returns>An independent registered glb fixture writer, with no external process or codec.</returns>
    private static ModelWriterContractTestWriter Writer()
    {
        return new ModelWriterContractTestWriter
        {
            OnPlan = static (document, environment, options, token) => new ModelWriterContractTestPlan(document,
                environment, options,
                new ModelFidelityReport([
                    new ModelFidelityRow(new SceneElementRef(SceneElementKind.Document), "source.identity",
                        ModelFidelityOutcome.Exact,
                        "retained", "Exact source occurrence retained.")
                ], token), token),
            OnWrite = static async (request, token) =>
            {
                Directory.CreateDirectory(Path.GetDirectoryName(request.OutputPath)!);
                var bytes = "converted report fixture"u8.ToArray();
                await File.WriteAllBytesAsync(request.OutputPath, bytes, token);
                return new ModelWriteResult(ModelItemOutcome.Converted, request.OutputPath, bytes.Length,
                    request.Plan.Fidelity);
            }
        };
    }

    /// <summary>Maps a fixture-relative filename beneath the unique test-owned directory.</summary>
    /// <param name="relative">The test-controlled relative path.</param>
    /// <returns>The absolute fixture path.</returns>
    private string At(string relative)
    {
        return Path.GetFullPath(Path.Combine(_directory, relative.Replace('/', Path.DirectorySeparatorChar)));
    }
}
