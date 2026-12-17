// SPDX-License-Identifier: 0BSD
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Slfx77.Multitool.WinUI.Workspaces;

/// <summary>Draws the headings of an <see cref="EntryList" /> as headings and its entries as entries.</summary>
/// <param name="entry">The template of an entry.</param>
/// <param name="line">The template of an entry without a second line, or null for the same one.</param>
internal sealed partial class EntryTemplates(DataTemplate entry, DataTemplate? line = null) : DataTemplateSelector
{
    private readonly DataTemplate _heading = (DataTemplate)Application.Current.Resources["WorkspaceEntryHeadingTemplate"];

    /// <inheritdoc />
    protected override DataTemplate SelectTemplateCore(object item) => item switch
    {
        WorkspaceEntry { IsHeading: true } => _heading,
        WorkspaceEntry { DetailVisibility: Visibility.Collapsed } => line ?? entry,
        _ => entry
    };

    /// <inheritdoc />
    protected override DataTemplate SelectTemplateCore(object item, DependencyObject container) => SelectTemplateCore(item);
}

/// <summary>Keeps the headings of an <see cref="EntryList" /> out of selection and of the keyboard's way.</summary>
internal sealed partial class EntryStyles : StyleSelector
{
    private readonly Style _entry = (Style)Application.Current.Resources["WorkspaceListRowStyle"];
    private readonly Style _heading = (Style)Application.Current.Resources["WorkspaceListHeadingStyle"];

    /// <inheritdoc />
    protected override Style SelectStyleCore(object item, DependencyObject container) => item is WorkspaceEntry { IsHeading: true } ? _heading : _entry;
}
