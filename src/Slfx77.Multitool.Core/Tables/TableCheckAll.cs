// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Tables;

/// <summary>Where a checkable table offers checking or clearing the rows it shows in one step.</summary>
/// <remarks>
///     The application's own buttons, such as BMT's Select all and Select none under its Details list, need no option:
///     they call <see cref="TableChecks{TRow}.SelectAll" /> and <see cref="TableChecks{TRow}.SelectNone" />.
/// </remarks>
public enum TableCheckAll
{
    /// <summary>No check-all box.</summary>
    None,

    /// <summary>
    ///     A check box in the check column's header, as OTV's catalog has: it shows whether every shown row that can be
    ///     checked is checked, none is, or some are, and it checks or clears exactly those rows. NMT's Video header box
    ///     differs: it checks or clears every source entry, hidden ones included, as Select all and Select none do.
    /// </summary>
    Header
}
