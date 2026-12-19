// SPDX-License-Identifier: 0BSD
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.Core.Localization;
using Slfx77.Multitool.WinUI.Localization;

namespace Slfx77.Multitool.WinUI.Workspaces;

/// <summary>The record types of a source under their family headings, each with its count.</summary>
public sealed partial class RecordTypeList : UserControl
{
    /// <summary>The identity of the All types row.</summary>
    public const string AllTypesId = "Records.AllTypes";

    private readonly ListView _list = new() { SelectionMode = ListViewSelectionMode.Single, Padding = new Thickness(0, 0, 0, 12) };
    private bool _selecting;

    /// <summary>Creates the list.</summary>
    /// <param name="localization">The window's display language, used for the counts.</param>
    /// <param name="families">The headings and types in display order.</param>
    /// <param name="automationId">The list's stable automation identity.</param>
    /// <param name="allTypes">Whether the list starts with All types (<see cref="AllTypesId" />).</param>
    public RecordTypeList(LocalizationController localization, IReadOnlyList<RecordTypeFamily> families, string automationId,
        bool allTypes = false)
    {
        ArgumentNullException.ThrowIfNull(localization);
        ArgumentNullException.ThrowIfNull(families);
        var resources = Application.Current.Resources;
        AutomationProperties.SetAutomationId(_list, automationId);
        if (allTypes)
        {
            var text = new TextBlock { TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center };
            localization.BindShared(text, TextBlock.TextProperty, AllTypesId);
            var all = new ListViewItem { Content = text, Tag = AllTypesId, Style = (Style)resources["WorkspaceListRowStyle"] };
            localization.BindShared(all, AutomationProperties.NameProperty, AllTypesId);
            _list.Items.Add(all);
        }
        foreach (var family in families)
        {
            var heading = new ListViewItem
            {
                Content = new TextBlock { Text = family.Name.ToUpperInvariant(), Style = (Style)resources["WorkspaceGroupHeadingStyle"] },
                Style = (Style)resources["WorkspaceListHeadingStyle"]
            };
            AutomationProperties.SetName(heading, family.Name);
            AutomationProperties.SetHeadingLevel(heading, AutomationHeadingLevel.Level3);
            _list.Items.Add(heading);
            foreach (var type in family.Types)
            {
                _list.Items.Add(Row(localization, type, resources));
            }
        }
        _list.SelectionChanged += (_, _) =>
        {
            if (!_selecting && SelectedId is not null)
            {
                SelectionChanged?.Invoke(this, EventArgs.Empty);
            }
        };
        HorizontalContentAlignment = HorizontalAlignment.Stretch;
        VerticalContentAlignment = VerticalAlignment.Stretch;
        Content = _list;
    }

    /// <summary>Raised when the person opens another type.</summary>
    public event EventHandler? SelectionChanged;

    /// <summary>The open type. Setting it selects the row without raising <see cref="SelectionChanged" />.</summary>
    public string? SelectedId
    {
        get => (_list.SelectedItem as ListViewItem)?.Tag as string;
        set
        {
            _selecting = true;
            _list.SelectedItem = _list.Items.OfType<ListViewItem>().FirstOrDefault(item => value is not null && item.Tag as string == value);
            _selecting = false;
            if (_list.SelectedItem is { } row)
            {
                _list.ScrollIntoView(row);
            }
        }
    }

    private static ListViewItem Row(LocalizationController localization, RecordTypeItem type, ResourceDictionary resources)
    {
        var line = new Grid { ColumnSpacing = 8 };
        line.ColumnDefinitions.Add(new ColumnDefinition());
        line.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        line.Children.Add(new TextBlock { Text = type.Name, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center });
        if (type.Count is { } count)
        {
            var number = new TextBlock { Style = (Style)resources["ExploreMetadataStyle"], VerticalAlignment = VerticalAlignment.Center };
            localization.Bind(number, TextBlock.TextProperty, catalog => count.ToString("N0", catalog.Culture));
            Grid.SetColumn(number, 1);
            line.Children.Add(number);
        }
        var row = new ListViewItem { Content = line, Tag = type.Id, Style = (Style)resources["WorkspaceListRowStyle"] };
        localization.Bind(row, AutomationProperties.NameProperty,
            catalog => type.Count is { } count ? $"{type.Name}, {count.ToString("N0", catalog.Culture)}" : type.Name);
        if (type.Hint is { } hint)
        {
            ToolTipService.SetToolTip(row, hint);
        }
        return row;
    }
}
