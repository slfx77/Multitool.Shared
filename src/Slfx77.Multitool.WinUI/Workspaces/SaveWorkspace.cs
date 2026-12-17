// SPDX-License-Identifier: 0BSD
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.Core.Localization;
using Slfx77.Multitool.WinUI.Localization;

namespace Slfx77.Multitool.WinUI.Workspaces;

/// <summary>The saves of a memory card or folder at the left, the open one with the application's own pages beside them.</summary>
public sealed partial class SaveWorkspace : UserControl, IDisposable
{
    private readonly WorkspaceColumns _columns;
    private readonly TextBlock _count = PanelRow.Note(string.Empty);
    private readonly LocalizationController _localization;
    private readonly TextBlock _name = WorkspacePane.Title(string.Empty);
    private Func<IStringCatalog, string>? _total;

    /// <summary>Composes the page.</summary>
    /// <param name="localization">The window's display language.</param>
    /// <param name="kinds">The choices over the list, such as all saves and the readable ones; none leaves the choice out.</param>
    /// <param name="sizes">Starting pane widths, or null for the usual ones.</param>
    /// <param name="automationPrefix">The stable automation prefix.</param>
    public SaveWorkspace(LocalizationController localization, IReadOnlyList<WorkspaceEntryKind> kinds, WorkspaceColumnSizes? sizes = null,
        string automationPrefix = "Saves")
    {
        ArgumentNullException.ThrowIfNull(localization);
        ArgumentException.ThrowIfNullOrWhiteSpace(automationPrefix);
        _localization = localization;
        List = new EntryList(localization, kinds, automationPrefix) { ShowsPictures = true };
        List.RowsChanged += (_, _) => Count();
        AutomationProperties.SetAutomationId(_count, automationPrefix + ".Count");
        AutomationProperties.SetLiveSetting(_count, AutomationLiveSetting.Polite);
        var title = WorkspacePane.Title(string.Empty);
        localization.BindShared(title, TextBlock.TextProperty, "Saves.Title");
        var list = new WorkspacePane { Header = title, Body = List, Footer = _count };
        list.EnableFold(localization, localization.Shared("Saves.Title"), automationPrefix + ".List.Fold", foldsRight: false);

        Pages = new PanelTabs(localization, automationPrefix);
        // The name keeps its own width up to half the bar; the tabs take the rest and stand at its right end.
        var header = new Grid { ColumnSpacing = WorkspaceMetrics.Inset };
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        header.ColumnDefinitions.Add(new ColumnDefinition());
        _name.TextTrimming = TextTrimming.CharacterEllipsis;
        _name.TextWrapping = TextWrapping.NoWrap;
        header.SizeChanged += (_, args) => _name.MaxWidth = args.NewSize.Width / 2;
        Grid.SetColumn(Pages.Strip, 1);
        if (Pages.Strip.Content is FrameworkElement strip)
        {
            strip.HorizontalAlignment = HorizontalAlignment.Right;
        }
        header.Children.Add(_name);
        header.Children.Add(Pages.Strip);
        var main = new WorkspacePane { Header = header, Body = Pages.Pages };
        main.UseCanvas();
        _columns = new WorkspaceColumns(list, main, null, sizes ?? new WorkspaceColumnSizes(List: 384, ListMinimum: 220, Main: 680));
        HorizontalContentAlignment = HorizontalAlignment.Stretch;
        VerticalContentAlignment = VerticalAlignment.Stretch;
        Content = _columns;
        Count();
    }

    /// <summary>The saves.</summary>
    public EntryList List { get; }

    /// <summary>The open save's pages. The application adds those it has, such as Overview, Creations, Values and Files.</summary>
    public PanelTabs Pages { get; }

    /// <summary>Replaces the saves.</summary>
    /// <param name="saves">The rows in the order of the card.</param>
    /// <param name="total">A text behind the counts, such as the size of all saves, or null.</param>
    public void SetSaves(IReadOnlyList<WorkspaceEntry> saves, Func<IStringCatalog, string>? total = null)
    {
        _total = total;
        List.SetEntries(saves);
    }

    /// <summary>Names the open save over its pages.</summary>
    public void ShowName(string name)
    {
        _name.Text = name;
        ToolTipService.SetToolTip(_name, name);
    }

    /// <inheritdoc />
    public void Dispose() => _columns.Dispose();

    private void Count()
    {
        int shown = List.Shown.Count, all = List.Total;
        Func<IStringCatalog, string> numbers = List.Kind is { CountKey: not null } kind
            ? catalog => kind.Count(catalog, shown, all)
            : _localization.SharedFormat("Entries.Count", shown, all);
        var total = _total;
        _localization.Bind(_count, TextBlock.TextProperty, total is null ? numbers : catalog => $"{numbers(catalog)} · {total(catalog)}");
    }
}
