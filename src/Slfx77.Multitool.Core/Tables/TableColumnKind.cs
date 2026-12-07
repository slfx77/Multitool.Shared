// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Tables;

/// <summary>What a column shows; it decides how the column's values sort and which cell the table draws.</summary>
public enum TableColumnKind
{
    /// <summary>Text, sorted naturally ignoring case: digit runs compare by value.</summary>
    Text,

    /// <summary>A number. A value shown as text, such as "1,024", "-5" or "3.5", is parsed and compared as a number.</summary>
    Number,

    /// <summary>A byte size. A caption such as "1.5 MB" compares by the quantity it states.</summary>
    Bytes,

    /// <summary>A duration. A caption such as "1:05" compares by the time it states.</summary>
    Duration,

    /// <summary>A date and time.</summary>
    Date,

    /// <summary>The row's status (<see cref="ITableRows{TRow}.Status" />), drawn with its severity colour.</summary>
    Status,

    /// <summary>The row's check box. It never sorts.</summary>
    Check,

    /// <summary>An icon or a small thumbnail. It never sorts.</summary>
    Icon,

    /// <summary>A cell the application draws with its own template.</summary>
    Custom
}
