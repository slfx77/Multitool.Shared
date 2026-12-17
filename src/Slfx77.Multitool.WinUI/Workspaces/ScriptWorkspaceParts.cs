// SPDX-License-Identifier: 0BSD
using Microsoft.UI.Xaml;

namespace Slfx77.Multitool.WinUI.Workspaces;

/// <summary>What an application puts into a <see cref="ScriptWorkspace" />.</summary>
public sealed class ScriptWorkspaceParts
{
    /// <summary>The files: a table, or an <see cref="EntryList" /> without its own search box.</summary>
    public required FrameworkElement Files { get; init; }

    /// <summary>The table of what the open file holds.</summary>
    public required FrameworkElement Nodes { get; init; }

    /// <summary>The inspector's pages in order, such as Details and Contents.</summary>
    public required IReadOnlyList<WorkspacePage> Pages { get; init; }

    /// <summary>A command beside the file search, such as a <see cref="CheckMenu" /> of file kinds, or null.</summary>
    public FrameworkElement? FileCommand { get; init; }

    /// <summary>A command at the end of the nodes' title, such as Back, or null.</summary>
    public FrameworkElement? NodeCommand { get; init; }

    /// <summary>Starting and minimum widths, or null for the usual ones.</summary>
    public WorkspaceColumnSizes? Sizes { get; init; }
}
