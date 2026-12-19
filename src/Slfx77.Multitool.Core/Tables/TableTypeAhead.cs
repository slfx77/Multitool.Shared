// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Tables;

/// <summary>
///     A list's type-ahead, as Windows lists do it: characters typed within a second of each other make one prefix, and
///     the next row whose text starts with it is found, ignoring case.
/// </summary>
/// <remarks>
///     A single character, or the same character typed again, moves past the current row, so typing it repeatedly steps
///     through the rows that start with it; a longer prefix may stay on the current row. The search wraps round.
/// </remarks>
public sealed class TableTypeAhead
{
    /// <summary>How long a pause in typing starts a new prefix.</summary>
    public static readonly TimeSpan Reset = TimeSpan.FromSeconds(1);

    private string _prefix = string.Empty;
    private long _last = long.MinValue;

    /// <summary>Whether a prefix is being typed at a moment, so a space belongs to it.</summary>
    /// <param name="milliseconds">The moment, on the clock of <see cref="Add" />.</param>
    /// <returns>True when a prefix was typed less than <see cref="Reset" /> before.</returns>
    public bool IsTyping(long milliseconds) => _prefix.Length > 0 && milliseconds - _last < Reset.TotalMilliseconds;

    /// <summary>Adds a typed character to the prefix, or starts a new prefix after a pause.</summary>
    /// <param name="character">The character typed.</param>
    /// <param name="milliseconds">The moment it was typed, such as <see cref="Environment.TickCount64" />.</param>
    /// <returns>The prefix to find.</returns>
    public string Add(char character, long milliseconds)
    {
        if (!IsTyping(milliseconds))
        {
            _prefix = string.Empty;
        }

        _last = milliseconds;
        _prefix += character;
        return _prefix;
    }

    /// <summary>Finds the row a prefix moves to.</summary>
    /// <param name="count">The number of rows shown.</param>
    /// <param name="textAt">A row's text, or null for a row type-ahead passes over.</param>
    /// <param name="current">The current row's index, or -1 for none.</param>
    /// <param name="prefix">The typed prefix.</param>
    /// <returns>The row's index, or -1 when no row starts with the prefix.</returns>
    /// <exception cref="ArgumentNullException">The text reader or the prefix is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The count is negative.</exception>
    public static int Find(int count, Func<int, string?> textAt, int current, string prefix)
    {
        ArgumentNullException.ThrowIfNull(textAt);
        ArgumentNullException.ThrowIfNull(prefix);
        ArgumentOutOfRangeException.ThrowIfNegative(count);
        if (count == 0 || prefix.Length == 0)
        {
            return -1;
        }

        // "b", "bb" and "bbb" step through the rows starting with b; "bo" looks from the current row on.
        var repeated = prefix.All(character => char.ToUpperInvariant(character) == char.ToUpperInvariant(prefix[0]));
        var wanted = repeated ? prefix[..1] : prefix;
        var start = repeated ? current + 1 : current;
        if (current < 0 || current >= count)
        {
            start = 0;
        }
        for (var step = 0; step < count; step++)
        {
            var index = (start + step) % count;
            if (textAt(index) is { } text && text.StartsWith(wanted, StringComparison.CurrentCultureIgnoreCase))
            {
                return index;
            }
        }

        return -1;
    }
}
