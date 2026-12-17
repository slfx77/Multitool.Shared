// SPDX-License-Identifier: 0BSD
using System.Collections.ObjectModel;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.Core.Localization;
using Slfx77.Multitool.WinUI.Layout;
using Slfx77.Multitool.WinUI.Localization;
using Slfx77.Multitool.WinUI.Operations;

namespace Slfx77.Multitool.WinUI.Workspaces;

/// <summary>
///     The Extraction settings beside a file preview: what to extract, the application's sections for the kinds of file in
///     that set, the output folder with its options and commands, and the results of the last run.
/// </summary>
/// <remarks>
///     The application adds the sections it needs, hides those that don't apply to the set, and runs the extraction with
///     <see cref="Progress" />, <see cref="Status" /> and <see cref="Cancel" />, which an export job presenter can borrow.
/// </remarks>
public sealed partial class ExtractionPanel : UserControl
{
    private const double ResultsHeight = 264;
    private static readonly (ExtractionScope Scope, string Key)[] Names =
    [
        (ExtractionScope.Checked, "Extraction.Scope.Checked"), (ExtractionScope.Opened, "Extraction.Scope.Opened"),
        (ExtractionScope.Shown, "Extraction.Scope.Shown"), (ExtractionScope.Container, "Extraction.Scope.Container"),
        (ExtractionScope.All, "Extraction.Scope.All")
    ];
    private readonly Dictionary<ExtractionScope, int?> _counts = [];
    private readonly LocalizationController _localization;
    private readonly Dictionary<ExtractionScope, Func<IStringCatalog, string>> _names = [];
    private readonly PanelSection _nothing, _output, _results;
    private readonly ObservableCollection<ExtractionResult> _rows = [];
    private readonly ComboBox _scope = new() { HorizontalAlignment = HorizontalAlignment.Stretch };
    // The empty first child leaves the first section the divider under the choice of files.
    private readonly StackPanel _sections = new() { Children = { new Border() } }, _options = new() { Spacing = WorkspaceMetrics.Gap };
    private readonly ResponsiveCommandPanel _commands = new() { Gap = WorkspaceMetrics.Gap };
    private readonly ContentControl[] _settings;

    /// <summary>Composes the panel with its scope choice and output section.</summary>
    /// <param name="localization">The window's display language.</param>
    /// <param name="prefix">Begins the automation identities, such as "AssetExtract".</param>
    public ExtractionPanel(LocalizationController localization, string prefix)
    {
        ArgumentNullException.ThrowIfNull(localization);
        ArgumentException.ThrowIfNullOrWhiteSpace(prefix);
        _localization = localization;
        string Text(string key) => localization.Shared(key)(localization.Language.Catalog);
        foreach (var (scope, key) in Names)
        {
            _names[scope] = localization.Shared(key);
            var item = new ComboBoxItem { Tag = scope };
            _scope.Items.Add(item);
            _counts[scope] = scope is ExtractionScope.All ? null : 0;
            Rename(item);
        }
        _scope.SelectedIndex = 0;
        _scope.SelectionChanged += (_, _) => ScopeChanged?.Invoke(this, EventArgs.Empty);
        AutomationProperties.SetAutomationId(_scope, prefix + ".Scope");

        Folder = new OutputFolderControl { ShowsLabel = false };
        Folder.Initialize(localization, prefix);
        Extract = new Button { Style = (Style)Application.Current.Resources["AccentButtonStyle"] };
        Cancel = new Button { Visibility = Visibility.Collapsed };
        Progress = new ProgressBar { Visibility = Visibility.Collapsed };
        Status = new TextBlock { Style = (Style)Application.Current.Resources["ExploreMetadataStyle"], TextWrapping = TextWrapping.Wrap, LineHeight = 18, Visibility = Visibility.Collapsed };
        Status.RegisterPropertyChangedCallback(TextBlock.TextProperty, (_, _) => Status.Visibility = string.IsNullOrEmpty(Status.Text) ? Visibility.Collapsed : Visibility.Visible);
        AutomationProperties.SetLiveSetting(Status, Microsoft.UI.Xaml.Automation.Peers.AutomationLiveSetting.Polite);
        foreach (var (button, name) in new[] { (Extract, "Extract"), (Cancel, "Cancel") })
        {
            localization.Bind(button, ContentControl.ContentProperty, localization.Shared("Extraction." + name));
            AutomationProperties.SetAutomationId(button, prefix + "." + name);
        }
        _options.Children.Add(Folder);
        _commands.Children.Add(Extract);
        // While an extraction runs these hosts are disabled, which keeps what the application enabled inside them.
        _settings = [Host(_sections), Host(_options), Host(_commands)];
        var line = new Grid
        {
            ColumnSpacing = WorkspaceMetrics.Gap,
            Margin = new Thickness(0, WorkspaceMetrics.Gap, 0, 0),
            ColumnDefinitions = { new ColumnDefinition(), new ColumnDefinition { Width = GridLength.Auto } },
            Children = { _settings[2], Cancel }
        };
        Cancel.VerticalAlignment = VerticalAlignment.Top;
        Grid.SetColumn(Cancel, 1);

        _nothing = PanelSection.Untitled(PanelRow.Note(Text("Extraction.Nothing")));
        _output = new PanelSection(Text("Extraction.Output"), _settings[1], line, Progress, Status);
        var list = new ScrollViewer
        {
            MaxHeight = ResultsHeight,
            HorizontalScrollMode = ScrollMode.Disabled,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            Content = new ItemsRepeater { ItemsSource = _rows, ItemTemplate = new ExtractionResultRows() }
        };
        AutomationProperties.SetName(list, Text("Extraction.Results"));
        AutomationProperties.SetAutomationId(list, prefix + ".Results");
        _results = new PanelSection(Text("Extraction.Results"), list) { Visibility = Visibility.Collapsed };
        HorizontalContentAlignment = HorizontalAlignment.Stretch;
        VerticalContentAlignment = VerticalAlignment.Stretch;
        Content = new ScrollViewer
        {
            HorizontalScrollMode = ScrollMode.Disabled,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            Content = new StackPanel { Children = { PanelSection.Untitled(PanelRow.Entry(Text("Extraction.Scope"), _scope)), _nothing, _settings[0], _output, _results } }
        };
        ShowSet();
    }

    /// <summary>Raised when the user chooses another set of files.</summary>
    public event EventHandler? ScopeChanged;

    /// <summary>The output folder. Initialize it only through this panel.</summary>
    public OutputFolderControl Folder { get; }

    /// <summary>The main command.</summary>
    public Button Extract { get; }

    /// <summary>Cancels a running extraction; hidden while none runs.</summary>
    public Button Cancel { get; }

    /// <summary>The progress of a running extraction; hidden while none runs.</summary>
    public ProgressBar Progress { get; }

    /// <summary>One line on the running or last extraction. Empty, it takes no space.</summary>
    public TextBlock Status { get; }

    /// <summary>The chosen set of files.</summary>
    public ExtractionScope Scope
    {
        get => (ExtractionScope)((ComboBoxItem)_scope.SelectedItem).Tag;
        set => _scope.SelectedItem = _scope.Items.Cast<ComboBoxItem>().First(item => (ExtractionScope)item.Tag == value);
    }

    /// <summary>Sets how many files each choice holds. A choice without files can't be chosen.</summary>
    /// <param name="scope">The choice.</param>
    /// <param name="count">Its number of files, or null when it isn't counted.</param>
    /// <param name="name">Another name for the choice, such as "Every texture file", or null to keep it.</param>
    public void SetCount(ExtractionScope scope, int? count, Func<IStringCatalog, string>? name = null)
    {
        _counts[scope] = count;
        if (name is not null)
        {
            _names[scope] = name;
        }
        Rename(_scope.Items.Cast<ComboBoxItem>().First(item => (ExtractionScope)item.Tag == scope));
        ShowSet();
    }

    /// <summary>Adds a section of options above the output. Hide it while the set holds none of its files.</summary>
    /// <param name="section">The application's section.</param>
    public void Add(PanelSection section)
    {
        ArgumentNullException.ThrowIfNull(section);
        _sections.Children.Add(section);
    }

    /// <summary>Adds an option of the output itself, such as "Replace existing files", under the folder.</summary>
    /// <param name="option">The option's control.</param>
    public void AddOption(FrameworkElement option)
    {
        ArgumentNullException.ThrowIfNull(option);
        _options.Children.Add(option);
    }

    /// <summary>Adds a command after Extract.</summary>
    /// <param name="command">The command.</param>
    public void AddCommand(Button command)
    {
        ArgumentNullException.ThrowIfNull(command);
        _commands.Children.Add(command);
    }

    /// <summary>Shows or hides the progress and Cancel and locks the settings while an extraction runs.</summary>
    /// <param name="running">Whether an extraction runs.</param>
    public void SetRunning(bool running)
    {
        var shown = running ? Visibility.Visible : Visibility.Collapsed;
        (Progress.Visibility, Cancel.Visibility) = (shown, shown);
        _scope.IsEnabled = !running;
        foreach (var host in _settings)
        {
            host.IsEnabled = !running;
        }
    }

    /// <summary>Replaces the results; without any, their section is hidden.</summary>
    /// <param name="rows">The results in order.</param>
    public void ShowResults(IEnumerable<ExtractionResult> rows)
    {
        ArgumentNullException.ThrowIfNull(rows);
        _rows.Clear();
        foreach (var row in rows)
        {
            _rows.Add(row);
        }
        _results.Visibility = _rows.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void Rename(ComboBoxItem item)
    {
        var scope = (ExtractionScope)item.Tag;
        int? count = _counts[scope];
        var (name, counted) = (_names[scope], _localization.SharedFormat("Extraction.Scope.Count", count ?? 0));
        _localization.BindChoice(item, catalog => count is null ? name(catalog) : name(catalog) + counted(catalog));
        item.IsEnabled = count != 0 || scope == ExtractionScope.Checked;
    }

    private void ShowSet()
    {
        bool holds = _counts[Scope] != 0;
        _nothing.Visibility = holds ? Visibility.Collapsed : Visibility.Visible;
        _settings[0].Visibility = _output.Visibility = holds ? Visibility.Visible : Visibility.Collapsed;
    }

    private static ContentControl Host(UIElement content) => new()
    {
        Content = content,
        IsTabStop = false,
        HorizontalAlignment = HorizontalAlignment.Stretch,
        HorizontalContentAlignment = HorizontalAlignment.Stretch
    };
}
