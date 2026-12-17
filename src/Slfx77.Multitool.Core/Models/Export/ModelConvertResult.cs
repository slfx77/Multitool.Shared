namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Returns complete serial accounting and the actual report path while preserving all successful outputs.</summary>
public sealed class ModelConvertResult
{
    /// <summary>Retains private compact result snapshots after all item and report retirement completes.</summary>
    internal ModelConvertResult(ModelOutputPlan plan, List<ModelConversionItemResult> items, bool canceled,
        bool memoryStopped, TimeSpan elapsed, string? reportPath, string? reportFailure, string? observerFailure = null)
    {
        Plan = plan;
        Items = items.AsReadOnly();
        Canceled = canceled;
        MemoryStopped = memoryStopped;
        Elapsed = elapsed;
        ReportPath = reportPath;
        ReportFailure = reportFailure is null || reportFailure.Length <= 2048
            ? reportFailure
            : reportFailure[..2048] + " [truncated]";
        ObserverFailure = observerFailure is null || observerFailure.Length <= 2048
            ? observerFailure
            : observerFailure[..2048] + " [truncated]";
        ExitCode = ResolveExitCode();
    }

    /// <summary>The completed path/probe/dependency plan.</summary>
    public ModelOutputPlan Plan { get; }

    /// <summary>Every planned item in deterministic order, using compact summaries.</summary>
    public IReadOnlyList<ModelConversionItemResult> Items { get; }

    /// <summary>Whether caller cancellation stopped execution after planning.</summary>
    public bool Canceled { get; }

    /// <summary>Whether memory admission, observation or watchdog failure stopped the remaining batch.</summary>
    public bool MemoryStopped { get; }

    /// <summary>Total execution and retirement time after planning.</summary>
    public TimeSpan Elapsed { get; }

    /// <summary>The actually published report filename, or null.</summary>
    public string? ReportPath { get; }

    /// <summary>An explicit independent report failure, retaining successful model outputs.</summary>
    public string? ReportFailure { get; }

    /// <summary>A bounded presentation-callback failure; successful outputs and processing are retained.</summary>
    public string? ObserverFailure { get; }

    /// <summary>The shared CLI exit policy: success 0, item/report failure 1, global plan failure 2, cancellation 130.</summary>
    public int ExitCode { get; }

    /// <summary>Applies cancellation, global planning and per-item compatibility rules to the completed run.</summary>
    private int ResolveExitCode()
    {
        if (Canceled || Items.Any(result => result.Outcome == ModelItemOutcome.Canceled))
        {
            return 130;
        }

        if (!Plan.CanExecute)
        {
            return 2;
        }

        if (MemoryStopped || ReportFailure is not null || ObserverFailure is not null)
        {
            return 1;
        }

        foreach (var result in Items)
        {
            if (result.Outcome is ModelItemOutcome.Failed or ModelItemOutcome.NotAttempted ||
                result.CleanupFailure is not null)
            {
                return 1;
            }

            if (result.Item.Input.ExplicitlyNamed &&
                result.Outcome is ModelItemOutcome.NotAModel or ModelItemOutcome.Unsupported)
            {
                return 1;
            }
        }

        return 0;
    }
}
