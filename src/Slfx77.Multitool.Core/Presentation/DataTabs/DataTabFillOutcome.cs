// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Presentation.DataTabs;

/// <summary>How one request to fill a Data tab ended.</summary>
public enum DataTabFillOutcome
{
    /// <summary>Nothing ran because no source is ready; the tab fills on a request once the source is marked ready.</summary>
    NotStarted,

    /// <summary>The tab is filled for the current source, by this request's fill or by an earlier one.</summary>
    Filled,

    /// <summary>
    ///     The fill threw, including an <see cref="OperationCanceledException" /> the ledger did not ask for; the tab
    ///     stays fillable and the failure is reported once.
    /// </summary>
    Failed,

    /// <summary>
    ///     The fill was stopped through the ledger: its tab left the strip, or the source or the tab was reset. A fill
    ///     that still finishes afterwards is discarded the same way, and the tab stays fillable.
    /// </summary>
    Cancelled
}
