// SPDX-License-Identifier: 0BSD
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.Core.Localization;
using Slfx77.Multitool.WinUI.Localization;

namespace Slfx77.Multitool.WinUI.Workspaces;

/// <summary>
///     The page of a tool: its paths in one label column, a bar of filters and commands, the content, and a footer with the
///     state at the left and the commands that run the tool at the right. Options stand in a panel that folds away.
/// </summary>
/// <remarks>The application owns the paths, the work and every command; parts it leaves out take no space.</remarks>
public sealed partial class ToolWorkspace : UserControl, IDisposable
{
    private readonly ContentPresenter _body = new()
    {
        HorizontalContentAlignment = HorizontalAlignment.Stretch,
        VerticalContentAlignment = VerticalAlignment.Stretch
    };
    private readonly WorkspaceColumns _columns;
    private readonly FieldRows _fields;
    private readonly ProgressBar _progress = new()
    {
        Width = 120,
        VerticalAlignment = VerticalAlignment.Center,
        Visibility = Visibility.Collapsed,
        Margin = new Thickness(0, 0, WorkspaceMetrics.Inset, 0)
    };

    /// <summary>Composes an empty page.</summary>
    /// <param name="localization">The window's display language.</param>
    /// <param name="automationPrefix">The tool's stable automation prefix.</param>
    /// <param name="hasOptions">Whether the tool has options or details at the right.</param>
    /// <param name="sizes">Starting and minimum widths, or null for the usual ones.</param>
    /// <param name="panelName">Names the panel, or null for Options.</param>
    public ToolWorkspace(LocalizationController localization, string automationPrefix, bool hasOptions = true, WorkspaceColumnSizes? sizes = null,
        Func<IStringCatalog, string>? panelName = null)
    {
        ArgumentNullException.ThrowIfNull(localization);
        ArgumentException.ThrowIfNullOrWhiteSpace(automationPrefix);
        _fields = new FieldRows(localization, automationPrefix);
        var resources = Application.Current.Resources;
        Status.TextWrapping = TextWrapping.Wrap;
        Status.MaxLines = 2;
        AutomationProperties.SetAutomationId(Status, automationPrefix + ".Status");
        AutomationProperties.SetLiveSetting(Status, AutomationLiveSetting.Polite);
        AutomationProperties.SetAutomationId(Bar.Count, automationPrefix + ".Count");
        localization.BindShared(_progress, AutomationProperties.NameProperty, "Tool.Progress");

        var foot = new Grid { Style = (Style)resources["WorkspaceActionBarStyle"], ColumnSpacing = 0 };
        Actions.Margin = new Thickness(WorkspaceMetrics.Inset, 0, 0, 0);
        foreach (var width in new[] { GridLength.Auto, new GridLength(1, GridUnitType.Star), GridLength.Auto })
        {
            foot.ColumnDefinitions.Add(new ColumnDefinition { Width = width });
        }
        Grid.SetColumn(Status, 1);
        Grid.SetColumn(Actions, 2);
        foot.Children.Add(_progress);
        foot.Children.Add(Status);
        foot.Children.Add(Actions);

        var main = new Grid { Style = (Style)resources["WorkspaceCanvasStyle"] };
        FrameworkElement[] rows = [_fields, Bar, _body, foot];
        for (var row = 0; row < rows.Length; row++)
        {
            main.RowDefinitions.Add(new RowDefinition { Height = rows[row] == _body ? new GridLength(1, GridUnitType.Star) : GridLength.Auto });
            Grid.SetRow(rows[row], row);
            main.Children.Add(rows[row]);
        }

        WorkspacePane? panel = null;
        if (hasOptions)
        {
            var title = WorkspacePane.Title(string.Empty);
            panelName ??= localization.Shared("Tool.Options");
            localization.Bind(title, TextBlock.TextProperty, panelName);
            panel = new WorkspacePane
            {
                Header = title,
                Body = new ScrollViewer
                {
                    Content = Options,
                    HorizontalScrollMode = ScrollMode.Disabled,
                    HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled
                }
            };
            panel.EnableFold(localization, panelName, automationPrefix + ".Options.Fold", foldsRight: true);
        }

        _columns = new WorkspaceColumns(null, main, panel, sizes ?? new WorkspaceColumnSizes(Panel: 300, PanelMinimum: 240, MainMinimum: 420));
        HorizontalContentAlignment = HorizontalAlignment.Stretch;
        VerticalContentAlignment = VerticalAlignment.Stretch;
        Content = _columns;
    }

    /// <summary>The folding panel at the right, or null for a page without one; its fold tells a preview when to stop.</summary>
    public WorkspacePane? Panel => _columns.Panel;

    /// <summary>The commands that run the tool, the main one last.</summary>
    public StackPanel Actions { get; } = new() { Orientation = Orientation.Horizontal, Spacing = WorkspaceMetrics.Gap };

    /// <summary>Filters, commands and the count over the content.</summary>
    public ToolBar Bar { get; } = new();

    /// <summary>The tool's table, log or pages, up to the pane's edges.</summary>
    public object? Body
    {
        get => _body.Content;
        set => _body.Content = value;
    }

    /// <summary>The panel's groups in order, each a <see cref="PanelSection" />.</summary>
    public StackPanel Options { get; } = new();

    /// <summary>The state at the left of the footer. Keep it to one short line.</summary>
    public TextBlock Status { get; } = PanelRow.Note(string.Empty);

    /// <summary>How much of a run is done, from 0 to 1, or null while nothing runs.</summary>
    public double? Progress
    {
        get;
        set
        {
            field = value;
            _progress.Visibility = value is null ? Visibility.Collapsed : Visibility.Visible;
            _progress.Value = 100 * Math.Clamp(value ?? 0, 0, 1);
        }
    }

    /// <summary>Appends a line to the paths at the top.</summary>
    /// <param name="id">The line's stable identity, also used for automation.</param>
    /// <param name="label">Reads the localized label, which also names the control.</param>
    /// <param name="control">A path box, a list or a line of facts; it takes the width.</param>
    /// <param name="commands">Commands after it, such as Browse.</param>
    /// <returns>The line, to hide while it doesn't apply.</returns>
    public FrameworkElement AddField(string id, Func<IStringCatalog, string> label, FrameworkElement control, params FrameworkElement[] commands) =>
        _fields.Add(id, label, control, commands);

    /// <summary>Stops resizing.</summary>
    public void Dispose() => _columns.Dispose();
}
