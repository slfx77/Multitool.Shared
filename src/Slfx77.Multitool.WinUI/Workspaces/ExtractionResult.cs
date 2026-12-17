// SPDX-License-Identifier: 0BSD
namespace Slfx77.Multitool.WinUI.Workspaces;

/// <summary>One file of a finished or running extraction.</summary>
/// <param name="Name">What was read and, where it differs, what was written.</param>
/// <param name="State">The localized outcome, such as "Extracted".</param>
public sealed record ExtractionResult(string Name, string State);
