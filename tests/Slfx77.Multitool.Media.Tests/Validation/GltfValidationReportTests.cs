using System.Text;
using System.Text.Json.Nodes;
using System.Text.Unicode;
using Slfx77.Multitool.Media.Validation;
using Xunit;

namespace Slfx77.Multitool.Media.Tests.Validation;

/// <summary>Pins strict report parsing and caller-owned policy against canned reports shaped like 2.0.0-dev.3.10 output.</summary>
public sealed class GltfValidationReportTests
{
    /// <summary>Two skinned-mesh warnings and one empty-node info, as the validator prints them with -o.</summary>
    private const string WarningReport = """
                                         {
                                             "uri": "asset.glb",
                                             "mimeType": "model/gltf-binary",
                                             "validatorVersion": "2.0.0-dev.3.10",
                                             "issues": {
                                                 "numErrors": 0,
                                                 "numWarnings": 2,
                                                 "numInfos": 1,
                                                 "numHints": 0,
                                                 "messages": [
                                                     {
                                                         "code": "NODE_SKINNED_MESH_NON_ROOT",
                                                         "message": "Node with a skinned mesh is not root. Parent transforms will not affect a skinned mesh.",
                                                         "severity": 1,
                                                         "pointer": "/nodes/2"
                                                     },
                                                     {
                                                         "code": "NODE_SKINNED_MESH_NON_ROOT",
                                                         "message": "Node with a skinned mesh is not root. Parent transforms will not affect a skinned mesh.",
                                                         "severity": 1,
                                                         "pointer": "/nodes/3"
                                                     },
                                                     {
                                                         "code": "NODE_EMPTY",
                                                         "message": "Empty node encountered.",
                                                         "severity": 2,
                                                         "pointer": "/nodes/4"
                                                     }
                                                 ],
                                                 "truncated": false
                                             },
                                             "info": { "version": "2.0", "totalTriangleCount": 1 }
                                         }
                                         """;

    /// <summary>The measured report for a GLB truncated inside its JSON chunk.</summary>
    private const string ErrorReport = """
                                       {
                                           "uri": "bad.glb",
                                           "mimeType": "model/gltf-binary",
                                           "validatorVersion": "2.0.0-dev.3.10",
                                           "issues": {
                                               "numErrors": 1,
                                               "numWarnings": 0,
                                               "numInfos": 0,
                                               "numHints": 0,
                                               "messages": [
                                                   {
                                                       "code": "GLB_UNEXPECTED_END_OF_CHUNK_DATA",
                                                       "message": "Unexpected end of chunk data.",
                                                       "severity": 0,
                                                       "offset": 40
                                                   }
                                               ],
                                               "truncated": false
                                           }
                                       }
                                       """;

    private static readonly string[] ExpectedCodes =
        ["NODE_SKINNED_MESH_NON_ROOT", "NODE_SKINNED_MESH_NON_ROOT", "NODE_EMPTY"];

    private static readonly GltfValidationSeverity[] ExpectedSeverities =
        [GltfValidationSeverity.Warning, GltfValidationSeverity.Warning, GltfValidationSeverity.Information];

    private static readonly string[] ExpectedPointers = ["/nodes/2", "/nodes/3", "/nodes/4"];
    private static readonly string[] ExpectedUnicodePointers = ["/nodes/2", "/nodes/\u00E4\u20AC", "/nodes/\U0001F600"];

    /// <summary>Counts, codes, severities and pointers are read exactly, and each policy decides for itself.</summary>
    [Fact]
    public void WarningReportParsesAndPolicyDecides()
    {
        var report =
            KhronosGltfValidator.ParseReport(Encoding.UTF8.GetBytes(WarningReport), 0, "Errors: 0, Warnings: 2");
        Assert.Equal(0, report.ExitCode);
        Assert.Equal((0, 2, 1, 0), (report.NumErrors, report.NumWarnings, report.NumInfos, report.NumHints));
        Assert.False(report.Truncated);
        Assert.Equal("2.0.0-dev.3.10", report.ValidatorVersion);
        Assert.Equal("Errors: 0, Warnings: 2", report.StandardError);
        Assert.Equal(
            ExpectedCodes,
            report.Messages.Select(message => message.Code));
        Assert.Equal(
            ExpectedSeverities,
            report.Messages.Select(message => message.Severity));
        Assert.Equal(ExpectedPointers, report.Messages.Select(message => message.Pointer));
        Assert.All(report.Messages, message => Assert.Null(message.Offset));
        Assert.Equal("Empty node encountered.", report.Messages[2].Message);
        Assert.True(report.Passes(GltfValidationPolicy.ErrorsFail));
        Assert.False(report.Passes(GltfValidationPolicy.ErrorsAndWarningsFail));
    }

    /// <summary>An error report is a result, not an exception; a GLB issue carries an offset instead of a pointer.</summary>
    [Fact]
    public void ErrorReportFailsBothPolicies()
    {
        var report = KhronosGltfValidator.ParseReport(Encoding.UTF8.GetBytes(ErrorReport), 1, string.Empty);
        Assert.Equal(1, report.NumErrors);
        var message = Assert.Single(report.Messages);
        Assert.Equal(new GltfValidationMessage("GLB_UNEXPECTED_END_OF_CHUNK_DATA", GltfValidationSeverity.Error,
            "Unexpected end of chunk data.", null, 40), message);
        Assert.False(report.Passes(GltfValidationPolicy.ErrorsFail));
        Assert.False(report.Passes(GltfValidationPolicy.ErrorsAndWarningsFail));
    }

    /// <summary>A clean report passes both policies, and a UTF-8 byte order mark is tolerated.</summary>
    [Fact]
    public void CleanReportPassesBothPolicies()
    {
        var clean = Mutate(WarningReport, issues =>
        {
            issues["numWarnings"] = 0;
            issues["numInfos"] = 0;
            issues["messages"] = new JsonArray();
        });
        var report = KhronosGltfValidator.ParseReport([0xEF, 0xBB, 0xBF, .. clean], 0, string.Empty);
        Assert.Empty(report.Messages);
        Assert.True(report.Passes(GltfValidationPolicy.ErrorsFail));
        Assert.True(report.Passes(GltfValidationPolicy.ErrorsAndWarningsFail));
    }

    /// <summary>Infos, hints and truncation are reported only; they never fail a policy.</summary>
    [Fact]
    public void InfosHintsAndTruncationNeverFailAPolicy()
    {
        var report = KhronosGltfValidator.ParseReport(Mutate(WarningReport, issues =>
        {
            issues["numWarnings"] = 0;
            issues["numHints"] = 1;
            issues["truncated"] = true;
            issues["messages"] = new JsonArray(
                JsonNode.Parse(
                    """{"code":"NODE_EMPTY","message":"Empty node encountered.","severity":2,"pointer":"/nodes/4"}"""),
                JsonNode.Parse(
                    """{"code":"BUFFER_VIEW_TARGET_MISSING","message":"target","severity":3,"pointer":"/meshes/0"}"""));
        }), 0, string.Empty);
        Assert.True(report.Truncated);
        Assert.True(report.Passes(GltfValidationPolicy.ErrorsAndWarningsFail));
    }

    /// <summary>Each missing counter is an infrastructure error.</summary>
    /// <param name="counter">The removed counter.</param>
    [Theory]
    [InlineData("numErrors")]
    [InlineData("numWarnings")]
    [InlineData("numInfos")]
    [InlineData("numHints")]
    public void MissingCounterThrows(string counter)
    {
        AssertRefused(Mutate(WarningReport, issues => issues.Remove(counter)), 0);
    }

    /// <summary>A counter must be a nonnegative integer written as one.</summary>
    /// <param name="value">The replacement JSON value for numWarnings.</param>
    [Theory]
    [InlineData("2.0")]
    [InlineData("2.5")]
    [InlineData("2e0")]
    [InlineData("\"2\"")]
    [InlineData("true")]
    [InlineData("null")]
    [InlineData("-2")]
    [InlineData("4294967298")]
    public void NonIntegerCounterThrows(string value)
    {
        AssertRefused(Mutate(WarningReport, issues => issues["numWarnings"] = JsonNode.Parse(value)), 0);
    }

    /// <summary>A missing or mistyped messages array is an infrastructure error.</summary>
    /// <param name="replacement">The replacement JSON value, or null to remove the field.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("{}")]
    [InlineData("null")]
    public void MissingMessagesThrows(string? replacement)
    {
        AssertRefused(Mutate(WarningReport, issues =>
        {
            if (replacement is null)
            {
                issues.Remove("messages");
            }
            else
            {
                issues["messages"] = JsonNode.Parse(replacement);
            }
        }), 0);
    }

    /// <summary>A missing or mistyped truncated flag is an infrastructure error.</summary>
    /// <param name="replacement">The replacement JSON value, or null to remove the field.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("0")]
    [InlineData("\"false\"")]
    public void MissingTruncatedFlagThrows(string? replacement)
    {
        AssertRefused(Mutate(WarningReport, issues =>
        {
            if (replacement is null)
            {
                issues.Remove("truncated");
            }
            else
            {
                issues["truncated"] = JsonNode.Parse(replacement);
            }
        }), 0);
    }

    /// <summary>Exit code zero with a reported error is an infrastructure error.</summary>
    [Fact]
    public void ExitZeroWithErrorsThrows()
    {
        AssertRefused(Encoding.UTF8.GetBytes(ErrorReport), 0);
    }

    /// <summary>A nonzero exit with no reported error is an infrastructure error, not a validation failure.</summary>
    /// <param name="exitCode">The nonzero exit code.</param>
    [Theory]
    [InlineData(1)]
    [InlineData(-1)]
    [InlineData(255)]
    public void NonzeroExitWithoutErrorsThrows(int exitCode)
    {
        AssertRefused(Encoding.UTF8.GetBytes(WarningReport), exitCode);
    }

    /// <summary>No report at all, as when the validator rejects its input, names the exit code and stderr.</summary>
    [Fact]
    public void EmptyOutputThrowsWithTheDiagnostics()
    {
        var error = Assert.Throws<InvalidDataException>(() => KhronosGltfValidator.ParseReport(" \r\n"u8, 1,
            "C:\\temp\\input.bin cannot be loaded - unknown file extension."));
        Assert.Contains("code 1", error.Message, StringComparison.Ordinal);
        Assert.Contains("unknown file extension", error.Message, StringComparison.Ordinal);
    }

    /// <summary>Counters must agree with the messages of each severity, as the validator always writes them.</summary>
    [Fact]
    public void CounterDisagreeingWithMessagesThrows()
    {
        AssertRefused(Mutate(WarningReport, issues => issues["numInfos"] = 2), 0);
    }

    /// <summary>Malformed documents, repeated properties and malformed messages are refused.</summary>
    /// <param name="replace">Text in the canned report to replace.</param>
    /// <param name="with">The replacement text.</param>
    [Theory]
    [InlineData("\"truncated\": false", "\"truncated\": false,")]
    [InlineData("\"numHints\": 0,", "\"numHints\": 0, \"numHints\": 0,")]
    [InlineData("\"severity\": 2,", "\"severity\": 4,")]
    [InlineData("\"severity\": 2,", "\"severity\": \"2\",")]
    [InlineData("\"code\": \"NODE_EMPTY\",", "")]
    [InlineData("\"message\": \"Empty node encountered.\",", "")]
    [InlineData("\"pointer\": \"/nodes/4\"", "\"pointer\": 4")]
    [InlineData("\"validatorVersion\": \"2.0.0-dev.3.10\",", "")]
    [InlineData("\"info\": { \"version\": \"2.0\", \"totalTriangleCount\": 1 }", "\"info\": {} } {")]
    public void MalformedReportThrows(string replace, string with)
    {
        Assert.Contains(replace, WarningReport, StringComparison.Ordinal);
        AssertRefused(Encoding.UTF8.GetBytes(WarningReport.Replace(replace, with, StringComparison.Ordinal)), 0);
    }

    /// <summary>
    ///     A report that is not UTF-8, as a validator writing a legacy code page would print it, is refused as an
    ///     infrastructure error wherever the stray byte sits, while the same text encoded as UTF-8 parses.
    /// </summary>
    /// <param name="replace">ASCII text in the canned report to replace.</param>
    /// <param name="with">The replacement, carrying one non-ASCII character that Latin-1 writes as one byte.</param>
    /// <remarks>
    ///     The cases cover a pointer and a code the parser reads, a message property name it only enumerates,
    ///     and a value it never reads; before the whole-document check the first three escaped as
    ///     InvalidOperationException and the last one parsed.
    /// </remarks>
    [Theory]
    [InlineData("\"/nodes/4\"", "\"/nodes/\u00E4\"")]
    [InlineData("\"NODE_EMPTY\"", "\"NODE_\u00C4MPTY\"")]
    [InlineData("\"pointer\": \"/nodes/4\"", "\"pointer\": \"/nodes/4\", \"n\u00E4me\": 1")]
    [InlineData("\"version\": \"2.0\"", "\"version\": \"2.0\u00E4\"")]
    public void ReportThatIsNotUtf8Throws(string replace, string with)
    {
        Assert.True(Ascii.IsValid(WarningReport), "The canned report must be ASCII so Latin-1 differs at the edit.");
        Assert.Contains(replace, WarningReport, StringComparison.Ordinal);
        var edited = WarningReport.Replace(replace, with, StringComparison.Ordinal);
        var control = KhronosGltfValidator.ParseReport(Encoding.UTF8.GetBytes(edited), 0, string.Empty);
        Assert.Equal(3, control.Messages.Count);
        var latin1 = Encoding.Latin1.GetBytes(edited);
        Assert.False(Utf8.IsValid(latin1));
        var error =
            Assert.Throws<InvalidDataException>(() => KhronosGltfValidator.ParseReport(latin1, 0, "stderr text"));
        Assert.Contains("not valid UTF-8", error.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     An escaped lone UTF-16 surrogate, which no string can carry, is refused as an infrastructure error
    ///     in a field or property name the parser reads.
    /// </summary>
    /// <param name="replace">Text in the canned report to replace.</param>
    /// <param name="with">The replacement, carrying a JSON escape of a lone surrogate.</param>
    /// <remarks>
    ///     The document is ASCII and therefore valid UTF-8, so only the read can catch these; unwrapped, each
    ///     escaped as InvalidOperationException.
    /// </remarks>
    [Theory]
    [InlineData("\"/nodes/4\"", "\"/nodes/\\ud800\"")]
    [InlineData("\"/nodes/4\"", "\"/nodes/\\udc00x\"")]
    [InlineData("\"NODE_EMPTY\"", "\"NODE_\\ud800\"")]
    [InlineData("\"Empty node encountered.\"", "\"Empty \\udfff node.\"")]
    [InlineData("\"pointer\": \"/nodes/4\"", "\"pointer\": \"/nodes/4\", \"\\ud800\": 1")]
    [InlineData("\"validatorVersion\"", "\"validator\\ud800\": 1, \"validatorVersion\"")]
    public void LoneSurrogateEscapeThrows(string replace, string with)
    {
        Assert.Contains(replace, WarningReport, StringComparison.Ordinal);
        var bytes = Encoding.UTF8.GetBytes(WarningReport.Replace(replace, with, StringComparison.Ordinal));
        Assert.True(Utf8.IsValid(bytes));
        var error = Assert.Throws<InvalidDataException>(() =>
            KhronosGltfValidator.ParseReport(bytes, 0, "stderr text"));
        Assert.Contains("not valid Unicode", error.Message, StringComparison.Ordinal);
    }

    /// <summary>Non-ASCII text, written raw or as an escaped surrogate pair, is read exactly.</summary>
    [Fact]
    public void NonAsciiTextIsReadExactly()
    {
        var report = KhronosGltfValidator.ParseReport(Encoding.UTF8.GetBytes(WarningReport
            .Replace("\"/nodes/3\"", "\"/nodes/\u00E4\u20AC\"", StringComparison.Ordinal)
            .Replace("\"/nodes/4\"", "\"/nodes/\\ud83d\\ude00\"", StringComparison.Ordinal)), 0, string.Empty);
        Assert.Equal(ExpectedUnicodePointers,
            report.Messages.Select(message => message.Pointer));
    }

    /// <summary>A policy outside the defined values is rejected rather than treated as passing.</summary>
    [Fact]
    public void UndefinedPolicyIsRejected()
    {
        var report = KhronosGltfValidator.ParseReport(Encoding.UTF8.GetBytes(WarningReport), 0, string.Empty);
        Assert.Throws<ArgumentOutOfRangeException>(() => report.Passes((GltfValidationPolicy)99));
    }

    /// <summary>Applies an edit to the canned report's issues object and re-serializes it.</summary>
    /// <param name="report">The canned report.</param>
    /// <param name="edit">The edit.</param>
    /// <returns>The edited UTF-8 report.</returns>
    private static byte[] Mutate(string report, Action<JsonObject> edit)
    {
        var root = JsonNode.Parse(report)!.AsObject();
        edit(root["issues"]!.AsObject());
        return Encoding.UTF8.GetBytes(root.ToJsonString());
    }

    /// <summary>Asserts that a report is refused as an infrastructure error.</summary>
    /// <param name="report">The UTF-8 report.</param>
    /// <param name="exitCode">The exit code to pair it with.</param>
    private static void AssertRefused(byte[] report, int exitCode)
    {
        Assert.Throws<InvalidDataException>(() => KhronosGltfValidator.ParseReport(report, exitCode, "stderr text"));
    }
}
