// SPDX-License-Identifier: 0BSD

using System.Globalization;

namespace Slfx77.Multitool.WinUI.Browsing;

/// <summary>Fits a display label without changing the row's name or source identity.</summary>
internal static class FileNameFit
{
    internal static string Fit(string name, Func<string, bool> fits)
    {
        var dot = name.LastIndexOf('.');
        if (dot <= 0 || dot == name.Length - 1 || name.Length - dot > 12 ||
            name.AsSpan(dot + 1).ContainsAny(' ', '/', '\\') || fits(name))
        {
            return name;
        }

        // Keep the end of the stem as well as the extension. The final letter before .nif
        // can be the only difference between two models. Never split a text element.
        var starts = StringInfo.ParseCombiningCharacters(name);
        var stem = Array.BinarySearch(starts, dot);
        if (stem < 4)
        {
            return name;
        }

        var low = 2;
        var high = stem - 2;
        var best = name;
        while (low <= high)
        {
            var count = low + (high - low) / 2;
            var end = Math.Min(5, count / 2);
            var candidate = string.Concat(name.AsSpan(0, starts[count - end]), "…",
                name.AsSpan(starts[stem - end]));
            if (fits(candidate))
            {
                best = candidate;
                low = count + 1;
            }
            else
            {
                high = count - 1;
            }
        }

        // At extremely small widths let the TextBlock use its ordinary end ellipsis.
        return best;
    }
}
