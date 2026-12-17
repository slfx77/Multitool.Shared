// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Presentation.DataTabs;

/// <summary>Where a Data tab's fill stands for the current source.</summary>
public enum DataTabFillState
{
    /// <summary>Not filled yet, or its last fill was stopped through the ledger; it fills on its next selection.</summary>
    Unfilled,

    /// <summary>A fill is running, or waiting for the tab's previous, cancelled fill to finish.</summary>
    Filling,

    /// <summary>Filled for the current source; it does not fill again until the source or the tab is reset.</summary>
    Filled,

    /// <summary>The last fill failed; like an unfilled tab it fills again on its next selection.</summary>
    Failed
}
