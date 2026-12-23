// SPDX-License-Identifier: 0BSD
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Slfx77.Multitool.Core.Navigation;
using Slfx77.Multitool.WinUI.Localization;
using Slfx77.Multitool.WinUI.Shell;
using Windows.System;

namespace Slfx77.Multitool.WinUI.Workspaces;

/// <summary>The Records page of every application: record types, the comparison table and the selected record.</summary>
/// <remarks>
///     The application fills the table and the record for the type and row a person opens. Simple list narrows the table
///     to names and gives the selected record the remaining width.
/// </remarks>
public sealed partial class RecordWorkspace : UserControl, IRecordHistoryOwner, IDisposable
{
    private readonly RecordToolbar _toolbar;
    private readonly RecordTypeList _types;
    private readonly PanelTabs _tabs;
    private readonly WorkspaceColumns _columns;
    private readonly TextBlock _status = new();
    private readonly bool _hasHistory;
    private readonly List<string> _panels = ["Details"];
    private readonly TitleBarRecordHistory? _titleBar;
    private EventHandler? _historyChanged;
    private bool _openingPanel;

    /// <summary>Composes the page.</summary>
    /// <param name="localization">The window's display language.</param>
    /// <param name="parts">The parts this application has.</param>
    /// <param name="automationPrefix">The stable automation prefix.</param>
    public RecordWorkspace(LocalizationController localization, RecordWorkspaceParts parts, string automationPrefix = "Records")
    {
        ArgumentNullException.ThrowIfNull(localization);
        ArgumentNullException.ThrowIfNull(parts);
        ArgumentException.ThrowIfNullOrWhiteSpace(automationPrefix);
        _hasHistory = parts.HasHistory;
        _types = new RecordTypeList(localization, parts.Types, automationPrefix + ".Types", parts.HasAllTypes);
        _types.SelectionChanged += (_, _) => TypeChanged?.Invoke(this, EventArgs.Empty);
        var title = WorkspacePane.Title(string.Empty);
        var listName = parts.ListTitle ?? Text("Records.Types");
        localization.Bind(title, TextBlock.TextProperty, listName);
        var list = new WorkspacePane { Body = _types };
        if (parts.ListCommand is { } command)
        {
            var bar = new Grid();
            bar.ColumnDefinitions.Add(new ColumnDefinition());
            bar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            bar.Children.Add(title);
            Grid.SetColumn((FrameworkElement)command, 1);
            bar.Children.Add(command);
            list.Header = bar;
        }
        else
        {
            list.Header = title;
            list.EnableFold(localization, listName, automationPrefix + ".Types.Fold", foldsRight: false);
        }

        _toolbar = new RecordToolbar(localization, parts, automationPrefix);
        _toolbar.Search.TextChanged += (_, _) => SearchChanged?.Invoke(this, EventArgs.Empty);
        _toolbar.Back.Click += (_, _) => BackRequested?.Invoke(this, EventArgs.Empty);
        _toolbar.Forward.Click += (_, _) => ForwardRequested?.Invoke(this, EventArgs.Empty);
        _toolbar.Views.SelectionChanged += (_, _) => OnViewChanged();
        _toolbar.Order.SelectionChanged += (_, _) => ViewChanged?.Invoke(this, EventArgs.Empty);
        _status.Style = (Style)Application.Current.Resources["ExploreMetadataStyle"];
        AutomationProperties.SetLiveSetting(_status, AutomationLiveSetting.Polite);
        AutomationProperties.SetAutomationId(_status, automationPrefix + ".Status");
        var main = new WorkspacePane { Header = _toolbar, Body = parts.Table, Footer = _status };
        main.UseCanvas();

        _tabs = new PanelTabs(localization, automationPrefix + ".Panel");
        _tabs.Add("Details", Text("Records.Panel.Details"), parts.Details);
        if (parts.Links is not null)
        {
            _tabs.Add("Links", Text("Records.Panel.Links"), parts.Links);
            _panels.Add("Links");
        }
        if (parts.Columns is not null)
        {
            _tabs.Add("Columns", Text("Records.Panel.Columns"), parts.Columns);
            _panels.Add("Columns");
        }
        foreach (var page in parts.Pages)
        {
            _tabs.Add(page.Id, catalog => catalog.GetString(page.NameKey), page.Content);
        }
        _tabs.SelectionChanged += (_, _) =>
        {
            if (!_openingPanel && _tabs.SelectedId is { } id)
            {
                PanelPicked?.Invoke(this, id);
            }
        };
        // A panel with one page needs a title, not a strip with one tab.
        var name = WorkspacePane.Title(string.Empty);
        localization.BindShared(name, TextBlock.TextProperty, "Records.Panel.Details");
        var panel = new WorkspacePane { Header = parts.Links is null && parts.Columns is null && parts.Pages.Count == 0 ? name : _tabs.Strip, Body = _tabs.Pages };
        panel.EnableFold(localization, Text("Records.Panel.Name"), automationPrefix + ".Panel.Fold", foldsRight: true);
        _columns = new WorkspaceColumns(list, main, panel, parts.Sizes ?? new WorkspaceColumnSizes(List: 200, Panel: 287, Main: 575));
        HorizontalContentAlignment = HorizontalAlignment.Stretch;
        VerticalContentAlignment = VerticalAlignment.Stretch;
        Content = _columns;
        if (_hasHistory)
        {
            KeyDown += OnKeyDown;
            // While the page is on screen in a window whose title bar takes Back and Forward, the buttons stand
            // there, as in BMT, and the toolbar has none. Hidden, closed or in a window without them, the toolbar
            // keeps its own.
            var titleBar = _titleBar = new TitleBarRecordHistory(this, this);
            titleBar.Changed += (_, _) => _toolbar.ShowHistory(!titleBar.InTitleBar);
            _toolbar.ShowHistory(!titleBar.InTitleBar);
        }

        Func<Core.Localization.IStringCatalog, string> Text(string key) => localization.Shared(key);
    }

    /// <summary>Raised when the person opens another record type.</summary>
    public event EventHandler? TypeChanged;

    /// <summary>Raised while the person types in the search box.</summary>
    public event EventHandler? SearchChanged;

    /// <summary>Raised after Simple list, Detailed view or the simple list's order changed.</summary>
    public event EventHandler? ViewChanged;

    /// <summary>Raised by the Back button and Alt+Left.</summary>
    public event EventHandler? BackRequested;

    /// <summary>Raised by the Forward button and Alt+Right.</summary>
    public event EventHandler? ForwardRequested;

    /// <summary>Raised with the page's identity when the person opens another page of the record's pane.</summary>
    /// <remarks>Not raised by <see cref="ShowPanel" /> or <see cref="ShowPages" />, so an application can remember the person's choice.</remarks>
    public event EventHandler<string>? PanelPicked;

    /// <summary>The open record type. Setting it selects the row without raising <see cref="TypeChanged" />.</summary>
    public string? SelectedType
    {
        get => _types.SelectedId;
        set => _types.SelectedId = value;
    }

    /// <summary>The text in the search box.</summary>
    public string SearchText
    {
        get => _toolbar.Search.Text;
        set => _toolbar.Search.Text = value;
    }

    /// <summary>The search box's hint, for example "Find in NPCs".</summary>
    public string SearchHint
    {
        get => _toolbar.Search.PlaceholderText;
        set
        {
            _toolbar.Search.PlaceholderText = value;
            AutomationProperties.SetName(_toolbar.Search, value);
        }
    }

    /// <summary>The counts under the table.</summary>
    public string Status
    {
        get => _status.Text;
        set => _status.Text = value;
    }

    /// <summary>Whether the table shows names only.</summary>
    public bool IsSimpleList
    {
        get => _toolbar.Views.Items.Count > 0 && ReferenceEquals(_toolbar.Views.SelectedItem, _toolbar.Views.Items[0]);
        set
        {
            if (_toolbar.Views.Items.Count > 0)
            {
                _toolbar.Views.SelectedItem = _toolbar.Views.Items[value ? 0 : 1];
            }
        }
    }

    /// <summary>The chosen order of the simple list, by position.</summary>
    public int SimpleOrder => Math.Max(0, _toolbar.Order.SelectedIndex);

    /// <summary>Enables Back and Forward, in the window's title bar or, without one that takes them, in the toolbar.</summary>
    public void SetHistory(bool canGoBack, bool canGoForward)
    {
        _toolbar.Back.IsEnabled = canGoBack;
        _toolbar.Forward.IsEnabled = canGoForward;
        _historyChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>True: the title bar reads the page's history only while the page is on screen.</summary>
    bool IRecordHistoryOwner.OwnsRecordNavigation => true;

    /// <inheritdoc />
    bool IRecordHistoryOwner.CanGoBack => _toolbar.Back.IsEnabled;

    /// <inheritdoc />
    bool IRecordHistoryOwner.CanGoForward => _toolbar.Forward.IsEnabled;

    /// <inheritdoc />
    event EventHandler? IRecordHistoryOwner.HistoryChanged
    {
        add => _historyChanged += value;
        remove => _historyChanged -= value;
    }

    /// <summary>The title bar's Back: asks the page for the record opened before.</summary>
    void IRecordHistoryOwner.GoBack()
    {
        if (_toolbar.Back.IsEnabled)
        {
            BackRequested?.Invoke(this, EventArgs.Empty);
        }
    }

    /// <summary>The title bar's Forward: asks the page for the record opened after.</summary>
    void IRecordHistoryOwner.GoForward()
    {
        if (_toolbar.Forward.IsEnabled)
        {
            ForwardRequested?.Invoke(this, EventArgs.Empty);
        }
    }

    /// <summary>Unfolds the record's pane and opens Details, Links or Columns.</summary>
    /// <returns>False when the application left that page out.</returns>
    public bool ShowPanel(string page)
    {
        _openingPanel = true;
        try
        {
            if (!_tabs.Select(page))
            {
                return false;
            }
        }
        finally
        {
            _openingPanel = false;
        }
        _columns.Panel!.IsOpen = true;
        return true;
    }

    /// <summary>Offers only some of the application's own pages beside Details, Links and Columns, for the open record.</summary>
    /// <param name="pages">The identities of the application's pages that apply to the open record.</param>
    public void ShowPages(IEnumerable<string> pages)
    {
        ArgumentNullException.ThrowIfNull(pages);
        _openingPanel = true;
        try
        {
            _tabs.ShowOnly([.. _panels, .. pages]);
        }
        finally
        {
            _openingPanel = false;
        }
    }

    /// <summary>Shows the top of Details again, after another record filled it.</summary>
    public void ScrollDetailsToTop() => _tabs.ScrollToTop("Details");

    /// <summary>Stops the page's resizing and releases the title bar's Back and Forward; the application keeps its parts.</summary>
    public void Dispose()
    {
        _titleBar?.Dispose();
        _columns.Dispose();
    }

    private void OnViewChanged()
    {
        bool simple = IsSimpleList;
        _toolbar.ShowOrder(simple);
        _columns.FavorsPanel = simple;
        ViewChanged?.Invoke(this, EventArgs.Empty);
    }

    private void OnKeyDown(object sender, KeyRoutedEventArgs args)
    {
        // The title bar's buttons answer Alt+Left and Alt+Right themselves.
        if (_titleBar is { InTitleBar: true } || args.Key is not (VirtualKey.Left or VirtualKey.Right) ||
            !args.KeyStatus.IsMenuKeyDown)
        {
            return;
        }
        bool back = args.Key == VirtualKey.Left;
        if (!(back ? _toolbar.Back : _toolbar.Forward).IsEnabled)
        {
            return;
        }
        args.Handled = true;
        (back ? BackRequested : ForwardRequested)?.Invoke(this, EventArgs.Empty);
    }
}
