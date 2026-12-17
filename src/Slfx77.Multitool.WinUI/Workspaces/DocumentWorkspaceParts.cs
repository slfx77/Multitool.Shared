// SPDX-License-Identifier: 0BSD
using Microsoft.UI.Xaml;

namespace Slfx77.Multitool.WinUI.Workspaces;

/// <summary>The parts an application supplies to <see cref="DocumentWorkspace" />. A part that is left out takes no space.</summary>
public sealed class DocumentWorkspaceParts
{
    /// <summary>The string-catalog key of the list's title, or null for "Documents".</summary>
    public string? ListTitleKey { get; init; }

    /// <summary>The string-catalog key of the side panel's title, or null for "Document details".</summary>
    public string? DetailsTitleKey { get; init; }

    /// <summary>Whether long names in the list wrap, as for spoken topics; otherwise they end in an ellipsis.</summary>
    public bool WrapsTitles { get; init; }

    /// <summary>Controls below the list's search box, such as a check box that shows editor IDs.</summary>
    public IReadOnlyList<UIElement> ListOptions { get; init; } = [];

    /// <summary>The kinds of documents, such as terminals, books and menus.</summary>
    public IReadOnlyList<WorkspaceEntryKind> Kinds { get; init; } = [];

    /// <summary>Where the open document is drawn.</summary>
    public required UIElement Stage { get; init; }

    /// <summary>Whether the stage runs to the pane's edges, as a table does. The status and commands then have a bar of their own below it.</summary>
    public bool StageFills { get; init; }

    /// <summary>Commands at the end of the open document's head, such as a table's Columns button.</summary>
    public IReadOnlyList<UIElement> HeadCommands { get; init; } = [];

    /// <summary>The ways to show the open document, such as Preview and Menu items, as tabs at the end of its head.</summary>
    public IReadOnlyList<WorkspaceChoice> Views { get; init; } = [];

    /// <summary>Commands over the stage, such as a picture's scale and Export PNG.</summary>
    public IReadOnlyList<UIElement> StageCommands { get; init; } = [];

    /// <summary>Commands beside the page buttons.</summary>
    public IReadOnlyList<UIElement> Commands { get; init; } = [];

    /// <summary>The open document's facts and links, or null for no side panel.</summary>
    public UIElement? Details { get; init; }

    /// <summary>Whether the side panel starts folded, so a wide document gets its place; <see cref="DocumentWorkspace.ShowDetails" /> opens it.</summary>
    public bool DetailsFolded { get; init; }

    /// <summary>The side panel's pages as tabs, in place of <see cref="Details" />.</summary>
    public IReadOnlyList<WorkspacePage> Pages { get; init; } = [];

    /// <summary>Starting and minimum pane widths, or null for the page's own.</summary>
    public WorkspaceColumnSizes? Sizes { get; init; }
}
