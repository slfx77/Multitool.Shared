using System.Text.Json;

namespace Slfx77.Multitool.Media.Validation;

/// <summary>Parses Khronos glTF Validator reports strictly, treating every inconsistency as an infrastructure error.</summary>
/// <remarks>
///     The measured 2.0.0-dev.3.10 behavior this enforces: the report always carries the four counters, the messages
///     array and the truncated flag; each counter equals the number of messages of its severity, truncated or not; and
///     the process exits nonzero exactly when at least one error is reported. A report that breaks any of these did not
///     come from a working validator run, so it is refused instead of being read as a pass or a fail.
/// </remarks>
internal static class GltfValidationReportParser
{
    private const string ReportContext = "The glTF Validator report";
    private const string IssuesContext = "The glTF Validator report's issues";
    private const int MaximumDiagnosticCharacters = 4096;

    /// <summary>Parses one report and checks it against the process exit code.</summary>
    /// <param name="utf8Json">The complete stdout of a validator run with -o.</param>
    /// <param name="exitCode">The validator's exit code.</param>
    /// <param name="standardError">The validator's bounded stderr, retained on the report and quoted in errors.</param>
    /// <returns>The parsed report.</returns>
    /// <exception cref="InvalidDataException">The output is empty, malformed, incomplete or inconsistent.</exception>
    internal static GltfValidationReport Parse(ReadOnlySpan<byte> utf8Json, int exitCode, string standardError)
    {
        ArgumentNullException.ThrowIfNull(standardError);
        if (utf8Json.Trim(" \t\r\n"u8).IsEmpty)
        {
            throw new InvalidDataException(
                $"The glTF Validator exited with code {exitCode} without printing a report.{Diagnostic(standardError)}");
        }

        try
        {
            return ParseDocument(utf8Json, exitCode, standardError);
        }
        catch (InvalidDataException error)
        {
            throw new InvalidDataException(
                $"{error.Message} (validator exit code {exitCode}){Diagnostic(standardError)}", error);
        }
    }

    /// <summary>Reads the report envelope, its counters and every message.</summary>
    /// <param name="utf8Json">The nonblank report bytes.</param>
    /// <param name="exitCode">The validator's exit code.</param>
    /// <param name="standardError">The validator's bounded stderr.</param>
    /// <returns>The parsed report.</returns>
    /// <exception cref="InvalidDataException">The report is malformed, incomplete or inconsistent.</exception>
    private static GltfValidationReport ParseDocument(ReadOnlySpan<byte> utf8Json, int exitCode, string standardError)
    {
        using var document = GltfValidatorJson.Parse(utf8Json, ReportContext);
        var root = GltfValidatorJson.Object(document.RootElement, ReportContext);
        var validatorVersion = GltfValidatorJson.RequiredString(root, "validatorVersion", ReportContext);
        if (string.IsNullOrWhiteSpace(validatorVersion))
        {
            throw new InvalidDataException("The glTF Validator report has a blank validatorVersion.");
        }

        var issues = GltfValidatorJson.Object(
            GltfValidatorJson.Required(root, "issues", JsonValueKind.Object, ReportContext), IssuesContext);
        var numErrors = Counter(issues, "numErrors");
        var numWarnings = Counter(issues, "numWarnings");
        var numInfos = Counter(issues, "numInfos");
        var numHints = Counter(issues, "numHints");
        var messagesElement = GltfValidatorJson.Required(issues, "messages", JsonValueKind.Array, IssuesContext);
        var truncated = GltfValidatorJson.RequiredBoolean(issues, "truncated", IssuesContext);

        var messages = new List<GltfValidationMessage>(messagesElement.GetArrayLength());
        var counts = new int[4];
        foreach (var element in messagesElement.EnumerateArray())
        {
            var message = ParseMessage(element, messages.Count);
            counts[(int)message.Severity]++;
            messages.Add(message);
        }

        if (counts[0] != numErrors || counts[1] != numWarnings || counts[2] != numInfos || counts[3] != numHints)
        {
            throw new InvalidDataException(
                $"The glTF Validator report counts {numErrors}/{numWarnings}/{numInfos}/{numHints} errors/warnings/" +
                $"infos/hints but lists {counts[0]}/{counts[1]}/{counts[2]}/{counts[3]} messages.");
        }

        if (exitCode == 0 && numErrors > 0)
        {
            throw new InvalidDataException($"The glTF Validator exited with code 0 but reported {numErrors} error(s).");
        }

        if (exitCode != 0 && numErrors == 0)
        {
            throw new InvalidDataException($"The glTF Validator exited with code {exitCode} but reported no errors.");
        }

        return new GltfValidationReport(exitCode, numErrors, numWarnings, numInfos, numHints, truncated,
            messages.AsReadOnly(), validatorVersion, standardError);
    }

    /// <summary>Reads one required nonnegative 32-bit issue counter.</summary>
    /// <param name="issues">The issues object's properties.</param>
    /// <param name="name">The counter name.</param>
    /// <returns>The counter value.</returns>
    /// <exception cref="InvalidDataException">The counter is missing, not an integer, negative or too large.</exception>
    private static int Counter(Dictionary<string, JsonElement> issues, string name)
    {
        var value = GltfValidatorJson.RequiredInteger(issues, name, IssuesContext);
        if (value is < 0 or > int.MaxValue)
        {
            throw new InvalidDataException($"{IssuesContext} field '{name}' is out of range: {value}.");
        }

        return (int)value;
    }

    /// <summary>Reads one message: required code, severity and text, optional pointer and GLB byte offset.</summary>
    /// <param name="element">The message value.</param>
    /// <param name="index">Its position, used in error messages.</param>
    /// <returns>The parsed message.</returns>
    /// <exception cref="InvalidDataException">
    ///     A field is missing, of the wrong type, out of range or not readable as
    ///     Unicode text.
    /// </exception>
    private static GltfValidationMessage ParseMessage(JsonElement element, int index)
    {
        var context = $"glTF Validator report message {index}";
        var properties = GltfValidatorJson.Object(element, context);
        var code = GltfValidatorJson.RequiredString(properties, "code", context);
        if (string.IsNullOrWhiteSpace(code))
        {
            throw new InvalidDataException($"{context} has a blank code.");
        }

        var severity = GltfValidatorJson.RequiredInteger(properties, "severity", context);
        if (severity is < 0 or > 3)
        {
            throw new InvalidDataException($"{context} has severity {severity}; the report schema defines 0 to 3.");
        }

        var text = GltfValidatorJson.RequiredString(properties, "message", context);
        string? pointer = null;
        if (properties.TryGetValue("pointer", out var pointerElement))
        {
            pointer = GltfValidatorJson.StringValue(pointerElement, "pointer", context);
        }

        long? offset = null;
        if (properties.TryGetValue("offset", out var offsetElement))
        {
            offset = GltfValidatorJson.Integer(offsetElement, "offset", context);
            if (offset < 0)
            {
                throw new InvalidDataException($"{context} has a negative offset.");
            }
        }

        return new GltfValidationMessage(code, (GltfValidationSeverity)severity, text, pointer, offset);
    }

    /// <summary>Quotes a bounded excerpt of the validator's stderr for an error message.</summary>
    /// <param name="standardError">The validator's stderr.</param>
    /// <returns>An empty string, or a sentence carrying at most 4,096 characters of stderr.</returns>
    private static string Diagnostic(string standardError)
    {
        var text = standardError.Trim();
        if (text.Length == 0)
        {
            return string.Empty;
        }

        if (text.Length > MaximumDiagnosticCharacters)
        {
            text = text[..MaximumDiagnosticCharacters] + " [truncated]";
        }

        return " Validator stderr: " + text;
    }
}
