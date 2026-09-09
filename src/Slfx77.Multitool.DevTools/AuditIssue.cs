namespace Slfx77.Multitool.DevTools;

/// <summary>Records a source-level documentation, partial-class, or coverage finding.</summary>
public sealed record AuditIssue(string Rule, string File, int Line, string Symbol, string Message);
