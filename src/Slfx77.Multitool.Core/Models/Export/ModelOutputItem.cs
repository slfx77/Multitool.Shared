using Slfx77.Multitool.Core.Models.Sources;

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Retains one planned destination, content recognition, and any outcome established without conversion.</summary>
public sealed class ModelOutputItem
{
    /// <summary>Creates an immutable planned item without copying or disposing its borrowed input owner.</summary>
    internal ModelOutputItem(ModelInputItem input, string? outputPath, ModelSourceSelection? selection,
        ModelItemOutcome? outcome, string? reason, IReadOnlyList<string>? orphanedStages = null)
    {
        Input = input;
        OutputPath = outputPath;
        Selection = selection;
        Outcome = outcome;
        Reason = reason;
        OrphanedStages = orphanedStages ?? Array.Empty<string>();
    }

    /// <summary>The exact metadata mapping and borrowed source occurrence.</summary>
    public ModelInputItem Input { get; }

    /// <summary>The absolute destination, or null when its construction failed.</summary>
    public string? OutputPath { get; }

    /// <summary>The content probe selection, or null when skip/path policy avoided reading.</summary>
    public ModelSourceSelection? Selection { get; }

    /// <summary>A terminal planning outcome, or null for a recognized input awaiting conversion.</summary>
    public ModelItemOutcome? Outcome { get; }

    /// <summary>A current reason for a terminal outcome, or null for a ready item.</summary>
    public string? Reason { get; }

    /// <summary>Exact staging-pattern matches observed beside the output; planning never deletes them.</summary>
    public IReadOnlyList<string> OrphanedStages { get; }

    /// <summary>Whether recognition succeeded and execution may proceed if the entire plan admits execution.</summary>
    public bool IsReady => Outcome is null && OutputPath is not null &&
                           Selection?.Kind == ModelSourceSelectionKind.Supported;
}
