namespace Slfx77.Multitool.Media.Processing.Tools;

/// <summary>Reports an external-tool search with its diagnostics and ordered probe evidence.</summary>
/// <param name="Status">The search outcome.</param>
/// <param name="Location">The successful candidate, or the candidate rejected by its version metadata.</param>
/// <param name="Problem">The failure explanation, or null on success.</param>
/// <param name="Probed">The ordered evidence recorded while searching.</param>
public sealed record ExternalToolLookup(
    ExternalToolLookupStatus Status,
    ExternalToolLocation? Location,
    string? Problem,
    IReadOnlyList<string> Probed);
