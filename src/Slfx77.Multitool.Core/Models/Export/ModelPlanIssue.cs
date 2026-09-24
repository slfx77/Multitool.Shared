namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>One bounded planning diagnostic with an invariant reason code and optional planned-item index.</summary>
/// <param name="Code">The stable machine-readable reason code.</param>
/// <param name="Message">The current failure or warning description.</param>
/// <param name="ItemIndex">The item in deterministic plan order, or null for a batch-wide issue.</param>
public sealed record ModelPlanIssue(string Code, string Message, int? ItemIndex = null);
