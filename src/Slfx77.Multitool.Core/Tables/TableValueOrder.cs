// SPDX-License-Identifier: 0BSD
// Owned BMT adaptation; see NOTICE.md in this folder for source provenance.

using System.Globalization;
using Slfx77.Multitool.Core.Presentation;

namespace Slfx77.Multitool.Core.Tables;

/// <summary>
///     Orders sibling rows by one column, as BMT's asset gallery orders its Details rows: the column's values in the
///     sort's direction with unknown values last in BOTH directions, then the tie-break column ascending, then the
///     source order, so the result is deterministic. An application's sibling group, such as OTV's branches before
///     leaves, comes before all of them and is never reversed. Values are read once per row per pass.
/// </summary>
/// <remarks>
///     Text in a <see cref="TableColumnKind.Text" /> or <see cref="TableColumnKind.Status" /> column compares naturally
///     ignoring case, as BMT compares names. A <see cref="TableStatus" /> compares by its severity in declaration order
///     (none, working, success, warning, error), then by its caption the same way. Other known values compare through
///     <see cref="DisplayValueComparer" />, whose own null-first rule is never reached because unknown values are placed
///     here first. Numbers compare as numbers even when they differ in type, and in a
///     <see cref="TableColumnKind.Number" /> column even when they are shown as text; there they come before any other
///     text, whose decimals compare by value.
/// </remarks>
internal static class TableValueOrder
{
    /// <summary>Orders a copy of the rows; the input is not changed, and no column and no group return the input order.</summary>
    /// <typeparam name="TRow">The application's row object.</typeparam>
    /// <param name="rows">Sibling rows in source order.</param>
    /// <param name="column">The sorted column, or null to keep the source order within each group.</param>
    /// <param name="ascending">The sort's direction.</param>
    /// <param name="tieBreak">The column compared ascending when the sorted column ties, or null.</param>
    /// <param name="group">A row's sibling group, lower first in both directions, or null for one group.</param>
    /// <returns>A new array in display order.</returns>
    internal static TRow[] Order<TRow>(IReadOnlyList<TRow> rows, TableColumn<TRow>? column, bool ascending,
        TableColumn<TRow>? tieBreak, Func<TRow, int>? group) where TRow : class
    {
        var source = new TRow[rows.Count];
        for (var index = 0; index < source.Length; index++)
        {
            source[index] = rows[index];
        }

        if ((column is null && group is null) || source.Length < 2)
        {
            return source;
        }

        var kind = column?.Kind ?? TableColumnKind.Text;
        var tieKind = tieBreak?.Kind ?? TableColumnKind.Text;
        var keys = new object?[source.Length];
        var ties = column is null || tieBreak is null || ReferenceEquals(tieBreak, column)
            ? null
            : new object?[source.Length];
        var groups = new int[source.Length];
        var positions = new int[source.Length];
        for (var index = 0; index < source.Length; index++)
        {
            keys[index] = column?.Value(source[index]);
            if (ties is not null)
            {
                ties[index] = tieBreak!.Value(source[index]);
            }

            groups[index] = group?.Invoke(source[index]) ?? 0;
            positions[index] = index;
        }

        Array.Sort(positions, (left, right) =>
        {
            var comparison = groups[left].CompareTo(groups[right]);
            if (comparison == 0 && column is not null)
            {
                comparison = Compare(keys[left], keys[right], kind, ascending);
            }

            if (comparison == 0 && ties is not null)
            {
                comparison = Compare(ties[left], ties[right], tieKind, true);
            }

            return comparison != 0 ? comparison : left.CompareTo(right);
        });
        var ordered = new TRow[source.Length];
        for (var index = 0; index < ordered.Length; index++)
        {
            ordered[index] = source[positions[index]];
        }

        return ordered;
    }

    /// <summary>Compares two values in a direction, with an unknown value after every known value in both directions.</summary>
    /// <param name="left">The first value.</param>
    /// <param name="right">The second value.</param>
    /// <param name="kind">The column's kind.</param>
    /// <param name="ascending">The direction applied to two known values.</param>
    /// <returns>A negative value when <paramref name="left" /> comes first; zero for two unknown or equal values.</returns>
    internal static int Compare(object? left, object? right, TableColumnKind kind, bool ascending)
    {
        var leftUnknown = IsUnknown(left, kind);
        var rightUnknown = IsUnknown(right, kind);
        if (leftUnknown && rightUnknown)
        {
            return 0;
        }

        if (leftUnknown || rightUnknown)
        {
            return leftUnknown ? 1 : -1;
        }

        var comparison = CompareKnown(left!, right!, kind);
        return ascending ? comparison : -comparison;
    }

    /// <summary>
    ///     Whether a value is unknown: null, a NaN number, blank text in a column of quantities (number, size, duration
    ///     or date) or of statuses, which no source can have meant as a value, or a status with a blank caption and no
    ///     severity, such as a row still waiting for its turn, whose cell shows nothing. Blank text in a text column is a
    ///     known value, such as the root folder's empty name.
    /// </summary>
    /// <param name="value">The column's value for one row.</param>
    /// <param name="kind">The column's kind.</param>
    /// <returns>Whether the value sorts last in both directions.</returns>
    internal static bool IsUnknown(object? value, TableColumnKind kind)
    {
        return value switch
        {
            null => true,
            double number => double.IsNaN(number),
            float number => float.IsNaN(number),
            string text => (IsQuantity(kind) || kind == TableColumnKind.Status) && string.IsNullOrWhiteSpace(text),
            TableStatus status => status.Severity == TableStatusSeverity.None && string.IsNullOrWhiteSpace(status.Text),
            _ => false
        };
    }

    /// <summary>
    ///     Compares two known values ascending: text in a text or status column naturally ignoring case, as BMT's
    ///     Natural does; statuses by severity, then caption; numbers as numbers; everything else as the table comparer
    ///     does.
    /// </summary>
    /// <param name="left">The first known value.</param>
    /// <param name="right">The second known value.</param>
    /// <param name="kind">The column's kind.</param>
    /// <returns>A negative value when <paramref name="left" /> comes first.</returns>
    private static int CompareKnown(object left, object right, TableColumnKind kind)
    {
        if (left is TableStatus || right is TableStatus)
        {
            return CompareStatus(left, right);
        }

        if (kind is (TableColumnKind.Text or TableColumnKind.Status) && left is string leftText &&
            right is string rightText)
        {
            return NaturalStringComparer.OrdinalIgnoreCase.Compare(leftText, rightText);
        }

        if (left is not string && left.GetType() == right.GetType())
        {
            return DisplayValueComparer.Instance.Compare(left, right);
        }

        var leftIsNumber = TryNumber(left, kind, out var leftNumber);
        var rightIsNumber = TryNumber(right, kind, out var rightNumber);
        if (leftIsNumber && rightIsNumber)
        {
            return leftNumber.CompareTo(rightNumber);
        }

        if (kind == TableColumnKind.Number)
        {
            // A number column can mix numbers with words, as BMT's Level shows a fixed 20 beside 0.75 times the
            // player's level. Numbers come first, so the order stays total; the words compare with their decimals by
            // value.
            if (leftIsNumber != rightIsNumber)
            {
                return leftIsNumber ? -1 : 1;
            }

            if (left is string leftWords && right is string rightWords)
            {
                return CompareQuantityText(leftWords, rightWords);
            }
        }

        return DisplayValueComparer.Instance.Compare(left, right);
    }

    /// <summary>
    ///     Compares two texts of a number column that are not numbers, such as BMT's player-relative levels: a run of
    ///     digits with an optional decimal fraction compares by its value, so 0.25 comes before 0.5, and other characters
    ///     compare ignoring case. A run compares with a character as its first digit does.
    /// </summary>
    /// <param name="left">The first text.</param>
    /// <param name="right">The second text.</param>
    /// <returns>A negative value when <paramref name="left" /> comes first; zero when the texts read the same.</returns>
    private static int CompareQuantityText(string left, string right)
    {
        var leftIndex = 0;
        var rightIndex = 0;
        while (leftIndex < left.Length && rightIndex < right.Length)
        {
            int comparison;
            if (char.IsAsciiDigit(left[leftIndex]) && char.IsAsciiDigit(right[rightIndex]))
            {
                comparison = NumberRun(left, ref leftIndex).CompareTo(NumberRun(right, ref rightIndex));
            }
            else
            {
                comparison = char.ToUpperInvariant(left[leftIndex]).CompareTo(char.ToUpperInvariant(right[rightIndex]));
                leftIndex++;
                rightIndex++;
            }

            if (comparison != 0)
            {
                return comparison;
            }
        }

        if (leftIndex < left.Length)
        {
            return 1;
        }

        return rightIndex < right.Length ? -1 : 0;
    }

    /// <summary>Reads the run of digits at an index, with a decimal fraction if one follows, and moves past it.</summary>
    /// <param name="text">The text.</param>
    /// <param name="index">The run's first digit; receives the index after the run.</param>
    /// <returns>The run's value.</returns>
    private static double NumberRun(string text, ref int index)
    {
        var start = index;
        while (index < text.Length && char.IsAsciiDigit(text[index]))
        {
            index++;
        }

        if (index + 1 < text.Length && text[index] == '.' && char.IsAsciiDigit(text[index + 1]))
        {
            index++;
            while (index < text.Length && char.IsAsciiDigit(text[index]))
            {
                index++;
            }
        }

        return double.Parse(text.AsSpan(start, index - start), NumberStyles.AllowDecimalPoint,
            CultureInfo.InvariantCulture);
    }

    /// <summary>
    ///     Compares two known values of which at least one is a status, ascending: by severity in declaration order, then
    ///     by caption naturally ignoring case. A value that is not a status reads as its text with no severity.
    /// </summary>
    /// <param name="left">The first known value.</param>
    /// <param name="right">The second known value.</param>
    /// <returns>A negative value when <paramref name="left" /> comes first.</returns>
    private static int CompareStatus(object left, object right)
    {
        var (leftSeverity, leftText) = StatusKey(left);
        var (rightSeverity, rightText) = StatusKey(right);
        var comparison = ((int)leftSeverity).CompareTo((int)rightSeverity);
        return comparison != 0
            ? comparison
            : NaturalStringComparer.OrdinalIgnoreCase.Compare(leftText, rightText);
    }

    /// <summary>A value's status sort key: a status's severity and caption, or no severity and the value's text.</summary>
    /// <param name="value">A known value.</param>
    private static (TableStatusSeverity Severity, string Text) StatusKey(object value)
    {
        return value is TableStatus status
            ? (status.Severity, status.Text)
            : (TableStatusSeverity.None, Convert.ToString(value, CultureInfo.CurrentCulture) ?? string.Empty);
    }

    /// <summary>Reads a value as a number: any numeric type, or text that parses as a number in a number column.</summary>
    /// <param name="value">A known value.</param>
    /// <param name="kind">The column's kind.</param>
    /// <param name="number">Receives the number.</param>
    /// <returns>Whether the value is a number.</returns>
    /// <remarks>Text is read in the current culture first, as it was shown, then in the invariant culture.</remarks>
    private static bool TryNumber(object value, TableColumnKind kind, out double number)
    {
        if (value is string text)
        {
            const NumberStyles styles = NumberStyles.Float | NumberStyles.AllowThousands;
            number = 0;
            return kind == TableColumnKind.Number &&
                   (double.TryParse(text, styles, CultureInfo.CurrentCulture, out number) ||
                    double.TryParse(text, styles, CultureInfo.InvariantCulture, out number));
        }

        var type = value.GetType();
        if (!type.IsEnum && Type.GetTypeCode(type) is >= TypeCode.SByte and <= TypeCode.Decimal)
        {
            number = Convert.ToDouble(value, CultureInfo.InvariantCulture);
            return true;
        }

        number = 0;
        return false;
    }

    /// <summary>Whether a column holds quantities, in which blank text is an unknown value.</summary>
    /// <param name="kind">The column's kind.</param>
    private static bool IsQuantity(TableColumnKind kind)
    {
        return kind is TableColumnKind.Number or TableColumnKind.Bytes or TableColumnKind.Duration or
            TableColumnKind.Date;
    }
}
