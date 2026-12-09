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
}
