// SPDX-License-Identifier: 0BSD
using Microsoft.UI.Xaml;
using Slfx77.Multitool.Core.Localization;
using Slfx77.Multitool.WinUI.Browsing;

namespace Slfx77.Multitool.WinUI.Workspaces;

/// <summary>What an application puts into a <see cref="ScanWorkspace" />.</summary>
public sealed class ScanWorkspaceParts
{
    /// <summary>What was found as a table, usually an <see cref="Tables.ItemTable" />.</summary>
    public required FrameworkElement Table { get; init; }

    /// <summary>The same rows as pictures, or null for a page with a table only. The page shows it while the person has chosen Thumbnails.</summary>
    public ThumbnailGallery? Gallery { get; init; }

    /// <summary>Reads the list's title. A page without a gallery needs one; with a gallery the view buttons stand in its place.</summary>
    public Func<IStringCatalog, string>? ListTitle { get; init; }

    /// <summary>A command for the list at the end of its title, such as Clear checks.</summary>
    public FrameworkElement? ListCommand { get; init; }

    /// <summary>A choice above the search box that narrows the list, such as a kind.</summary>
    public FrameworkElement? Kinds { get; init; }

    /// <summary>The open row's preview, usually a <see cref="ModelStage" />, an image or a player.</summary>
    public required UIElement Stage { get; init; }

    /// <summary>The open row's facts, usually <see cref="PanelSection" /> groups.</summary>
    public required UIElement Details { get; init; }

    /// <summary>Reads what the search box searches, for example "Search unused content".</summary>
    public required Func<IStringCatalog, string> SearchHint { get; init; }

    /// <summary>Starting and minimum pane widths, or null for the usual ones.</summary>
    public WorkspaceColumnSizes? Sizes { get; init; }
}
