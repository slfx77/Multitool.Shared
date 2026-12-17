// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.WinUI.Layout;

/// <summary>Selects which expanded content pane normally receives the workspace's remaining width.</summary>
public enum BrowserWorkspaceFillPanel
{
    /// <summary>The middle preview fills between the fixed browser and optional inspector.</summary>
    Preview,

    /// <summary>The right inspector fills after the browser and optional middle navigation pane.</summary>
    Inspector,

    /// <summary>The browser fills beside the inspector when the workspace has no preview.</summary>
    Browser
}
