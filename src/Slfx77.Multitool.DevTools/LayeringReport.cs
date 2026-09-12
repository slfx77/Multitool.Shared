namespace Slfx77.Multitool.DevTools;

/// <summary>Contains a layering judgement together with the coverage that judgement actually had.</summary>
public sealed record LayeringReport
{
    /// <summary>Gets the artifact schema revision.</summary>
    public int SchemaVersion { get; init; } = 1;

    /// <summary>Gets whether the source inventory this judgement read was itself complete.</summary>
    public bool CompleteSourceInventory { get; init; }

    /// <summary>Gets the layer names in declared order, most general first.</summary>
    public string[] Layers { get; init; } = [];

    /// <summary>Gets configuration and classification problems that prevent a trustworthy judgement.</summary>
    public List<string> Issues { get; init; } = [];

    /// <summary>Gets every dependency that runs against the layering.</summary>
    public List<LayerViolation> Violations { get; init; } = [];

    /// <summary>Gets every scoped file and the layer that claimed it.</summary>
    public List<LayerAssignment> Files { get; init; } = [];

    /// <summary>Gets scoped files no layer claimed.</summary>
    public List<string> UnclassifiedFiles { get; init; } = [];

    /// <summary>Gets what this judgement could not see, stated as limits rather than left implicit.</summary>
    public List<string> Limitations { get; init; } = [];

    /// <summary>Gets how many edges were judged and how many were set aside, by reason.</summary>
    public Dictionary<string, int> EdgeCensus { get; init; } = [];

    /// <summary>Gets each recorded allowance and how much it permitted.</summary>
    public List<LayerAllowanceUse> AllowancesApplied { get; init; } = [];
}
