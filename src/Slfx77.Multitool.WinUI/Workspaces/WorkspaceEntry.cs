// SPDX-License-Identifier: 0BSD
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;
using Slfx77.Multitool.Core.Localization;

namespace Slfx77.Multitool.WinUI.Workspaces;

/// <summary>One row of an <see cref="EntryList" />: a document, topic or page.</summary>
/// <param name="Id">The entry's stable identity.</param>
/// <param name="Title">The first line.</param>
/// <param name="Detail">The second line, such as an editor ID, or null.</param>
/// <param name="Kind">The identity of the entry's <see cref="WorkspaceEntryKind" />, or null in a list without kinds.</param>
public sealed record WorkspaceEntry(string Id, string Title, string? Detail = null, string? Kind = null)
{
    /// <summary>A third line in a list with pictures, such as a file name, or null.</summary>
    public string? Caption { get; init; }

    /// <summary>A short mark behind the title in a list with pictures, such as "Damaged", or null.</summary>
    public string? Mark { get; init; }

    /// <summary>A short amount at the right end of an entry without a second line, such as a zone's number of placements, or null.</summary>
    public string? Amount { get; init; }

    /// <summary>The picture in a list with pictures, or null for an empty frame.</summary>
    public ImageSource? Picture { get; init; }

    /// <summary>Whether a row in a list with pictures has a frame for one. Off for a source whose entries never have a picture.</summary>
    public bool ShowsFrame { get; init; } = true;

    /// <summary>The frame shows only where an entry can have a picture.</summary>
    public Visibility FrameVisibility => ShowsFrame ? Visibility.Visible : Visibility.Collapsed;

    /// <summary>The heading over this entry and its neighbors with the same one, such as their file, or null.</summary>
    public string? Group { get; init; }

    /// <summary>True for the heading itself, which can't be opened.</summary>
    internal bool IsHeading { get; init; }

    /// <summary>The second line shows only where there is one.</summary>
    public Visibility DetailVisibility => string.IsNullOrEmpty(Detail) ? Visibility.Collapsed : Visibility.Visible;

    /// <summary>The mark shows only where there is one.</summary>
    public Visibility MarkVisibility => string.IsNullOrEmpty(Mark) ? Visibility.Collapsed : Visibility.Visible;

    /// <summary>The row's accessible name and hover text.</summary>
    public override string ToString() => string.Join(", ", new[] { Title, Amount, Mark, Detail, Caption }.Where(static part => !string.IsNullOrWhiteSpace(part)));
}

/// <summary>A kind of entry the list can be narrowed to.</summary>
/// <param name="Id">The kind's stable identity.</param>
/// <param name="NameKey">The string-catalog key of its plural name, such as "Terminals".</param>
/// <param name="SearchKey">The string-catalog key of the search box's hint, such as "Find terminals".</param>
/// <param name="CountKey">The string-catalog key of the counts under the list, such as "{0:N0} of {1:N0} terminals", or null for numbers only. The same key with ".One" holds the text for a list of one entry, where the catalog has it.</param>
public sealed record WorkspaceEntryKind(string Id, string NameKey, string SearchKey, string? CountKey = null)
{
    /// <summary>Whether this kind holds every entry, for a first choice such as "All saves".</summary>
    public bool HoldsAll { get; init; }

    /// <summary>Decides which entries belong to this kind where an entry can belong to several, or null to go by the entry's own kind.</summary>
    public Func<WorkspaceEntry, bool>? Filter { get; init; }

    internal string Count(IStringCatalog catalog, int shown, int total)
    {
        string one = CountKey + ".One";
        return catalog.Format(total == 1 && catalog.GetString(one) != one ? one : CountKey!, shown, total);
    }

    internal bool Holds(WorkspaceEntry entry) => Filter?.Invoke(entry) ?? (HoldsAll || entry.Kind == Id);
}
