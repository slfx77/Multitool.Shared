// SPDX-License-Identifier: 0BSD
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.Core.Localization;
using Slfx77.Multitool.WinUI.Localization;

namespace Slfx77.Multitool.WinUI.Workspaces;

/// <summary>The model viewer of a tool: its files, the open model, and pages with its facts and exports.</summary>
/// <remarks>The application owns the list, the 3D view and every command.</remarks>
public sealed partial class ModelWorkspace : UserControl, IDisposable
{
    private readonly WorkspaceColumns _columns;
    private readonly FieldRows _fields;
    private readonly TextBlock _status = new();
    private readonly PanelTabs _tabs;

    /// <summary>Composes the page.</summary>
    /// <param name="localization">The window's display language.</param>
    /// <param name="files">The table or tree of models, up to the pane's edges.</param>
    /// <param name="stage">The open model.</param>
    /// <param name="pages">The side panel's pages in order, such as Info, Display, Export, Render and Animation.</param>
    /// <param name="automationPrefix">The stable automation prefix.</param>
    /// <param name="sizes">Starting and minimum widths, or null for the usual ones.</param>
    public ModelWorkspace(LocalizationController localization, UIElement files, ModelStage stage, IReadOnlyList<WorkspacePage> pages,
        string automationPrefix = "Models", WorkspaceColumnSizes? sizes = null)
    {
        ArgumentNullException.ThrowIfNull(localization);
        ArgumentNullException.ThrowIfNull(files);
        ArgumentNullException.ThrowIfNull(stage);
        ArgumentNullException.ThrowIfNull(pages);
        ArgumentException.ThrowIfNullOrWhiteSpace(automationPrefix);
        Stage = stage;
        _fields = new FieldRows(localization, automationPrefix);
        _status.Style = (Style)Application.Current.Resources["ExploreMetadataStyle"];
        AutomationProperties.SetLiveSetting(_status, AutomationLiveSetting.Polite);
        AutomationProperties.SetAutomationId(_status, automationPrefix + ".Status");
        AutomationProperties.SetAutomationId(Search, automationPrefix + ".Search");
        localization.BindShared(Search, TextBox.PlaceholderTextProperty, "Models.Search");
        localization.BindShared(Search, AutomationProperties.NameProperty, "Models.Search");

        var browse = new Grid { RowDefinitions = { new RowDefinition { Height = GridLength.Auto }, new RowDefinition() } };
        browse.Children.Add(new Border { Child = Search, Padding = new Thickness(WorkspaceMetrics.Inset) });
        Grid.SetRow((FrameworkElement)files, 1);
        browse.Children.Add(files);
        var title = WorkspacePane.Title(string.Empty);
        localization.BindShared(title, TextBlock.TextProperty, "Models.Title");
        var list = new WorkspacePane { Header = title, Body = browse, Footer = _status };
        list.EnableFold(localization, localization.Shared("Models.Title"), automationPrefix + ".List.Fold", foldsRight: false);

        _tabs = new PanelTabs(localization, automationPrefix + ".Panel");
        foreach (var page in pages)
        {
            _tabs.Add(page.Id, catalog => catalog.GetString(page.NameKey), page.Content);
        }
        var panel = new WorkspacePane { Header = _tabs.Strip, Body = _tabs.Pages };
        panel.EnableFold(localization, localization.Shared("Models.Panel"), automationPrefix + ".Panel.Fold", foldsRight: true);
        _columns = new WorkspaceColumns(list, stage, panel, sizes ?? new WorkspaceColumnSizes(List: 234, Panel: 298, Main: 530));

        var root = new Grid { RowDefinitions = { new RowDefinition { Height = GridLength.Auto }, new RowDefinition() } };
        Grid.SetRow(_columns, 1);
        root.Children.Add(_fields);
        root.Children.Add(_columns);
        HorizontalContentAlignment = HorizontalAlignment.Stretch;
        VerticalContentAlignment = VerticalAlignment.Stretch;
        Content = root;
    }

    /// <summary>The name filter over the files.</summary>
    public TextBox Search { get; } = new() { MinWidth = 0 };

    /// <summary>The open model.</summary>
    public ModelStage Stage { get; }

    /// <summary>The count under the files, for example "11 files".</summary>
    public string Status
    {
        get => _status.Text;
        set => _status.Text = value;
    }

    /// <summary>Adds a line over the panes, such as where the textures come from.</summary>
    /// <param name="id">The line's stable identity, also used for automation.</param>
    /// <param name="label">Reads the localized label, which also names the control.</param>
    /// <param name="control">The control that takes the width.</param>
    /// <param name="commands">Commands after it, such as Browse.</param>
    /// <returns>The line, to hide while it doesn't apply.</returns>
    public FrameworkElement AddField(string id, Func<IStringCatalog, string> label, FrameworkElement control, params FrameworkElement[] commands) =>
        _fields.Add(id, label, control, commands);

    /// <summary>Unfolds the side panel and opens one of its pages.</summary>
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
}
