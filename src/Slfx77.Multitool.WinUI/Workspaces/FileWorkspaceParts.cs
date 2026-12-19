// SPDX-License-Identifier: 0BSD
using Microsoft.UI.Xaml;

namespace Slfx77.Multitool.WinUI.Workspaces;

/// <summary>What an application puts into a <see cref="FileWorkspace" />; a part left out takes no space.</summary>
public sealed class FileWorkspaceParts
{
    /// <summary>The choices behind the filter button, such as the file types.</summary>
    public UIElement? Filters { get; init; }

    /// <summary>The views of a file in order, such as Pages, Text and Structure; <see cref="FileWorkspace.ShowViews" /> picks those a file has.</summary>
    public required IReadOnlyList<WorkspacePage> Views { get; init; }

    /// <summary>The pages of the panel at the right, such as Details and Export.</summary>
    public required IReadOnlyList<WorkspacePage> Pages { get; init; }

    /// <summary>Shown over the list, such as commands that open a source while nothing is open; the application shows and hides it.</summary>
    public FrameworkElement? ListOverlay { get; init; }

    /// <summary>Shown over the open file's views, such as progress while a file loads; the application shows and hides it.</summary>
    public FrameworkElement? ViewOverlay { get; init; }

    /// <summary>Further commands beside Select all and Deselect all.</summary>
    public IReadOnlyList<UIElement> Commands { get; init; } = [];

    /// <summary>Starting and minimum widths, or null for the usual ones.</summary>
    public WorkspaceColumnSizes? Sizes { get; init; }
}
