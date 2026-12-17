// SPDX-License-Identifier: 0BSD
namespace Slfx77.Multitool.Core.Code;

/// <summary>Where a word of a script leads.</summary>
/// <param name="Target">The application's own target, returned when the link is opened.</param>
/// <param name="ToolTip">The hover text, such as the record's name and form ID, or null.</param>
public sealed record CodeLink(object Target, string? ToolTip = null);
