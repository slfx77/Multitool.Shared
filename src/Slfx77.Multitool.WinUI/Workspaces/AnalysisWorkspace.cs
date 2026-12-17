// SPDX-License-Identifier: 0BSD
using Slfx77.Multitool.WinUI.Styles;
using System.Globalization;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Slfx77.Multitool.WinUI.Localization;

namespace Slfx77.Multitool.WinUI.Workspaces;

/// <summary>
///     The page before a long analysis, such as Unused Content: the categories it will fill, its options with their cost,
///     and its steps while it runs. The results then show in a <see cref="RecordWorkspace" /> with the same list.
/// </summary>
public sealed partial class AnalysisWorkspace : UserControl, IDisposable
{
    private readonly LocalizationController _localization;
    private readonly WorkspaceColumns _columns;
    private readonly Dictionary<string, CheckBox> _options = [];
    private readonly List<AnalysisOption> _choices;
    private readonly ComboBox _compare = new() { HorizontalAlignment = HorizontalAlignment.Stretch };
    private readonly Button _analyze = new() { MinWidth = 140, VerticalAlignment = VerticalAlignment.Bottom };
    private readonly Button _cancel = new() { Visibility = Visibility.Collapsed };
    private readonly TextBlock _estimate = Muted();
    private readonly ProgressBar _progress = new() { Visibility = Visibility.Collapsed };
    private readonly StackPanel _steps = new() { Spacing = 2, Visibility = Visibility.Collapsed };

    /// <summary>Composes the page.</summary>
    /// <param name="localization">The window's display language.</param>
    /// <param name="parts">The options and categories of this application.</param>
    /// <param name="automationPrefix">The stable automation prefix.</param>
    public AnalysisWorkspace(LocalizationController localization, AnalysisWorkspaceParts parts, string automationPrefix = "Unused")
    {
        ArgumentNullException.ThrowIfNull(localization);
        ArgumentNullException.ThrowIfNull(parts);
        ArgumentException.ThrowIfNullOrWhiteSpace(automationPrefix);
        _localization = localization;
        _choices = [.. parts.Options];
        var listTitle = WorkspacePane.Title(string.Empty);
        localization.Bind(listTitle, TextBlock.TextProperty, parts.ListTitle);
        var list = new WorkspacePane
        {
            Header = listTitle,
            Body = new RecordTypeList(localization, parts.Categories, automationPrefix + ".Outline") { IsEnabled = false, Opacity = .55 }
        };

        var page = new StackPanel { Spacing = WorkspaceMetrics.Inset, Padding = new Thickness(WorkspaceMetrics.Inset) };
        if (parts.Scope is { } scope)
        {
            var line = Muted();
            line.Text = scope;
            page.Children.Add(line);
        }
        var options = new StackPanel { Spacing = WorkspaceMetrics.Gap };
        foreach (var option in _choices)
        {
            options.Children.Add(Card(option, automationPrefix));
        }
        page.Children.Add(options);
        page.Children.Add(Run(parts, automationPrefix));
        page.Children.Add(_estimate);
        AutomationProperties.SetLiveSetting(_progress, AutomationLiveSetting.Polite);
        page.Children.Add(_progress);
        page.Children.Add(_steps);
        localization.BindShared(_cancel, ContentControl.ContentProperty, "Analysis.Cancel");
        AutomationProperties.SetAutomationId(_cancel, automationPrefix + ".Cancel");
        _cancel.Click += (_, _) => CancelRequested?.Invoke(this, EventArgs.Empty);
        page.Children.Add(_cancel);

        var title = WorkspacePane.Title(string.Empty);
        localization.Bind(title, TextBlock.TextProperty, parts.Title);
        var main = new WorkspacePane { Header = title, Body = new ScrollViewer { Content = page } };
        main.UseCanvas();
        _columns = new WorkspaceColumns(list, main, null, new WorkspaceColumnSizes(List: 240, Main: 823));
        HorizontalContentAlignment = HorizontalAlignment.Stretch;
        VerticalContentAlignment = VerticalAlignment.Stretch;
        Content = _columns;
    }

    /// <summary>Raised by Analyze.</summary>
    public event EventHandler? AnalyzeRequested;

    /// <summary>Raised by Cancel while the steps show.</summary>
    public event EventHandler? CancelRequested;

    /// <summary>Raised when an option or the comparison changed, so the application can give a new <see cref="Estimate" />.</summary>
    public event EventHandler? OptionsChanged;

    /// <summary>The chosen comparison, 0 for none.</summary>
    public int Comparison => Math.Max(0, _compare.SelectedIndex);

    /// <summary>How long the chosen analysis takes.</summary>
    public string Estimate
    {
        get => _estimate.Text;
        set => _estimate.Text = value;
    }

    /// <summary>Whether an option is checked.</summary>
    /// <param name="id">The option.</param>
    public bool IsOn(string id) => _options[id].IsChecked == true;

    /// <summary>Shows the analysis at one of its steps, or the options again when nothing runs.</summary>
    /// <param name="steps">The names of the steps.</param>
    /// <param name="current">The running step, or -1 when nothing runs.</param>
    public void ShowStep(IReadOnlyList<string> steps, int current)
    {
        ArgumentNullException.ThrowIfNull(steps);
        bool running = current >= 0;
        foreach (var option in _choices)
        {
            _options[option.Id].IsEnabled = !running && option.IsEnabled;
        }
        _compare.IsEnabled = _analyze.IsEnabled = !running;
        _progress.Visibility = _steps.Visibility = _cancel.Visibility = running ? Visibility.Visible : Visibility.Collapsed;
        (_progress.Maximum, _progress.Value) = (Math.Max(1, steps.Count), Math.Max(0, current));
        AutomationProperties.SetName(_progress, running ? steps[current] : string.Empty);
        _steps.Children.Clear();
        for (int step = 0; running && step < steps.Count; step++)
        {
            _steps.Children.Add(Step(step, steps[step], step - current));
        }
    }

    /// <summary>Stops resizing.</summary>
    public void Dispose() => _columns.Dispose();

    private static TextBlock Muted() => new()
    {
        Style = (Style)Application.Current.Resources["ExploreMetadataStyle"],
        TextWrapping = TextWrapping.Wrap
    };

    private Border Card(AnalysisOption option, string automationPrefix)
    {
        var detail = Muted();
        detail.Text = option.Detail;
        var name = new TextBlock { Text = option.Name, Style = (Style)Application.Current.Resources["BodyStrongTextBlockStyle"], FontSize = 13 };
        var box = new CheckBox
        {
            Content = new StackPanel { Spacing = 1, Children = { name, detail } },
            IsChecked = option.IsOn,
            IsEnabled = option.IsEnabled,
            MinWidth = 0,
            MinHeight = 0,
            Padding = new Thickness(8, 0, 0, 0),
            VerticalContentAlignment = VerticalAlignment.Top,
            HorizontalAlignment = HorizontalAlignment.Stretch
        };
        AutomationProperties.SetName(box, option.Name);
        AutomationProperties.SetHelpText(box, option.Detail);
        AutomationProperties.SetAutomationId(box, $"{automationPrefix}.Option.{option.Id}");
        box.Click += (_, _) => OptionsChanged?.Invoke(this, EventArgs.Empty);
        _options[option.Id] = box;
        var row = new Grid { ColumnSpacing = 8, Opacity = option.IsEnabled || option.IsOn ? 1 : .6 };
        row.ColumnDefinitions.Add(new ColumnDefinition());
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        row.Children.Add(box);
        if (option.Cost is { } cost)
        {
            var time = Muted();
            time.Text = cost;
            Grid.SetColumn(time, 1);
            row.Children.Add(time);
        }
        return new Border { Style = (Style)Application.Current.Resources["WorkspaceCardStyle"], Child = row };
    }

    private Grid Run(AnalysisWorkspaceParts parts, string automationPrefix)
    {
        var row = new Grid { ColumnSpacing = 10 };
        row.ColumnDefinitions.Add(new ColumnDefinition());
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        if (parts.Comparisons.Count > 0)
        {
            foreach (string name in parts.Comparisons)
            {
                _compare.Items.Add(name);
            }
            _compare.SelectedIndex = parts.Comparison;
            _localization.BindShared(_compare, ComboBox.HeaderProperty, "Analysis.Compare");
            AutomationProperties.SetAutomationId(_compare, automationPrefix + ".Compare");
            _compare.SelectionChanged += (_, _) => OptionsChanged?.Invoke(this, EventArgs.Empty);
            row.Children.Add(_compare);
        }
        _analyze.Style = (Style)Application.Current.Resources["AccentButtonStyle"];
        _localization.BindShared(_analyze, ContentControl.ContentProperty, "Analysis.Analyze");
        AutomationProperties.SetAutomationId(_analyze, automationPrefix + ".Analyze");
        _analyze.Click += (_, _) => AnalyzeRequested?.Invoke(this, EventArgs.Empty);
        Grid.SetColumn(_analyze, 1);
        row.Children.Add(_analyze);
        return row;
    }

    private static Grid Step(int index, string name, int distance)
    {
        var resources = Application.Current.Resources;
        string text = distance < 0 ? "TextOnAccentFillColorPrimaryBrush" : distance == 0 ? "AccentTextFillColorPrimaryBrush" : "TextFillColorPrimaryBrush";
        var number = new Border
        {
            Width = 24,
            Height = 24,
            CornerRadius = new CornerRadius(12),
            BorderThickness = new Thickness(1),
            Child = new TextBlock
            {
                Text = (index + 1).ToString(CultureInfo.CurrentCulture),
                FontSize = 12,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            }.Paint(TextBlock.ForegroundProperty, text)
        }.Paint(Border.BorderBrushProperty, distance > 0 ? "ControlStrokeColorDefaultBrush" : "AccentFillColorDefaultBrush");
        if (distance < 0)
        {
            number.Paint(Border.BackgroundProperty, "AccentFillColorDefaultBrush");
        }
        var caption = new TextBlock { Text = name, Style = (Style)resources["BodyStrongTextBlockStyle"], VerticalAlignment = VerticalAlignment.Center };
        Grid.SetColumn(caption, 1);
        var row = new Grid { ColumnSpacing = 10, Padding = new Thickness(6, 8, 6, 8) };
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(28) });
        row.ColumnDefinitions.Add(new ColumnDefinition());
        row.Children.Add(number);
        row.Children.Add(caption);
        return row;
    }
}
