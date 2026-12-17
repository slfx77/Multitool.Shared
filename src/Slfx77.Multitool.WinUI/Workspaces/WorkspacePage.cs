// SPDX-License-Identifier: 0BSD
using Microsoft.UI.Xaml;

namespace Slfx77.Multitool.WinUI.Workspaces;

/// <summary>One page of a workspace's side panel.</summary>
/// <param name="Id">The page's stable identity.</param>
/// <param name="NameKey">The string-catalog key of its tab.</param>
/// <param name="Content">What the page shows.</param>
public sealed record WorkspacePage(string Id, string NameKey, UIElement Content);

/// <summary>One choice at the top of a workspace's list, such as NPCs or Creatures.</summary>
/// <param name="Id">The choice's stable identity.</param>
/// <param name="NameKey">The string-catalog key of its name.</param>
public sealed record WorkspaceChoice(string Id, string NameKey);
