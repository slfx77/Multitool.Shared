// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Localization;

namespace Slfx77.Multitool.WinUI.Records;

/// <summary>The arithmetic and wording of the cap on the rows drawn under one expandable record row.</summary>
/// <remarks>
///     The record grid is not virtualized, so a row with many thousands of children would stall the window while
///     every one is built. The first <see cref="MaximumRendered" /> are drawn and a final row states the rest, so
///     nothing is left out without saying so.
/// </remarks>
internal static class RecordChildCap
{
    /// <summary>The most child rows drawn under one expandable row.</summary>
    internal const int MaximumRendered = 1000;

    /// <summary>The catalog key of the final row's text: {0} is the number of rows not drawn, {1} the number drawn.</summary>
    internal const string MoreRowsKey = "Records.MoreRows";

    /// <summary>The catalog key of the final row's link, which draws the next rows: {0} is how many it draws.</summary>
    internal const string ShowMoreKey = "Records.ShowMoreRows";

    /// <summary>The catalog key of the filter box's hint and name: {0} is the number of rows it narrows.</summary>
    internal const string FilterKey = "Records.FilterRows";

    /// <summary>The catalog key of the row that stands for a filter matching nothing.</summary>
    internal const string NoMatchKey = "Records.NoRowsMatch";

    /// <summary>The fewest child rows that get a filter box above them.</summary>
    internal const int FilterFrom = 100;

    /// <summary>Counts the child rows that are drawn.</summary>
    /// <param name="total">The number of children the row has.</param>
    /// <returns>The total, or the cap when the total is larger.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The total is negative.</exception>
    internal static int Rendered(int total)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(total);
        return Math.Min(total, MaximumRendered);
    }

    /// <summary>Counts the child rows that are not drawn.</summary>
    /// <param name="total">The number of children the row has.</param>
    /// <returns>Zero up to the cap, then the number above it.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The total is negative.</exception>
    internal static int Remaining(int total) => total - Rendered(total);

    /// <summary>Counts the rows the final row's link draws next.</summary>
    /// <param name="total">The number of children the row has.</param>
    /// <param name="shown">The number already drawn.</param>
    /// <returns>Up to the cap, and no more than are left.</returns>
    /// <exception cref="ArgumentOutOfRangeException">A count is negative, or more are drawn than there are.</exception>
    internal static int NextPage(int total, int shown)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(shown);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(shown, total);
        return Rendered(total - shown);
    }

    /// <summary>Writes the final row's text for a list that is longer than the cap, in the catalog's language.</summary>
    /// <param name="catalog">The display language's catalog; its culture formats the numbers.</param>
    /// <param name="total">The number of children the row has.</param>
    /// <returns>The formatted text.</returns>
    /// <exception cref="ArgumentNullException">The catalog is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The total is negative.</exception>
    internal static string Describe(IStringCatalog catalog, int total)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        var rendered = Rendered(total);
        return catalog.Format(MoreRowsKey, total - rendered, rendered);
    }

    /// <summary>Writes the final row's text after one or more pages are drawn, in the catalog's language.</summary>
    /// <param name="catalog">The display language's catalog; its culture formats the numbers.</param>
    /// <param name="total">The number of children the row has.</param>
    /// <param name="shown">The number of them drawn.</param>
    /// <returns>The formatted text.</returns>
    /// <exception cref="ArgumentNullException">The catalog is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">A count is negative, or more are drawn than there are.</exception>
    internal static string Describe(IStringCatalog catalog, int total, int shown)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        _ = NextPage(total, shown);
        return catalog.Format(MoreRowsKey, total - shown, shown);
    }
}
