// SPDX-License-Identifier: 0BSD
using Microsoft.UI.Xaml;

namespace Slfx77.Multitool.WinUI.Workspaces;

/// <summary>The parts an application supplies to <see cref="ActorWorkspace" />. A part that is left out takes no space.</summary>
public sealed class ActorWorkspaceParts
{
    /// <summary>The kinds of actors, such as NPCs and Creatures; with none the list's head names the list.</summary>
    public IReadOnlyList<WorkspaceChoice> Kinds { get; init; } = [];

    /// <summary>A finer choice above the search box, such as Pros and Pre-made, or null.</summary>
    public UIElement? Groups { get; init; }

    /// <summary>What the Filters button opens, or null for no button.</summary>
    public UIElement? Filters { get; init; }

    /// <summary>The model or picture of the open actor.</summary>
    public required UIElement Stage { get; init; }

    /// <summary>What the actor wears and does, usually toggle buttons.</summary>
    public IReadOnlyList<UIElement> Display { get; init; } = [];

    /// <summary>How the stage looks at the actor: camera, frame, wireframe and grid.</summary>
    public IReadOnlyList<UIElement> View { get; init; } = [];

    /// <summary>The animation controls under the stage, or null.</summary>
    public UIElement? Animation { get; init; }

    /// <summary>The side panel's pages in order, such as Display, Statistics, Inventory, Render and Model.</summary>
    public required IReadOnlyList<WorkspacePage> Pages { get; init; }

    /// <summary>Further commands for the checked actors, after Select all and Deselect all.</summary>
    public IReadOnlyList<UIElement> Commands { get; init; } = [];

    /// <summary>Starting and minimum pane widths, or null for the actors page's own.</summary>
    public WorkspaceColumnSizes? Sizes { get; init; }
}
