// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Tables;

/// <summary>How a row's status reads, which picks its colour: the severities today's status columns use.</summary>
public enum TableStatusSeverity
{
    /// <summary>No outcome yet, such as a row waiting for its turn; drawn in the normal text colour.</summary>
    None,

    /// <summary>The row's work is running.</summary>
    Working,

    /// <summary>The row's work finished.</summary>
    Success,

    /// <summary>The row was skipped or finished with a warning.</summary>
    Warning,

    /// <summary>The row's work failed.</summary>
    Error
}
