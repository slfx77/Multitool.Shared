// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.WinUI.Browsing;

/// <summary>Names the node an <see cref="AssetTreePane" /> event concerns; the application says if it acted.</summary>
/// <remarks>
///     The pane raises its events on the UI thread, after checking that the node belongs to the bound source's current
///     opening. The node is the application's own object, as its <c>IBrowserTreeSource</c> listed it.
/// </remarks>
public sealed class AssetTreeEventArgs : EventArgs
{
    /// <summary>Describes one event.</summary>
    /// <param name="node">The node, or null where the event says so.</param>
    internal AssetTreeEventArgs(object? node)
    {
        Node = node;
    }

    /// <summary>
    ///     The application's node: the selected, invoked, opened or opening row's node; for
    ///     <see cref="AssetTreePane.UpRequested" />, the level Up one level shows next, or null to leave the opened
    ///     container for the folder <see cref="AssetTreePane.ContainerExitName" /> names.
    /// </summary>
    public object? Node { get; }

    /// <summary>
    ///     Set by the application when it acted on the event: Alt+Up and a double-click are marked handled only then,
    ///     so the key or tap reaches the next handler otherwise.
    /// </summary>
    public bool Handled { get; set; }
}
