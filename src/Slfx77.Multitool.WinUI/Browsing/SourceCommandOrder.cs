// SPDX-License-Identifier: 0BSD
// Owned BMT adaptation; see NOTICE.md in this folder for source provenance.

namespace Slfx77.Multitool.WinUI.Browsing;

/// <summary>
///     The keys, automation identities and order of the standard source commands, taken from BMT's Explore source bar:
///     Open (a flyout with Open file and Open folder), Reload, the application's own commands such as BMT's Load Order,
///     then Cancel.
/// </summary>
/// <remarks>This file takes plain values only and names no XAML type; the portable WinUI tests link it.</remarks>
internal static class SourceCommandOrder
{
    /// <summary>The Open command's caption key.</summary>
    internal const string OpenKey = "Source.Open";

    /// <summary>The Open file flyout item's caption key.</summary>
    internal const string OpenFileKey = "Source.OpenFile";

    /// <summary>The Open folder flyout item's caption key.</summary>
    internal const string OpenFolderKey = "Source.OpenFolder";

    /// <summary>The Reload command's caption key.</summary>
    internal const string ReloadKey = "Source.Reload";

    /// <summary>The Cancel command's caption key.</summary>
    internal const string CancelKey = "Source.Cancel";

    /// <summary>The Open command's automation identity.</summary>
    internal const string OpenId = "Explore.Open";

    /// <summary>The Open file flyout item's automation identity.</summary>
    internal const string OpenFileId = "Explore.OpenFile";

    /// <summary>The Open folder flyout item's automation identity.</summary>
    internal const string OpenFolderId = "Explore.OpenFolder";

    /// <summary>The Reload command's automation identity, the one NMT, AWE and OTV give their reload command today.</summary>
    internal const string ReloadId = "Explore.Refresh";

    /// <summary>The Cancel command's automation identity.</summary>
    internal const string CancelId = "Explore.Cancel";

    /// <summary>
    ///     The standard commands on the bar, left to right, by automation identity; the toolbar adds them in this
    ///     order.
    /// </summary>
    internal static IReadOnlyList<string> StandardIds { get; } = [OpenId, ReloadId, CancelId];

    /// <summary>The Open flyout's items, top to bottom, by automation identity; the toolbar adds them in this order.</summary>
    internal static IReadOnlyList<string> OpenMenuIds { get; } = [OpenFileId, OpenFolderId];

    /// <summary>
    ///     Where an application's own primary command goes: before the standard Cancel while it is on the bar, so
    ///     Cancel stays last as in BMT; otherwise at the end.
    /// </summary>
    /// <typeparam name="T">The command type.</typeparam>
    /// <param name="commands">The bar's primary commands, left to right.</param>
    /// <param name="cancel">The standard Cancel command, or null before the standard commands are added.</param>
    /// <returns>The index at which to insert the new command.</returns>
    internal static int PlaceExtra<T>(IList<T> commands, T? cancel) where T : class
    {
        ArgumentNullException.ThrowIfNull(commands);
        if (cancel is null)
        {
            return commands.Count;
        }

        var index = commands.IndexOf(cancel);
        return index < 0 ? commands.Count : index;
    }
}
