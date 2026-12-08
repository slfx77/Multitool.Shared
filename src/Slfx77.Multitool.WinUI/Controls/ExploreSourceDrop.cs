// SPDX-License-Identifier: 0BSD
// Owned BMT adaptation; see NOTICE.md in this folder for source provenance.

using Windows.ApplicationModel.DataTransfer;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.WinUI.Browsing;
using Slfx77.Multitool.WinUI.Localization;

namespace Slfx77.Multitool.WinUI.Controls;

/// <summary>
///     Drop-to-open for an Explore shell, as BMT's Explore workspace does it: a file or folder dragged from Explorer
///     onto the workspace opens as the next source, under the rule the Open command follows.
/// </summary>
/// <remarks>
///     A drag is accepted (as a link, captioned Open) only while the application can open a source and the drag
///     carries storage items. The first dropped item opens; further items are ignored. A failure to read the dropped
///     items shows its message as an error in the source context row, and an item with no path on disk (a file inside a
///     zip folder, a library item) shows <c>Source.DropNoPath</c> there. Use on the UI thread.
/// </remarks>
internal sealed class ExploreSourceDrop
{
    private readonly Func<bool> _canOpen;
    private readonly LocalizationController _localization;
    private readonly Action<string> _open;
    private readonly SourceContextRow _status;

    /// <summary>Makes <paramref name="target" /> a drop target and listens to its drags.</summary>
    /// <param name="target">The shell, whose content accepts the drop.</param>
    /// <param name="localization">The window's localization owner, for the drag caption.</param>
    /// <param name="canOpen">Whether a new source may be opened now (BMT: the Open command is enabled).</param>
    /// <param name="status">The source context row that shows a failed drop.</param>
    /// <param name="open">Opens the first dropped item's path.</param>
    /// <exception cref="ArgumentNullException">The localization owner, the rule or the status row is null.</exception>
    internal ExploreSourceDrop(UIElement target, LocalizationController localization, Func<bool> canOpen,
        SourceContextRow status, Action<string> open)
    {
        ArgumentNullException.ThrowIfNull(localization);
        ArgumentNullException.ThrowIfNull(canOpen);
        ArgumentNullException.ThrowIfNull(status);
        _localization = localization;
        _canOpen = canOpen;
        _status = status;
        _open = open;
        target.AllowDrop = true;
        target.DragOver += OnDragOver;
        target.Drop += OnDrop;
    }

    /// <summary>Accepts a file or folder from Explorer while a source may be opened.</summary>
    /// <param name="sender">The drop target.</param>
    /// <param name="args">The drag.</param>
    private void OnDragOver(object sender, DragEventArgs args)
    {
        if (!_canOpen() || !args.DataView.Contains(StandardDataFormats.StorageItems))
        {
            return;
        }

        args.AcceptedOperation = DataPackageOperation.Link;
        if (args.DragUIOverride is { } overlay)
        {
            overlay.Caption = _localization.Language.Catalog.GetString("Source.Open");
        }
    }

    /// <summary>Opens the first dropped item through the application's open path; further items are ignored.</summary>
    /// <param name="sender">The drop target.</param>
    /// <param name="args">The drop.</param>
    private async void OnDrop(object sender, DragEventArgs args)
    {
        if (!_canOpen() || !args.DataView.Contains(StandardDataFormats.StorageItems))
        {
            return;
        }

        args.Handled = true;
        string? path;
        var deferral = args.GetDeferral();
        try
        {
            var items = await args.DataView.GetStorageItemsAsync();
            path = items.Count > 0 ? items[0].Path : null;
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            _status.ShowStatus(InfoBarSeverity.Error, null, exception.Message);
            return;
        }
        finally
        {
            deferral.Complete();
        }

        if (string.IsNullOrEmpty(path))
        {
            _status.ShowStatus(InfoBarSeverity.Informational, null,
                catalog => catalog.GetString("Source.DropNoPath"));
            return;
        }

        _open(path);
    }
}
