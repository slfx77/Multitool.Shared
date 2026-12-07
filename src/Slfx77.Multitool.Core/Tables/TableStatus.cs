// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Tables;

/// <summary>A row's status as the status column shows it: a short caption, its severity and an optional detail.</summary>
/// <param name="Text">The caption, already localized by the application.</param>
/// <param name="Severity">How the status reads; it picks the caption's colour.</param>
/// <param name="Detail">The tooltip text, such as the error message, or null for none.</param>
public sealed record TableStatus(string Text, TableStatusSeverity Severity, string? Detail = null);
