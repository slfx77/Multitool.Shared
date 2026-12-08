// SPDX-License-Identifier: 0BSD

using System.Globalization;

namespace Slfx77.Multitool.WinUI.Documents.Hex;

/// <summary>
///     What the search bar tells the user: the result line ("3 of 12", "3 of 10,000+", "No results", "Invalid hex") and
///     how much of the source a running scan has read.
/// </summary>
/// <remarks>
///     <para>
///         From BMT Raw View (HexSearcher.GetResultsText and the search panel's "Invalid hex"): the current match's
///         number and the match count. Core's search resumes past its 10,000-match cap, so a count that more matches
///         may follow is shown with a plus (HexView.ResultsCapped). BMT printed the numbers without group separators;
///         here they use the display culture's, as the position line does. The progress is the merge's own: BMT
///         searched on the UI thread and showed none.
///     </para>
///     <para>
///         This file depends only on the base class library, so it is linked into the WinUI test project. Every member
///         is pure and may be used from any thread.
///     </para>
/// </remarks>
internal static class HexSearchFeedback
{
    /// <summary>"{0} of {1}": the current match's number and the count of a complete search.</summary>
    public const string ResultsKey = "HexView.Results";

    /// <summary>"{0} of {1}+": the same while more matches may follow the counted ones.</summary>
    public const string ResultsCappedKey = "HexView.ResultsCapped";

    /// <summary>The line after a search that found nothing.</summary>
    public const string NoResultsKey = "HexView.NoResults";

    /// <summary>The line after a hex query that is not whole hexadecimal bytes.</summary>
    public const string InvalidHexKey = "HexView.InvalidHex";

    /// <summary>The result line's key.</summary>
    /// <param name="capped">Whether more matches may follow the counted ones.</param>
    /// <returns><see cref="ResultsCappedKey" /> or <see cref="ResultsKey" />.</returns>
    public static string ResultKey(bool capped) => capped ? ResultsCappedKey : ResultsKey;

    /// <summary>The result line's two values, grouped in the display culture.</summary>
    /// <param name="number">The current match's number, from 1.</param>
    /// <param name="total">The matches counted so far, at least <paramref name="number" />.</param>
    /// <param name="culture">The display culture.</param>
    /// <returns>The number and the count as strings.</returns>
    /// <exception cref="ArgumentNullException">The culture is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The number is below 1 or above the count.</exception>
    public static object[] ResultArguments(long number, long total, CultureInfo culture)
    {
        ArgumentNullException.ThrowIfNull(culture);
        ArgumentOutOfRangeException.ThrowIfLessThan(number, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(number, total);
        return [number.ToString("N0", culture), total.ToString("N0", culture)];
    }

    /// <summary>How far a scan has read, as a percentage of the source.</summary>
    /// <param name="offset">The offset the scan has read up to.</param>
    /// <param name="length">The source's length.</param>
    /// <returns>From 0 through 100; 0 for an empty source, 100 past its end.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The offset or the length is negative.</exception>
    public static double ProgressPercent(long offset, long length)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(offset);
        ArgumentOutOfRangeException.ThrowIfNegative(length);
        if (length == 0)
        {
            return 0;
        }

        return Math.Min(100, offset * 100.0 / length);
    }
}
