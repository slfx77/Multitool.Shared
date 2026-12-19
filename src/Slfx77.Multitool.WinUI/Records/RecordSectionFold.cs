// SPDX-License-Identifier: 0BSD
namespace Slfx77.Multitool.WinUI.Records;

/// <summary>Whether a section is open, kept by title from one record to the next.</summary>
/// <remarks>
///     One set holds both kinds of title: a section open by default is kept when the reader folds it, a section folded by
///     default when the reader opens it, under a key of its own so the two never meet.
/// </remarks>
internal static class RecordSectionFold
{
    private const string OpenedPrefix = "\u0001open:";

    /// <summary>The key a section's state is kept under.</summary>
    /// <param name="title">The section's title.</param>
    /// <param name="foldedByDefault">Whether the section starts folded.</param>
    /// <returns>The title, or the title under the key of sections opened by the reader.</returns>
    internal static string Key(string title, bool foldedByDefault)
    {
        ArgumentNullException.ThrowIfNull(title);
        return foldedByDefault ? OpenedPrefix + title : title;
    }

    /// <summary>Whether the section is drawn open.</summary>
    /// <param name="kept">The kept titles.</param>
    /// <param name="title">The section's title.</param>
    /// <param name="foldedByDefault">Whether the section starts folded.</param>
    /// <returns>True when the section is drawn open.</returns>
    internal static bool IsOpen(ISet<string> kept, string title, bool foldedByDefault)
    {
        ArgumentNullException.ThrowIfNull(kept);
        return kept.Contains(Key(title, foldedByDefault)) == foldedByDefault;
    }

    /// <summary>Keeps the reader's choice for the next record.</summary>
    /// <param name="kept">The kept titles.</param>
    /// <param name="title">The section's title.</param>
    /// <param name="foldedByDefault">Whether the section starts folded.</param>
    /// <param name="open">Whether the reader left the section open.</param>
    internal static void Set(ISet<string> kept, string title, bool foldedByDefault, bool open)
    {
        ArgumentNullException.ThrowIfNull(kept);
        if (open == foldedByDefault)
        {
            kept.Add(Key(title, foldedByDefault));
        }
        else
        {
            kept.Remove(Key(title, foldedByDefault));
        }
    }
}
