namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Owns the complete metadata plan and preflight result before any model is converted.</summary>
/// <remarks>Input sources remain borrowed. Callers retain their original leases through execution and writer retirement.</remarks>
public sealed class ModelOutputPlan
{
    /// <summary>Retains the planner's private snapshots without exposing mutable lists.</summary>
    internal ModelOutputPlan(ModelOutputRequest request, List<ModelOutputItem> items, ModelReportPath? report,
        ModelWriterEnvironment? environment, List<ModelPlanIssue> errors, List<ModelPlanIssue> warnings)
    {
        Request = request;
        Items = items.AsReadOnly();
        Report = report;
        Environment = environment;
        Errors = errors.AsReadOnly();
        Warnings = warnings.AsReadOnly();
    }

    /// <summary>The exact request and common options analyzed by this plan.</summary>
    public ModelOutputRequest Request { get; }

    /// <summary>All retained candidates in ordinal path/occurrence order, excluding the directory output subtree.</summary>
    public IReadOnlyList<ModelOutputItem> Items { get; }

    /// <summary>The independent report publication plan, or null when not requested or invalid.</summary>
    public ModelReportPath? Report { get; }

    /// <summary>The selected writer's successful preflight environment, or null after a global plan failure.</summary>
    public ModelWriterEnvironment? Environment { get; }

    /// <summary>Global errors that prohibit all conversion, including otherwise ready items.</summary>
    public IReadOnlyList<ModelPlanIssue> Errors { get; }

    /// <summary>Observational warnings, including orphaned staging files retained during planning.</summary>
    public IReadOnlyList<ModelPlanIssue> Warnings { get; }

    /// <summary>Whether all global checks and writer preflight succeeded; individual failures remain separately reported.</summary>
    public bool CanExecute => Errors.Count == 0 && Environment is not null;
}
