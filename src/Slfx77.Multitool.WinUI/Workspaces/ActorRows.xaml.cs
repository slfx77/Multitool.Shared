// SPDX-License-Identifier: 0BSD
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.WinUI.Browsing;

namespace Slfx77.Multitool.WinUI.Workspaces;

/// <summary>The actor row's template, connected to the gallery that keeps the checks.</summary>
internal sealed partial class ActorRows : ResourceDictionary
{
    private readonly ThumbnailGallery _gallery;

    internal ActorRows(ThumbnailGallery gallery)
    {
        _gallery = gallery;
        InitializeComponent();
    }

    /// <summary>The template of one row.</summary>
    internal DataTemplate Row => (DataTemplate)this["ActorRowTemplate"];

    private void OnCheckLoaded(object sender, RoutedEventArgs args) => _gallery.InitializeExportCheck((CheckBox)sender);

    private void OnCheckClick(object sender, RoutedEventArgs args) => _gallery.ApplyExportCheck((CheckBox)sender);
}
