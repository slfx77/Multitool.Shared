// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Documents;

namespace Slfx77.Multitool.Core.Presentation.DataTabs;

/// <summary>One row of the Overview's facts card, such as File, Size or Format and its value.</summary>
/// <param name="Label">
///     The caption: a resource of the window's catalog, so it follows the display language, or raw text.
/// </param>
/// <param name="Value">
///     The value as shown, such as a path or a formatted size; a long value is trimmed and shown whole in its tooltip.
/// </param>
public sealed record OverviewFact(DocumentText Label, string Value);
