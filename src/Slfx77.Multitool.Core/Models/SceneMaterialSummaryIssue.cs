namespace Slfx77.Multitool.Core.Models;

/// <summary>A source feature that an ordinary material summary cannot reproduce without additional work.</summary>
/// <param name="Feature">Stable source feature path, independent of localized presentation.</param>
/// <param name="Description">The concrete derivation limitation; this is not a final writer fidelity classification.</param>
public sealed record SceneMaterialSummaryIssue(string Feature, string Description);
