// SPDX-License-Identifier: 0BSD
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.Core.Localization;
using Slfx77.Multitool.WinUI.Localization;
using Slfx77.Multitool.WinUI.Styles;

namespace Slfx77.Multitool.WinUI.Workspaces;

/// <summary>The script page: the files, the open file's nodes, and what the chosen one holds, over the line that exports them.</summary>
/// <remarks>The application fills both tables and the inspector's pages, and owns the export.</remarks>
public sealed partial class ScriptWorkspace : UserControl, IDisposable
{
    private readonly WorkspaceColumns _columns;
    private readonly PanelTabs _tabs;
    private readonly LocalizationController _localization;
    private readonly TextBlock _nodeTitle = WorkspacePane.Title(string.Empty);
    private readonly TextBlock _fileCount = Note();
    private readonly TextBlock _nodeCount = Note();
    private readonly TextBlock _status = PanelRow.Note(string.Empty);
    private readonly Border _statusRow;

    /// <summary>Composes the page.</summary>
    /// <param name="localization">The window's display language.</param>
    /// <param name="parts">What the application supplies.</param>
    /// <param name="automationPrefix">The stable automation prefix.</param>
    public ScriptWorkspace(LocalizationController localization, ScriptWorkspaceParts parts, string automationPrefix = "Scripts")
    {
        ArgumentNullException.ThrowIfNull(localization);
        ArgumentNullException.ThrowIfNull(parts);
        ArgumentException.ThrowIfNullOrWhiteSpace(automationPrefix);
        _localization = localization;
        var filesTitle = WorkspacePane.Title(string.Empty);
        localization.BindShared(filesTitle, TextBlock.TextProperty, "Scripts.Files");
        localization.BindShared(FileSearch, TextBox.PlaceholderTextProperty, "Scripts.SearchFiles");
        localization.BindShared(FileSearch, AutomationProperties.NameProperty, "Scripts.SearchFiles");
        NameNodes(localization.Shared("Scripts.Nodes"), localization.Shared("Scripts.SearchNodes"));
        AutomationProperties.SetAutomationId(FileSearch, automationPrefix + ".Files.Search");
        AutomationProperties.SetAutomationId(_fileCount, automationPrefix + ".Files.Count");
        AutomationProperties.SetAutomationId(NodeSearch, automationPrefix + ".Nodes.Search");
        AutomationProperties.SetAutomationId(_nodeCount, automationPrefix + ".Nodes.Count");
        var list = new WorkspacePane { Header = filesTitle, Body = Searchable(FileSearch, parts.FileCommand, parts.Files), Footer = _fileCount };
        list.EnableFold(localization, localization.Shared("Scripts.Files"), automationPrefix + ".Files.Fold", foldsRight: false);
        var main = new WorkspacePane
        {
            Header = parts.NodeCommand is null ? _nodeTitle : ModelStage.Head(_nodeTitle, parts.NodeCommand),
            Body = Searchable(NodeSearch, null, parts.Nodes),
            Footer = _nodeCount
        };
        main.UseCanvas();

        _tabs = new PanelTabs(localization, automationPrefix + ".Inspector");
        foreach (var page in parts.Pages)
        {
            _tabs.Add(page.Id, catalog => catalog.GetString(page.NameKey), page.Content, scrolls: false);
        }
        var panel = new WorkspacePane { Header = _tabs.Strip, Body = _tabs.Pages };
        panel.EnableFold(localization, localization.Shared("Scripts.Inspector"), automationPrefix + ".Inspector.Fold", foldsRight: true);
        _columns = new WorkspaceColumns(list, main, panel, parts.Sizes ?? new WorkspaceColumnSizes(List: 333, Main: 330, Panel: 399, ListMinimum: 240, MainMinimum: 260, PanelMinimum: 260));

        AutomationProperties.SetLiveSetting(_status, AutomationLiveSetting.Polite);
        AutomationProperties.SetAutomationId(_status, automationPrefix + ".Status");
        _statusRow = new Border
        {
            Child = _status,
            Padding = new Thickness(WorkspaceMetrics.Inset, 6, WorkspaceMetrics.Inset, 6),
            BorderThickness = new Thickness(0, 1, 0, 0),
            Visibility = Visibility.Collapsed
        }.Paint(Border.BorderBrushProperty, "ExploreDividerBrush").Paint(Border.BackgroundProperty, "ExplorePaneBrush");
        var root = new Grid();
        FrameworkElement[] rows = [_columns, _statusRow, Output];
        for (int row = 0; row < rows.Length; row++)
        {
            root.RowDefinitions.Add(new RowDefinition { Height = row == 0 ? new GridLength(1, GridUnitType.Star) : GridLength.Auto });
            Grid.SetRow(rows[row], row);
            root.Children.Add(rows[row]);
        }
        HorizontalContentAlignment = HorizontalAlignment.Stretch;
        VerticalContentAlignment = VerticalAlignment.Stretch;
        Content = root;
    }

    /// <summary>The inspector's pages: which one shows, its changes, and which pages apply to the open file.</summary>
    public PanelTabs Pages => _tabs;

    /// <summary>The name filter over the files.</summary>
    public TextBox FileSearch { get; } = new() { MinWidth = 0 };

    /// <summary>The filter over the nodes.</summary>
    public TextBox NodeSearch { get; } = new() { MinWidth = 0 };

    /// <summary>The line under the panes: where exports go, and the commands that run them.</summary>
    public OutputBar Output { get; } = new();

    /// <summary>The count under the files, for example "26 files".</summary>
    public string FileCount
    {
        get => _fileCount.Text;
        set => _fileCount.Text = value;
    }

    /// <summary>The count under the nodes, for example "713 nodes".</summary>
    public string NodeCount
    {
        get => _nodeCount.Text;
        set => _nodeCount.Text = value;
    }

    /// <summary>One short line about an export; empty hides it.</summary>
    public string Status
    {
        get => _status.Text;
        set
        {
            ArgumentNullException.ThrowIfNull(value);
            _status.Text = value;
            _statusRow.Visibility = value.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
        }
    }

    /// <summary>Names what the open file holds, such as Lines or Objects, in place of Nodes.</summary>
    /// <param name="title">Reads the localized title.</param>
    /// <param name="searchHint">Reads what the search box searches.</param>
    public void NameNodes(Func<IStringCatalog, string> title, Func<IStringCatalog, string> searchHint)
    {
        _localization.Bind(_nodeTitle, TextBlock.TextProperty, title);
        _localization.Bind(NodeSearch, TextBox.PlaceholderTextProperty, searchHint);
        _localization.Bind(NodeSearch, AutomationProperties.NameProperty, searchHint);
    }

    /// <summary>A search box, and a command beside it, over content that fills the rest.</summary>
    internal static Grid Searchable(TextBox search, FrameworkElement? command, params FrameworkElement[] content)
    {
        var top = new Grid
        {
            ColumnSpacing = command is null ? 0 : WorkspaceMetrics.Gap,
            Padding = new Thickness(WorkspaceMetrics.Inset),
            Children = { search },
            ColumnDefinitions = { new ColumnDefinition(), new ColumnDefinition { Width = GridLength.Auto } }
        };
        if (command is not null)
        {
            Grid.SetColumn(command, 1);
            top.Children.Add(command);
        }
        var body = new Grid { RowDefinitions = { new RowDefinition { Height = GridLength.Auto }, new RowDefinition() }, Children = { top } };
        foreach (var part in content)
        {
            Grid.SetRow(part, 1);
            body.Children.Add(part);
        }
        return body;
    }

    /// <summary>Unfolds the inspector and opens one of its pages.</summary>
    /// <returns>False when the application left that page out.</returns>
    public bool ShowPage(string id)
    {
        if (!_tabs.Select(id))
        {
            return false;
        }
        _columns.Panel!.IsOpen = true;
        return true;
    }

    /// <summary>Stops resizing.</summary>
    public void Dispose() => _columns.Dispose();

    private static TextBlock Note() => new() { Style = (Style)Application.Current.Resources["ExploreMetadataStyle"] };
}
