// SPDX-License-Identifier: 0BSD

using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Text.Json.Nodes;
using SharpGLTF.Schema2;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Labels a refused Granny 2 clip proof as unverified diagnostic output for one internal test seam.</summary>
/// <remarks>
///     Only <see cref="ModelGlbWriter.UnverifiedGranny2Diagnostic" /> reaches this type, and product composition never
///     sets it. Rows created here are Degraded, quote the original refusal word for word and never record an observed
///     value within their limit, so no row can read as a passing bound. No allowance, limit or work budget changes.
///     The seam's rows are recognized by their exact reason codes: product rows such as
///     <c>material.blend-rendering-unverified</c> also end in "-unverified" and must never trigger a label.
/// </remarks>
internal static class ModelGltfUnverifiedDiagnostic
{
    /// <summary>The opening of every row description this seam creates.</summary>
    internal const string Prefix = "UNVERIFIED DIAGNOSTIC OUTPUT (internal test seam; not a product conversion)";

    /// <summary>The asset-level extras member that marks a diagnostic GLB as unverified.</summary>
    internal const string ExtrasName = "multitoolUnverifiedDiagnostic";

    /// <summary>The refused clip's output-position reason code.</summary>
    internal const string PositionReason = "granny2.animated-position-unverified";

    /// <summary>The refused clip's normal-direction reason code.</summary>
    internal const string NormalReason = "granny2.animated-normal-unverified";

    /// <summary>The refused clip's raw normal-length reason code.</summary>
    internal const string LengthReason = "granny2.animated-normal-length-unverified";

    private const string Opening = "UNVERIFIED DIAGNOSTIC OUTPUT: ";
    private const string DetailsMarker = " Refused admission point: ";
    private const string NotRecorded = "not recorded";
    private const string PositionUnit = "output-coordinate units";
    private const string NormalUnit = "degrees";

    // ModelFidelityRow rejects longer descriptions; this seam refuses to shorten a quoted refusal or label.
    private const int MaximumDescriptionCharacters = 8192;

    /// <summary>Whether a row was created by this seam, judged by its exact reason code only.</summary>
    /// <param name="row">Any resolved or planned fidelity row.</param>
    /// <returns>True only for the three refused-clip rows this seam creates.</returns>
    internal static bool IsUnverified(ModelFidelityRow row)
    {
        ArgumentNullException.ThrowIfNull(row);
        return row.ReasonCode is PositionReason or NormalReason or LengthReason;
    }

    /// <summary>Resolves one refused clip's three planned rows as unverified, quoting the refusal and its snapshot.</summary>
    /// <param name="clip">The original animation index whose geometry proof was refused.</param>
    /// <param name="failure">The original refusal, already carrying its hierarchy progress snapshot.</param>
    /// <param name="scale">The output scale applied to the fixed position allowance.</param>
    /// <returns>
    ///     Three Degraded rows in planned order, or null when the refusal cannot be quoted within the row text limit;
    ///     the caller then lets the original refusal propagate unchanged.
    /// </returns>
    /// <remarks>
    ///     Only the position row may record an observed value, the refused visited-vertex bound, and only when it is
    ///     finite and exceeds the limit. The visited-prefix direction and length values stay in the description: they
    ///     are not complete-clip bounds, and recording them could make a row read as within its limit.
    /// </remarks>
    internal static IReadOnlyList<ModelFidelityRow>? ClipRows(int clip, NotSupportedException failure, double scale)
    {
        ArgumentNullException.ThrowIfNull(failure);
        var progress = failure.Data[ModelGltfHierarchyProgress.DataKey] as IReadOnlyDictionary<string, object?>;
        var window = Read<float[]>(progress, "window") is { Length: 2 } pair ? pair : null;
        var limit = .0005 * scale;
        var declined = Number<double>(progress, "declinedPositionBound");
        double? refused = declined is { } position && double.IsFinite(position) && position > limit ? position : null;
        var opening = string.Concat(Prefix, ". ", ComposeStatement(clip, failure.Message, window, refused, limit),
            DetailsMarker, Details(progress, window, declined, limit));
        string[] descriptions =
        [
            opening + " " + (refused is null
                ? "No observed value is recorded: no visited-vertex position bound above the limit was recorded, and a lower visited-prefix value would not be a complete-clip bound."
                : "The observed value is that refused visited-vertex bound; it exceeds the limit and is not a complete-clip bound."),
            opening +
            " No observed value is recorded: a visited-prefix direction value is not a complete-clip bound and could read as within the limit.",
            opening +
            " No observed value is recorded: a visited-prefix raw normal length change is not a complete-clip bound."
        ];
        if (descriptions.Any(static description => description.Length > MaximumDescriptionCharacters))
        {
            return null;
        }

        var target = new SceneElementRef(SceneElementKind.Animation, clip);
        return
        [
            new ModelFidelityRow(target, "transform/granny2-animated-position", ModelFidelityOutcome.Degraded,
                PositionReason, descriptions[0], new ModelFidelityBounds(
                    "refused admission window: conservative output-position bound over visited vertices at one time point; complete clip not measured",
                    PositionUnit, limit, refused)),
            new ModelFidelityRow(target, "transform/granny2-animated-normal", ModelFidelityOutcome.Degraded,
                NormalReason, descriptions[1], new ModelFidelityBounds(
                    "refused admission window: normal direction not bounded; complete clip not measured",
                    NormalUnit, ModelGltfHierarchyDirections.MaximumDegrees)),
            new ModelFidelityRow(target, "transform/granny2-animated-normal-length", ModelFidelityOutcome.Degraded,
                LengthReason, descriptions[2], new ModelFidelityBounds(
                    "refused admission window: raw normal length change not bounded; complete clip not measured",
                    "length", 0))
        ];
    }

    /// <summary>Appends the refusal label to every other row once the seam has produced unverified rows.</summary>
    /// <param name="report">The resolved writer report.</param>
    /// <param name="token">Cancels row copying.</param>
    /// <returns>
    ///     The same instance when the report has no unverified rows; otherwise a copy in the same order whose other rows
    ///     keep their target, feature, outcome, reason code and bounds and carry the label after their description.
    /// </returns>
    /// <exception cref="InvalidDataException">An unverified row is malformed or a label exceeds the row text limit.</exception>
    internal static ModelFidelityReport Label(ModelFidelityReport report, CancellationToken token)
    {
        var statements = Statements(report, token);
        if (statements.Count == 0)
        {
            return report;
        }

        var suffix = " [" + Opening + string.Join("; ", statements) + "]";
        var rows = new List<ModelFidelityRow>(report.Rows.Count);
        foreach (var row in report.Rows)
        {
            token.ThrowIfCancellationRequested();
            if (IsUnverified(row))
            {
                rows.Add(row);
                continue;
            }

            if (row.Description.Length > MaximumDescriptionCharacters - suffix.Length)
            {
                throw new InvalidDataException(
                    "The unverified diagnostic label does not fit a fidelity row description.");
            }

            rows.Add(new ModelFidelityRow(row.Target, row.FeatureId, row.Outcome, row.ReasonCode,
                row.Description + suffix, row.Bounds));
        }

        return new ModelFidelityReport(rows, token);
    }

    /// <summary>States every refused clip proof for the writer result, or nothing for a verified report.</summary>
    /// <param name="report">A resolved, possibly labelled, writer report.</param>
    /// <param name="token">Cancels row inspection.</param>
    /// <returns>Null without unverified rows; otherwise text starting "UNVERIFIED DIAGNOSTIC OUTPUT: ".</returns>
    /// <exception cref="InvalidDataException">An unverified row has no refusal statement.</exception>
    internal static string? Reason(ModelFidelityReport report, CancellationToken token)
    {
        var statements = Statements(report, token);
        return statements.Count == 0
            ? null
            : Opening + "internal test seam output, not a product conversion. " + string.Join("; ", statements) +
              " No complete-clip bound exists for any refused clip; those published channels are unverified.";
    }

    /// <summary>Marks the unpublished graph's asset as unverified diagnostic output with every unverified row.</summary>
    /// <param name="model">The unpublished graph after all root carriers are applied.</param>
    /// <param name="report">The labelled report that the writer publishes.</param>
    /// <param name="token">Cancels row serialization before the asset is changed.</param>
    /// <remarks>The label is built from scalars only, without a reflection serializer. Existing asset extras are kept.</remarks>
    /// <exception cref="ArgumentException">The report has no unverified rows.</exception>
    /// <exception cref="InvalidDataException">The asset is missing or its extras cannot carry the label.</exception>
    internal static void Stamp(ModelRoot model, ModelFidelityReport report, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(model);
        var statement = Reason(report, token) ??
                        throw new ArgumentException("The report has no unverified diagnostic rows.", nameof(report));
        var asset = model.Asset ??
                    throw new InvalidDataException("The GLB has no asset object for the unverified diagnostic label.");
        var extras = asset.Extras switch
        {
            null => new JsonObject(),
            JsonObject existing when !existing.ContainsKey(ExtrasName) => (JsonObject)existing.DeepClone(),
            _ => throw new InvalidDataException("The GLB asset extras cannot carry the unverified diagnostic label.")
        };
        var rows = new JsonArray();
        foreach (var row in report.Rows)
        {
            token.ThrowIfCancellationRequested();
            if (!IsUnverified(row))
            {
                continue;
            }

            rows.Add(new JsonObject
            {
                ["target"] = new JsonObject
                {
                    ["kind"] = row.Target.Kind.ToString(), ["index"] = row.Target.Index,
                    ["primitiveIndex"] = row.Target.PrimitiveIndex, ["morphTargetIndex"] = row.Target.MorphTargetIndex
                },
                ["featureId"] = row.FeatureId, ["outcome"] = row.Outcome?.ToString(), ["reasonCode"] = row.ReasonCode,
                ["description"] = row.Description, ["domain"] = row.Bounds?.Domain, ["unit"] = row.Bounds?.Unit,
                ["maximumError"] = row.Bounds?.MaximumError, ["observedError"] = row.Bounds?.ObservedError
            });
        }

        extras[ExtrasName] = new JsonObject
        {
            ["verified"] = false, ["productOutput"] = false, ["writer"] = "glb", ["statement"] = statement,
            ["rows"] = rows
        };
        token.ThrowIfCancellationRequested();
        asset.Extras = extras;
    }

    /// <summary>Reads the refusal statement written between the fixed prefix and the refused admission point.</summary>
    /// <param name="row">A fidelity row.</param>
    /// <returns>The statement of an unverified row, or null for any other or malformed row.</returns>
    /// <remarks>
    ///     The statement ends at the last details marker. The details after it are fixed text and numbers only, so a
    ///     quoted refusal that happens to contain the marker text is still returned whole.
    /// </remarks>
    internal static string? Statement(ModelFidelityRow row)
    {
        ArgumentNullException.ThrowIfNull(row);
        var description = row.Description;
        var start = Prefix.Length + 2;
        var end = description.LastIndexOf(DetailsMarker, StringComparison.Ordinal);
        return IsUnverified(row) && description.StartsWith(Prefix + ". ", StringComparison.Ordinal) && end > start
            ? description[start..end]
            : null;
    }

    /// <summary>Collects each distinct refusal statement in report order.</summary>
    /// <param name="report">A resolved, possibly labelled, writer report.</param>
    /// <param name="token">Cancels row inspection.</param>
    /// <returns>One statement per refused clip, empty for a verified report.</returns>
    /// <exception cref="InvalidDataException">An unverified row has no refusal statement.</exception>
    private static List<string> Statements(ModelFidelityReport report, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(report);
        var statements = new List<string>();
        foreach (var row in report.Rows)
        {
            token.ThrowIfCancellationRequested();
            if (!IsUnverified(row))
            {
                continue;
            }

            var statement = Statement(row) ??
                            throw new InvalidDataException(
                                "An unverified Granny 2 diagnostic row has no refusal statement.");
            if (!statements.Contains(statement, StringComparer.Ordinal))
            {
                statements.Add(statement);
            }
        }

        return statements;
    }

    /// <summary>Names the refused clip, admission time and any refused position bound, then quotes the refusal.</summary>
    /// <param name="clip">The original animation index.</param>
    /// <param name="message">The refusal, quoted unchanged.</param>
    /// <param name="window">The refused admission window, or null before any window.</param>
    /// <param name="refused">The finite visited-vertex position bound above the limit, if any.</param>
    /// <param name="limit">The scaled fixed position allowance.</param>
    /// <returns>One fragment of the form: GLB proof refused at clip c, t=..., bound ... &gt; ...: "refusal".</returns>
    private static string ComposeStatement(int clip, string message, float[]? window, double? refused, double limit)
    {
        var bound = refused is { } value
            ? string.Create(CultureInfo.InvariantCulture, $"bound {value:R} > {limit:R}")
            : string.Create(CultureInfo.InvariantCulture, $"no visited-vertex position bound above {limit:R}");
        return string.Create(CultureInfo.InvariantCulture,
            $"GLB proof refused at clip {clip}, {Time(window)}, {bound}: \"{message}\"");
    }

    /// <summary>Formats the refused admission time as one instant or a closed interval.</summary>
    /// <param name="window">The refused admission window, or null before any window.</param>
    /// <returns>Invariant text with round-trip Float32 values.</returns>
    [SuppressMessage("Sonar", "S1244", Justification =
        "Only identical stored Float32 endpoints describe a singleton; nearby endpoints must remain an interval in the refusal label.")]
    private static string Time(float[]? window)
    {
        if (window is null)
        {
            return "no admission window";
        }

        return window[0].Equals(window[1])
            ? string.Create(CultureInfo.InvariantCulture, $"t={window[0]:R} s")
            : string.Create(CultureInfo.InvariantCulture, $"t=[{window[0]:R}, {window[1]:R}] s");
    }

    /// <summary>Copies the refused admission point, declined visited-prefix values, limits and channel state.</summary>
    /// <param name="progress">The attached snapshot, or null when none was recorded.</param>
    /// <param name="window">The refused admission window, or null before any window.</param>
    /// <param name="declined">The declined visited-prefix position value, if any.</param>
    /// <param name="limit">The scaled fixed position allowance.</param>
    /// <returns>Fixed text and invariant numbers only; no source text is copied.</returns>
    private static string Details(IReadOnlyDictionary<string, object?>? progress, float[]? window, double? declined,
        double limit)
    {
        var keys = Text(Number<int>(progress, "requestedKeys"));
        var channels = Number<int>(progress, "refinementPasses") switch
        {
            0 => string.Create(CultureInfo.InvariantCulture,
                $"Channels are the unrefined admission candidate ({keys} requested native keys not applied)."),
            { } passes => string.Create(CultureInfo.InvariantCulture,
                $"Channels are the candidate after {passes} completed refinement passes in this conversion; native keys requested by the refused pass were not applied ({keys} native keys requested in this conversion)."),
            null => "Channels are the candidate current at the refusal; its refinement counters were not recorded."
        };
        var interval = window is null
            ? "none"
            : string.Create(CultureInfo.InvariantCulture, $"[{window[0]:R}, {window[1]:R}] s");
        return string.Create(CultureInfo.InvariantCulture,
            $"window {interval}, node {Text(Number<int>(progress, "node"))}, primitive {Text(Number<int>(progress, "primitive"))}, vertex {Text(Number<int>(progress, "vertex"))}, stage {Read<string>(progress, "stage") ?? NotRecorded}; visited-vertex count {Text(Number<long>(progress, "visitedVertices"))} across all attempts. Declined values for the visited vertices at that point only: output position {Text(declined, "R")} (limit {limit:R} {PositionUnit}), normal direction {Text(Number<double>(progress, "declinedNormalDegrees"), "R")} {NormalUnit} (limit {ModelGltfHierarchyDirections.MaximumDegrees:R} {NormalUnit}), raw normal length change {Text(Number<double>(progress, "declinedRawNormalLengthChange"), "R")} (declared maximum 0). Later windows were not measured; no complete-clip bound exists. {channels}");
    }

    /// <summary>Reads one boxed snapshot value of an exact value type.</summary>
    /// <param name="progress">The attached snapshot, or null.</param>
    /// <param name="key">The snapshot field.</param>
    /// <returns>The value, or null when absent, null or of another type.</returns>
    private static T? Number<T>(IReadOnlyDictionary<string, object?>? progress, string key) where T : struct
    {
        return progress is not null && progress.TryGetValue(key, out var value) && value is T number ? number : null;
    }

    /// <summary>Reads one snapshot reference value of an exact type.</summary>
    /// <param name="progress">The attached snapshot, or null.</param>
    /// <param name="key">The snapshot field.</param>
    /// <returns>The value, or null when absent, null or of another type.</returns>
    private static T? Read<T>(IReadOnlyDictionary<string, object?>? progress, string key) where T : class
    {
        return progress is not null && progress.TryGetValue(key, out var value) ? value as T : null;
    }

    /// <summary>Formats an optional snapshot number invariantly.</summary>
    /// <param name="value">The number, or null when not recorded.</param>
    /// <param name="format">The numeric format, such as "R" for round-trip floating point.</param>
    /// <returns>Invariant text, or "not recorded".</returns>
    private static string Text<T>(T? value, string? format = null) where T : struct, IFormattable
    {
        return value?.ToString(format, CultureInfo.InvariantCulture) ?? NotRecorded;
    }
}
