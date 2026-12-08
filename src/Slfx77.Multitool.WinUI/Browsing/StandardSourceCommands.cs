// SPDX-License-Identifier: 0BSD
// Owned BMT adaptation; see NOTICE.md in this folder for source provenance.

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Slfx77.Multitool.WinUI.Browsing;

/// <summary>
///     The standard source commands a <see cref="SourceToolbar" /> created: Open with its Open file and Open folder
///     flyout, Reload and Cancel, as on BMT's Explore source bar.
/// </summary>
/// <remarks>
///     The application owns every source operation; these are the retained native commands. Use on the UI thread.
///     <see cref="SetState" /> applies BMT's rule for the three buttons: Open is disabled while busy, Reload is enabled
///     only while idle with a source open, and Cancel shows only while a cancellable operation runs.
/// </remarks>
public sealed class StandardSourceCommands
{
    /// <summary>Captures the commands the toolbar created.</summary>
    /// <param name="open">The Open command, whose flyout holds the two items.</param>
    /// <param name="openFile">The Open file item.</param>
    /// <param name="openFolder">The Open folder item.</param>
    /// <param name="reload">The Reload command.</param>
    /// <param name="cancel">The Cancel command.</param>
    internal StandardSourceCommands(AppBarButton open, MenuFlyoutItem openFile, MenuFlyoutItem openFolder,
        AppBarButton reload, AppBarButton cancel)
    {
        Open = open;
        OpenFile = openFile;
        OpenFolder = openFolder;
        Reload = reload;
        Cancel = cancel;
    }

    /// <summary>The Open command; it opens its flyout and has no click handler of its own.</summary>
    public AppBarButton Open { get; }

    /// <summary>The flyout item that runs the application's open-file handler.</summary>
    public MenuFlyoutItem OpenFile { get; }

    /// <summary>The flyout item that runs the application's open-folder handler.</summary>
    public MenuFlyoutItem OpenFolder { get; }

    /// <summary>The Reload command, disabled until a source is open.</summary>
    public AppBarButton Reload { get; }

    /// <summary>The Cancel command, hidden while idle.</summary>
    public AppBarButton Cancel { get; }

    /// <summary>
    ///     Whether a new source may be opened now: Open is enabled. BMT accepts a dropped file or folder under the
    ///     same rule.
    /// </summary>
    public bool CanOpen => Open.IsEnabled;

    /// <summary>Updates the three commands for the application's source state, as BMT's Explore source bar does.</summary>
    /// <param name="busy">Whether an opening or another source operation runs.</param>
    /// <param name="hasSource">Whether a source is open, so Reload has something to reopen.</param>
    /// <param name="cancellable">Whether the running operation can be cancelled.</param>
    public void SetState(bool busy, bool hasSource, bool cancellable)
    {
        Open.IsEnabled = !busy;
        Reload.IsEnabled = !busy && hasSource;
        Cancel.Visibility = busy && cancellable ? Visibility.Visible : Visibility.Collapsed;
    }
}
