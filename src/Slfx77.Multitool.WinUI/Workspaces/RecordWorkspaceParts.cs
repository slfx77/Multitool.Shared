// SPDX-License-Identifier: 0BSD
using Microsoft.UI.Xaml;
using Slfx77.Multitool.Core.Localization;

namespace Slfx77.Multitool.WinUI.Workspaces;

/// <summary>The parts an application supplies to <see cref="RecordWorkspace" />. A part that is left out takes no space.</summary>
public sealed class RecordWorkspaceParts
{
    /// <summary>The record types on the left.</summary>
    public required IReadOnlyList<RecordTypeFamily> Types { get; init; }

    /// <summary>Whether the list starts with All types, whose search finds records of every type.</summary>
    public bool HasAllTypes { get; init; }

    /// <summary>The comparison table, usually an <see cref="Tables.ItemTable" /> filled through <see cref="RecordTable{TRow}" />.</summary>
    public required UIElement Table { get; init; }

    /// <summary>The selected record: usually a <see cref="RecordHead" /> over a record view.</summary>
    public required UIElement Details { get; init; }

    /// <summary>What the selected record points at and what uses it, or null.</summary>
    public UIElement? Links { get; init; }

    /// <summary>The table's column choices, or null.</summary>
    public UIElement? Columns { get; init; }

    /// <summary>The application's own inspector pages after Columns, such as Export.</summary>
    public IReadOnlyList<WorkspacePage> Pages { get; init; } = [];

    /// <summary>Whether the toolbar has Back and Forward buttons for the records opened before.</summary>
    public bool HasHistory { get; init; }

    /// <summary>The names of the simple list's orders; without them the toolbar has no Simple list.</summary>
    public IReadOnlyList<string> SimpleOrders { get; init; } = [];

    /// <summary>Reads the title over the list, or null for "Record types".</summary>
    public Func<IStringCatalog, string>? ListTitle { get; init; }

    /// <summary>A command at the end of the list's title, or null. The list then has no fold button.</summary>
    public UIElement? ListCommand { get; init; }

    /// <summary>Commands at the end of the toolbar, for example Export CSV.</summary>
    public IReadOnlyList<UIElement> Commands { get; init; } = [];

    /// <summary>Starting and minimum pane widths, or null for the records page's own.</summary>
    public WorkspaceColumnSizes? Sizes { get; init; }
}
