// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Presentation.DataTabs;

/// <summary>The end of one request to fill a Data tab.</summary>
/// <param name="Key">The tab's key.</param>
/// <param name="Outcome">How the request ended.</param>
/// <param name="Failure">What the fill threw when <paramref name="Outcome" /> is Failed; otherwise null.</param>
public sealed record DataTabFillResult(string Key, DataTabFillOutcome Outcome, Exception? Failure = null);
