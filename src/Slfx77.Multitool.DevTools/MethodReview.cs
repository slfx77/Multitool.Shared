namespace Slfx77.Multitool.DevTools;

/// <summary>Preserves review provenance and assumptions; blank entries are unreviewed.</summary>
public sealed record MethodReview
{
    /// <summary>Gets the stable project/framework-qualified callable identity.</summary>
    public string Id { get; init; } = "";

    /// <summary>Gets the exact source hash covered by the retained review.</summary>
    public string SourceHash { get; init; } = "";

    /// <summary>Gets the review state: unreviewed, reviewed, stale, or removed.</summary>
    public string Status { get; init; } = "unreviewed";

    /// <summary>Gets defined input-size variables or an explicit constant-input statement.</summary>
    public string InputVariables { get; init; } = "";

    /// <summary>Gets reviewed asymptotic time bounds.</summary>
    public string Time { get; init; } = "";

    /// <summary>Gets reviewed auxiliary-space bounds.</summary>
    public string AuxiliarySpace { get; init; } = "";

    /// <summary>Gets the conditions under which the claimed bounds hold.</summary>
    public string Assumptions { get; init; } = "";

    /// <summary>Gets symbolic external-call costs or an explicit statement that none apply.</summary>
    public string ExternalCosts { get; init; } = "";

    /// <summary>Gets derivation or measurement references supporting the review.</summary>
    public string Evidence { get; init; } = "";

    /// <summary>Gets the person or agent responsible for the stated review.</summary>
    public string Reviewer { get; init; } = "";
}
