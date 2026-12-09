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

    /// <summary>
    ///     The row's status: its value is normally the row's <see cref="TableStatus" />
    ///     (<see cref="ITableRows{TRow}.Status" />), drawn as its caption in its severity's colour with its detail as the
    ///     tooltip. It sorts by severity, then caption; a row without a status, or with a blank caption and no severity,
    ///     sorts last in both directions. Text values show and sort as text.
    /// </summary>
    Status,

    /// <summary>The row's check box. It never sorts.</summary>
    Check,

    /// <summary>
    ///     An icon or a small thumbnail: its value is a glyph's text, an image, or a thumbnail tile, whose picture shows,
    ///     or its placeholder glyph until the picture arrives. It never sorts and has no text to copy.
    /// </summary>
    Icon,

    /// <summary>A cell the application draws with its own template.</summary>
    Custom
}
