// SPDX-License-Identifier: 0BSD
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.Core.Browsing;
using Slfx77.Multitool.Core.Localization;
using Slfx77.Multitool.Core.Settings;
using Slfx77.Multitool.WinUI.Browsing;
using Slfx77.Multitool.WinUI.Localization;

namespace Slfx77.Multitool.WinUI.Workspaces;

/// <summary>A page that looks through files: where and for what, what was found, its preview and facts, and the line that exports it.</summary>
/// <remarks>The application runs the scan, fills the table and the gallery, and owns the export.</remarks>
public sealed partial class ScanWorkspace : UserControl, IAsyncDisposable
{
    private readonly ScanWorkspaceParts _parts;
    private readonly LocalizationController _localization;
    private readonly FieldRows _fields;
    private readonly BrowserViewSelector _views = new() { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(WorkspaceMetrics.Inset, 0, WorkspaceMetrics.Inset, 0) };
    private readonly TextBlock _count = new() { Style = (Style)Application.Current.Resources["ExploreMetadataStyle"] };
    private readonly WorkspaceColumns _columns;

    /// <summary>Composes the page; call <see cref="InitializeAsync" /> once before the first result.</summary>
    /// <param name="localization">The window's display language.</param>
    /// <param name="parts">What the application supplies.</param>
    /// <param name="automationPrefix">The stable automation prefix.</param>
    public ScanWorkspace(LocalizationController localization, ScanWorkspaceParts parts, string automationPrefix = "Scan")
    {
        ArgumentNullException.ThrowIfNull(localization);
        ArgumentNullException.ThrowIfNull(parts);
        ArgumentException.ThrowIfNullOrWhiteSpace(automationPrefix);
        (_localization, _parts) = (localization, parts);
        _fields = new FieldRows(localization, automationPrefix);
        AutomationProperties.SetAutomationId(_fields.Result, automationPrefix + ".Result");
        AutomationProperties.SetAutomationId(Search, automationPrefix + ".Search");
        AutomationProperties.SetAutomationId(_count, automationPrefix + ".Count");
        localization.Bind(Search, TextBox.PlaceholderTextProperty, parts.SearchHint);
        localization.Bind(Search, AutomationProperties.NameProperty, parts.SearchHint);
        _views.UseLabels();
        if (parts.Gallery is { } gallery)
        {
            gallery.UseExploreTiles(squareArtwork: true, inset: WorkspaceMetrics.Inset);
            gallery.ViewMode = BrowserViewMode.List;
            gallery.ViewModeChanged += (_, _) => ShowView();
        }

        var list = new WorkspacePane { Header = Heading(), Body = List(), Footer = _count };
        if (parts is { Gallery: null, ListTitle: { } name })
        {
            list.EnableFold(localization, name, automationPrefix + ".List.Fold", foldsRight: false);
        }
        var title = WorkspacePane.Title(string.Empty);
        var details = localization.Shared("Browser.View.Details");
        localization.Bind(title, TextBlock.TextProperty, details);
        var panel = new WorkspacePane
        {
            Header = title,
            Body = new ScrollViewer { Content = parts.Details, HorizontalScrollMode = ScrollMode.Disabled, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled }
        };
        panel.EnableFold(localization, details, automationPrefix + ".Details.Fold", foldsRight: true);
        _columns = new WorkspaceColumns(list, parts.Stage, panel, parts.Sizes ?? new WorkspaceColumnSizes(List: 383, Panel: 244, Main: 435, ListMinimum: 240, MainMinimum: 260, PanelMinimum: 220));

        var root = new Grid();
        FrameworkElement[] rows = [_fields, _columns, Output];
        for (int row = 0; row < rows.Length; row++)
        {
            root.RowDefinitions.Add(new RowDefinition { Height = row == 1 ? new GridLength(1, GridUnitType.Star) : GridLength.Auto });
            Grid.SetRow(rows[row], row);
            root.Children.Add(rows[row]);
        }
        HorizontalContentAlignment = HorizontalAlignment.Stretch;
        VerticalContentAlignment = VerticalAlignment.Stretch;
        Content = root;
        ShowView();
    }

    /// <summary>Filters what was found.</summary>
    public TextBox Search { get; } = new() { MinWidth = 0 };

    /// <summary>The line under the panes: where exports go, and the commands that run them.</summary>
    public OutputBar Output { get; } = new();

    /// <summary>One short line about the scan under its fields, for example "53 results · 100 containers".</summary>
    public string Result
    {
        get => _fields.Result.Text;
        set => _fields.Result.Text = value;
    }

    /// <summary>The count under the results, for example "53 of 53 shown".</summary>
    public string Count
    {
        get => _count.Text;
        set => _count.Text = value;
    }

    /// <summary>Connects the Details and Thumbnails buttons and their saved choice.</summary>
    /// <param name="settings">The application's saved view, or null to keep none.</param>
    public Task InitializeAsync(BrowserViewSettings? settings = null) =>
        _parts.Gallery is { } gallery ? _views.InitializeAsync(gallery, _localization, settings) : Task.CompletedTask;

    /// <summary>Appends a line to the fields at the top.</summary>
    /// <param name="id">The line's stable identity, also used for automation.</param>
    /// <param name="label">Reads the localized label, which also names the control.</param>
    /// <param name="control">A path box or a line of choices; it takes the width.</param>
    /// <param name="commands">Commands after it, such as Browse.</param>
    /// <returns>The line, to hide while it doesn't apply.</returns>
    public FrameworkElement AddField(string id, Func<IStringCatalog, string> label, FrameworkElement control, params FrameworkElement[] commands) =>
        _fields.Add(id, label, control, commands);

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        _columns.Dispose();
        await _views.DisposeAsync();
        _parts.Gallery?.Dispose();
    }

    private FrameworkElement Heading()
    {
        FrameworkElement heading = _views;
        if (_parts.Gallery is null)
        {
            var title = WorkspacePane.Title(string.Empty);
            if (_parts.ListTitle is { } name)
            {
                _localization.Bind(title, TextBlock.TextProperty, name);
            }
            heading = title;
        }

        return _parts.ListCommand is { } command ? ModelStage.Head(heading, command) : heading;
    }

    private Grid List()
    {
        var rows = ScriptWorkspace.Searchable(Search, null, _parts.Gallery is { } gallery ? [_parts.Table, gallery] : [_parts.Table]);
        if (_parts.Kinds is not { } kinds)
        {
            return rows;
        }
        kinds.HorizontalAlignment = HorizontalAlignment.Stretch;
        kinds.Margin = new Thickness(WorkspaceMetrics.Inset, WorkspaceMetrics.Inset, WorkspaceMetrics.Inset, 0);
        Grid.SetRow(rows, 1);
        return new Grid { RowDefinitions = { new RowDefinition { Height = GridLength.Auto }, new RowDefinition() }, Children = { kinds, rows } };
    }

    private void ShowView()
    {
        if (_parts.Gallery is not { } gallery)
        {
            return;
        }
        bool pictures = gallery.ViewMode == BrowserViewMode.Thumbnails;
        gallery.Visibility = pictures ? Visibility.Visible : Visibility.Collapsed;
        _parts.Table.Visibility = pictures ? Visibility.Collapsed : Visibility.Visible;
    }
}
