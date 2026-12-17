using System.Globalization;
using Slfx77.Multitool.Core.Localization;

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Writes invariant conversion accounting without retaining documents or depending on a CLI framework.</summary>
public static class ModelConvertTextFormatter
{
    private const int MaximumDiagnosticCharacters = 4096;
    private const int MaximumIdentityCharacters = 32768;

    /// <summary>Writes outcome totals, writer fidelity, unsuccessful item identities and independent run failures.</summary>
    /// <param name="destination">The borrowed text writer; this method neither flushes nor closes it.</param>
    /// <param name="result">The completed serial conversion result, including the actually published report path.</param>
    /// <param name="cancellationToken">Stops formatting between items and within long diagnostics.</param>
    /// <exception cref="ArgumentNullException">The writer or result is null.</exception>
    /// <exception cref="OperationCanceledException">Formatting is canceled; already written text remains available.</exception>
    /// <exception cref="IOException">The destination cannot accept further output.</exception>
    /// <exception cref="ObjectDisposedException">The destination has been closed by its owner.</exception>
    /// <remarks>
    ///     Each batch selects one writer. Fidelity counts include all retained admission results, including
    ///     failed writes, and explicitly distinguish items without fidelity evidence. Time uses total hours without
    ///     wrapping after a day. Diagnostics and identities are escaped so embedded control characters cannot add lines.
    /// </remarks>
    public static void Write(TextWriter destination, ModelConvertResult result,
        CancellationToken cancellationToken = default)
    {
        Write(destination, result, SharedStrings.Create(CultureInfo.InvariantCulture), cancellationToken);
    }

    /// <summary>Writes unchanged invariant accounting and resolves retained source warnings through the supplied catalog.</summary>
    /// <param name="destination">The borrowed writer, never flushed or closed here.</param>
    /// <param name="result">Completed accounting and bounded immutable source warning expressions.</param>
    /// <param name="catalog">The display catalog used only for deferred source warning text.</param>
    /// <param name="cancellationToken">Cancels between rows and during escaped text output.</param>
    /// <remarks>
    ///     Codes and resolved messages use the existing escaped, bounded diagnostic output policy.
    ///     Catalog resolution is external work; oversized resolved output is visibly truncated. Warnings do not alter
    ///     outcome, summary or exit-code fields. The explicit token avoids ambiguity with the existing three-argument
    ///     overload.
    /// </remarks>
    public static void Write(TextWriter destination, ModelConvertResult result, IStringCatalog catalog,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(destination);
        ArgumentNullException.ThrowIfNull(result);
        ArgumentNullException.ThrowIfNull(catalog);
        cancellationToken.ThrowIfCancellationRequested();
        Span<long> outcomes = stackalloc long[7];
        Span<long> fidelity = stackalloc long[6];
        outcomes.Clear();
        fidelity.Clear();
        long pending = 0;
        long evaluated = 0;
        foreach (var item in result.Items)
        {
            cancellationToken.ThrowIfCancellationRequested();
            outcomes[(int)item.Outcome]++;
            if (item.Fidelity is not { } summary)
            {
                continue;
            }

            evaluated++;
            pending += summary.Pending;
            for (var index = 0; index < fidelity.Length; index++)
            {
                fidelity[index] += summary.Count((ModelFidelityOutcome)index);
            }
        }

        WriteSummary(destination, result, outcomes);
        WriteFidelity(destination, result, fidelity, pending, evaluated);
        foreach (var issue in result.Plan.Errors)
        {
            WriteIssue(destination, result.Plan, "plan error", issue, cancellationToken);
        }

        foreach (var issue in result.Plan.Warnings)
        {
            WriteIssue(destination, result.Plan, "plan warning", issue, cancellationToken);
        }

        foreach (var item in result.Items)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (item.Outcome != ModelItemOutcome.Converted)
            {
                destination.Write(item.Outcome.ToString());
                destination.Write(": ");
                WriteIdentity(destination, item.Item, cancellationToken);
                destination.Write(" | ");
                ModelTextOutput.Write(destination, item.Reason ?? "No reason supplied", MaximumDiagnosticCharacters,
                    cancellationToken);
                destination.WriteLine();
            }

            if (item.CleanupFailure is { } failure)
            {
                destination.Write("cleanup failure: ");
                WriteIdentity(destination, item.Item, cancellationToken);
                destination.Write(" | ");
                ModelTextOutput.Write(destination, failure, MaximumDiagnosticCharacters, cancellationToken);
                destination.WriteLine();
            }

            WriteSourceDiagnostics(destination, item, catalog, cancellationToken);
        }

        if (result.Canceled)
        {
            destination.WriteLine("canceled: true");
        }

        if (result.MemoryStopped)
        {
            destination.WriteLine("memory stopped: true");
        }

        if (result.ReportPath is { } report)
        {
            WriteField(destination, "report", report, MaximumIdentityCharacters, cancellationToken);
        }

        if (result.ReportFailure is { } reportFailure)
        {
            WriteField(destination, "report failure", reportFailure, MaximumDiagnosticCharacters, cancellationToken);
        }

        if (result.ObserverFailure is { } observerFailure)
        {
            WriteField(destination, "observer failure", observerFailure, MaximumDiagnosticCharacters,
                cancellationToken);
        }

        cancellationToken.ThrowIfCancellationRequested();
        destination.WriteLine(FormattableString.Invariant($"exit code: {result.ExitCode}"));
    }

    /// <summary>Shows retained warnings for every outcome, including committed conversions, and exposes all omitted rows.</summary>
    private static void WriteSourceDiagnostics(TextWriter destination, ModelConversionItemResult item,
        IStringCatalog catalog, CancellationToken cancellationToken)
    {
        foreach (var diagnostic in item.SourceDiagnostics)
        {
            cancellationToken.ThrowIfCancellationRequested();
            destination.Write("source warning [");
            ModelTextOutput.Write(destination, diagnostic.Code, ModelSourceDiagnosticSnapshot.MaximumCodeCharacters,
                cancellationToken);
            destination.Write("]: ");
            WriteIdentity(destination, item.Item, cancellationToken);
            destination.Write(" | ");
            ModelTextOutput.Write(destination, diagnostic.Message.Resolve(catalog), MaximumDiagnosticCharacters,
                cancellationToken);
            destination.WriteLine();
        }

        if (item.OmittedSourceDiagnosticCount == 0)
        {
            return;
        }

        cancellationToken.ThrowIfCancellationRequested();
        destination.Write("source warnings omitted: ");
        WriteIdentity(destination, item.Item, cancellationToken);
        destination.WriteLine(string.Create(CultureInfo.InvariantCulture,
            $" | {item.OmittedSourceDiagnosticCount} (bounded diagnostic snapshot)"));
    }

    /// <summary>Writes every outcome count, adding separate interruption counts instead of classifying them as failures.</summary>
    /// <param name="destination">The borrowed output writer.</param>
    /// <param name="result">The run whose elapsed time and cancellation flag are reported.</param>
    /// <param name="counts">Counts indexed by the complete item-outcome enumeration.</param>
    private static void WriteSummary(TextWriter destination, ModelConvertResult result, ReadOnlySpan<long> counts)
    {
        var notModels = counts[(int)ModelItemOutcome.NotAModel];
        var unsupported = counts[(int)ModelItemOutcome.Unsupported];
        destination.Write(FormattableString.Invariant(
            $"Converted {counts[(int)ModelItemOutcome.Converted]}, skipped {counts[(int)ModelItemOutcome.Skipped]} (exist), not converted {notModels + unsupported} ({notModels} not models, {unsupported} unsupported), failed {counts[(int)ModelItemOutcome.Failed]}"));
        if (counts[(int)ModelItemOutcome.NotAttempted] != 0)
        {
            destination.Write(
                FormattableString.Invariant($", not attempted {counts[(int)ModelItemOutcome.NotAttempted]}"));
        }

        if (counts[(int)ModelItemOutcome.Canceled] != 0 || result.Canceled)
        {
            destination.Write(FormattableString.Invariant($", canceled {counts[(int)ModelItemOutcome.Canceled]}"));
        }

        var seconds = result.Elapsed.Ticks / TimeSpan.TicksPerSecond;
        destination.WriteLine(
            FormattableString.Invariant($" in {seconds / 3600:00}:{seconds / 60 % 60:00}:{seconds % 60:00}"));
    }

    /// <summary>Writes compact totals for the selected writer and identifies missing admission evidence.</summary>
    /// <param name="destination">The borrowed output writer.</param>
    /// <param name="result">The batch's writer identity and item count.</param>
    /// <param name="counts">Established fidelity counts indexed by outcome.</param>
    /// <param name="pending">Feature instances without an established classification.</param>
    /// <param name="evaluated">Items carrying a fidelity summary, even when their subsequent write failed.</param>
    private static void WriteFidelity(TextWriter destination, ModelConvertResult result, ReadOnlySpan<long> counts,
        long pending, long evaluated)
    {
        destination.Write("fidelity: ");
        destination.Write(result.Plan.Request.Options.Format);
        if (evaluated == 0)
        {
            destination.WriteLine(FormattableString.Invariant($" not evaluated ({result.Items.Count} items)"));
            return;
        }

        for (var index = 0; index < counts.Length; index++)
        {
            destination.Write(index == 0 ? " " : ", ");
            destination.Write(((ModelFidelityOutcome)index).ToString().ToLowerInvariant());
            destination.Write(' ');
            destination.Write(counts[index].ToString(CultureInfo.InvariantCulture));
        }

        destination.WriteLine(FormattableString.Invariant(
            $", pending {pending} ({evaluated} items evaluated, {result.Items.Count - evaluated} not evaluated)"));
    }

    /// <summary>Writes one planning diagnostic with its reason code and any valid planned-item identity.</summary>
    /// <param name="destination">The borrowed output writer.</param>
    /// <param name="plan">The source of the diagnostic's optional item index.</param>
    /// <param name="label">The constant severity label.</param>
    /// <param name="issue">The bounded or adapter-supplied planning diagnostic.</param>
    /// <param name="cancellationToken">Stops writing a long diagnostic.</param>
    private static void WriteIssue(TextWriter destination, ModelOutputPlan plan, string label, ModelPlanIssue issue,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        destination.Write(label);
        destination.Write(" [");
        ModelTextOutput.Write(destination, issue.Code, MaximumDiagnosticCharacters, cancellationToken);
        destination.Write("]: ");
        if (issue.ItemIndex is { } index && index >= 0 && index < plan.Items.Count)
        {
            WriteIdentity(destination, plan.Items[index], cancellationToken);
            destination.Write(" | ");
        }

        ModelTextOutput.Write(destination, issue.Message, MaximumDiagnosticCharacters, cancellationToken);
        destination.WriteLine();
    }

    /// <summary>Writes the original relative path and an explicit occurrence token, preserving duplicate-name distinctions.</summary>
    /// <param name="destination">The borrowed output writer.</param>
    /// <param name="item">The original planned input.</param>
    /// <param name="cancellationToken">Stops writing a long identity.</param>
    private static void WriteIdentity(TextWriter destination, ModelOutputItem item, CancellationToken cancellationToken)
    {
        ModelTextOutput.Write(destination, item.Input.RelativePath, MaximumIdentityCharacters, cancellationToken);
        destination.Write(" [occurrence: ");
        ModelTextOutput.Write(destination, item.Input.Source.Reference.OccurrenceId ?? "none",
            MaximumIdentityCharacters, cancellationToken);
        destination.Write(']');
    }

    /// <summary>Writes a labeled value as exactly one physical output line.</summary>
    /// <param name="destination">The borrowed output writer.</param>
    /// <param name="label">The constant field label.</param>
    /// <param name="value">The untrusted path or diagnostic text.</param>
    /// <param name="maximumCharacters">The maximum number of source characters retained before an explicit truncation marker.</param>
    /// <param name="cancellationToken">Stops writing a long value.</param>
    private static void WriteField(TextWriter destination, string label, string value, int maximumCharacters,
        CancellationToken cancellationToken)
    {
        destination.Write(label);
        destination.Write(": ");
        ModelTextOutput.Write(destination, value, maximumCharacters, cancellationToken);
        destination.WriteLine();
    }
}
