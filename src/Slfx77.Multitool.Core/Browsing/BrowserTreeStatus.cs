// SPDX-License-Identifier: 0BSD
// Owned BMT adaptation; see NOTICE.md in this folder for source provenance.

using Slfx77.Multitool.Core.Localization;

namespace Slfx77.Multitool.Core.Browsing;

/// <summary>
///     The asset tree's second status line, as BMT words it: "No source opened." before a source is bound, the file
///     count, or "shown of total" while a filter hides files.
/// </summary>
public static class BrowserTreeStatus
{
    /// <summary>The line before a source is bound.</summary>
    public const string NoSourceKey = "Browser.Tree.NoSource";

    /// <summary>The line for a source with one file.</summary>
    public const string OneFileKey = "Browser.Tree.OneFile";

    /// <summary>The line for a source's file count, <c>{0:N0}</c>.</summary>
    public const string FileCountKey = "Browser.Tree.FileCount";

    /// <summary>The line while a filter hides files, <c>{0:N0}</c> shown of <c>{1:N0}</c>.</summary>
    public const string FilteredCountKey = "Browser.Tree.FilteredCount";

    /// <summary>The line for a bound source.</summary>
    /// <param name="catalog">The display catalog; the keys are in the shared catalog.</param>
    /// <param name="fileCount">The files in the whole source.</param>
    /// <param name="shownFileCount">The files the source's filter shows.</param>
    /// <returns>"shown of total" when the two differ, else the file count, with one file worded on its own.</returns>
    /// <exception cref="ArgumentNullException">The catalog is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">A count is negative.</exception>
    public static string Line(IStringCatalog catalog, int fileCount, int shownFileCount)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentOutOfRangeException.ThrowIfNegative(fileCount);
        ArgumentOutOfRangeException.ThrowIfNegative(shownFileCount);
        if (shownFileCount != fileCount)
        {
            return catalog.Format(FilteredCountKey, shownFileCount, fileCount);
        }

        return fileCount == 1 ? catalog.GetString(OneFileKey) : catalog.Format(FileCountKey, fileCount);
    }

    /// <summary>The line before a source is bound.</summary>
    /// <param name="catalog">The display catalog; the key is in the shared catalog.</param>
    /// <returns>"No source opened."</returns>
    /// <exception cref="ArgumentNullException">The catalog is null.</exception>
    public static string NoSource(IStringCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        return catalog.GetString(NoSourceKey);
    }
}
