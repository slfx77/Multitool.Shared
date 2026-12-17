// SPDX-License-Identifier: 0BSD
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.Core.Documents.Hex;
using Slfx77.Multitool.Core.IO;
using Slfx77.Multitool.Core.Presentation;
using Slfx77.Multitool.Core.Tables;
using Slfx77.Multitool.WinUI.Code;
using Slfx77.Multitool.WinUI.Documents.Hex;
using Slfx77.Multitool.WinUI.Layout;
using Slfx77.Multitool.WinUI.Localization;
using Slfx77.Multitool.WinUI.Styles;
using Slfx77.Multitool.WinUI.Tables;

namespace Slfx77.Multitool.WinUI.Workspaces;

/// <summary>A file's bytes with its known regions in color, beside the files found inside it.</summary>
/// <remarks>The application finds the regions and files, and saves a file's bytes; everything else is here.</remarks>
public sealed partial class RawWorkspace : UserControl, IAsyncDisposable
{
    private const double CommandWidth = 110;
    private const double LabelWidth = 80;
    private readonly LocalizationController _localization;
    private readonly HexView _bytes = HexView.CreateDocumentView();
    private readonly ItemTable _table = new();
    private readonly ItemTableBinding<RawFile> _binding;
    private readonly FileRows _rows = new();
    private readonly RawFileTypes _types;
    private readonly HashSet<RawFile> _saved = [];
    private readonly WorkspaceColumns _columns;
    private readonly WorkspacePane _panel;
    private readonly ComboBox _regions = new() { MinWidth = 0, HorizontalAlignment = HorizontalAlignment.Stretch };
    private readonly Button _save = new() { IsEnabled = false, HorizontalAlignment = HorizontalAlignment.Stretch };
    private readonly Button _toggle = new() { HorizontalAlignment = HorizontalAlignment.Stretch };
    private readonly TextBox _search = new() { MinWidth = 0 };
    private readonly TextBlock _count = PanelRow.Note(string.Empty);
    private readonly TextBlock _message = PanelRow.Note(string.Empty);
    private readonly TextBlock _name = new() { TextTrimming = TextTrimming.CharacterEllipsis };
    private readonly TextBlock _detail = PanelRow.Note(string.Empty);
    private readonly Button _copyName = new();
    private readonly Border _foot;
    private IReadOnlyList<RawFile> _files = [];
    private HexRegionSet _map = HexRegionSet.Empty;
    private RawFile? _current;
    private bool _updating;

    /// <summary>Composes the page without a file.</summary>
    /// <param name="localization">The window's display language.</param>
    /// <param name="automationPrefix">The stable automation prefix.</param>
    /// <param name="sizes">Starting and minimum widths, or null for the usual ones.</param>
    public RawWorkspace(LocalizationController localization, string automationPrefix = "Raw", WorkspaceColumnSizes? sizes = null)
    {
        ArgumentNullException.ThrowIfNull(localization);
        ArgumentException.ThrowIfNullOrWhiteSpace(automationPrefix);
        _localization = localization;
        _bytes.Initialize(localization, automationPrefix + ".Bytes");
        _bytes.Failed += (_, error) => Failed?.Invoke(this, error);
        _bytes.ChoiceChanged += (_, _) =>
        {
            if (!_updating)
            {
                Select(FileAt(_bytes.ChosenOffset), _bytes.ChosenOffset);
            }
        };
        _types = new RawFileTypes(localization, automationPrefix);
        _types.Changed += (_, _) => Filter();
        _binding = _table.Bind(
            [
                new TableColumn<RawFile>("offset", "Raw.Offset", TableColumnKind.Text, static file => file.Offset) { Width = 112, Text = static file => Hex(file.Offset) },
                new TableColumn<RawFile>("size", "Raw.Size", TableColumnKind.Bytes, static file => file.Length)
                {
                    Width = 76, Text = file => SizeText.Format(file.Length, localization.Language.Catalog)
                },
                new TableColumn<RawFile>("type", "Raw.Type", TableColumnKind.Text, static file => file.Type) { Width = 62 },
                new TableColumn<RawFile>("name", "Raw.Name", TableColumnKind.Text, static file => file.Name) { Star = true, Width = 1, MinWidth = 150, ToolTip = static file => file.Name },
                new TableColumn<RawFile>("saved", "Raw.Saved", TableColumnKind.Text, file => _saved.Contains(file) ? "\u2713" : null) { Width = 62, Visible = false }
            ], _rows, new TableOptions { Selection = TableSelection.One, DefaultSort = new TableSort("offset", true) }, localization,
            searchFields: static file => [file.Name, file.Type, Hex(file.Offset)]);
        _binding.SelectionChanged += (_, file) =>
        {
            if (!_updating && file is not null)
            {
                Open(file);
            }
        };
        _binding.ContextRequested += OnContextRequested;
        AutomationProperties.SetAutomationId(_table, automationPrefix + ".Files");

        Identify(_regions, automationPrefix + ".Regions");
        Identify(_save, automationPrefix + ".Save");
        Identify(_toggle, automationPrefix + ".ToggleFiles");
        Identify(_search, automationPrefix + ".Search");
        Identify(_count, automationPrefix + ".Count");
        Identify(_message, automationPrefix + ".Message");
        AutomationProperties.SetLiveSetting(_message, AutomationLiveSetting.Polite);
        _message.Visibility = Visibility.Collapsed;
        localization.BindShared(_regions, ComboBox.PlaceholderTextProperty, "Raw.GoToRegion");
        localization.BindShared(_regions, AutomationProperties.NameProperty, "Raw.GoToRegion");
        localization.BindShared(_save, ContentControl.ContentProperty, "Raw.SaveAsset");
        localization.BindShared(_search, TextBox.PlaceholderTextProperty, "Raw.Search");
        localization.BindShared(_search, AutomationProperties.NameProperty, "Raw.Search");
        _regions.SelectionChanged += (_, _) => OnRegionChosen();
        _save.Click += (_, _) =>
        {
            if (_current is { } file)
            {
                SaveRequested?.Invoke(this, file);
            }
        };
        _toggle.Click += (_, _) => ShowsFiles = !ShowsFiles;
        _search.TextChanged += (_, _) => Filter();

        _foot = Foot(automationPrefix);
        _panel = new WorkspacePane { Body = Files() };
        _panel.EnableHide();
        _panel.OpenChanged += (_, _) => NameToggle();
        NameToggle();
        var main = new Grid { Style = (Style)Application.Current.Resources["WorkspaceCanvasStyle"] };
        _bytes.Commands = Commands();
        main.Children.Add(_bytes);
        _columns = new WorkspaceColumns(null, main, _panel, sizes ?? new WorkspaceColumnSizes(Panel: 444, Main: 619, MainMinimum: 500, PanelMinimum: 320, PanelBelow: 940));
        HorizontalContentAlignment = HorizontalAlignment.Stretch;
        VerticalContentAlignment = VerticalAlignment.Stretch;
        Content = _columns;
    }

    /// <summary>Raised by Save asset, with the open file.</summary>
    public event EventHandler<RawFile>? SaveRequested;

    /// <summary>Raised when the bytes could not be read.</summary>
    public event EventHandler<Exception>? Failed;

    /// <summary>The open file, or null.</summary>
    public RawFile? Current => _current;

    /// <summary>Whether the list of files is on screen.</summary>
    public bool ShowsFiles
    {
        get => _panel.IsOpen;
        set => _panel.IsOpen = value;
    }

    /// <summary>One short line under the commands, such as "Saved review.dds"; empty hides it.</summary>
    public string Message
    {
        get => _message.Text;
        set
        {
            ArgumentNullException.ThrowIfNull(value);
            _message.Text = value;
            _message.Visibility = value.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
        }
    }

    /// <summary>Shows a file's bytes, regions and inner files.</summary>
    /// <param name="source">The bytes; the page disposes them.</param>
    /// <param name="regions">Every known region in order, with the legend's colors.</param>
    /// <param name="files">The files found inside.</param>
    public Task ShowAsync(IByteSource source, HexRegionSet regions, IReadOnlyList<RawFile> files)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(regions);
        ArgumentNullException.ThrowIfNull(files);
        (_map, _files) = (regions, files);
        _saved.Clear();
        _binding.SetColumnVisible("saved", false);
        _types.Show(files);
        _updating = true;
        _search.Text = string.Empty;
        _regions.ItemsSource = regions.Regions.Select(region => region.Label).ToList();
        _regions.SelectedIndex = -1;
        _updating = false;
        Message = string.Empty;
        Select(null);
        Filter();
        return _bytes.SetSourceAsync(source, new HexViewSetup { Regions = _ => ValueTask.FromResult(regions) });
    }

    /// <summary>Goes to a byte and marks the file around it.</summary>
    /// <param name="offset">The byte's offset.</param>
    public void Open(long offset)
    {
        Select(FileAt(offset), offset);
        _bytes.NavigateToOffset(offset, 1);
    }

    /// <summary>Marks a file as saved.</summary>
    /// <param name="file">The saved file.</param>
    public void MarkSaved(RawFile file)
    {
        ArgumentNullException.ThrowIfNull(file);
        _saved.Add(file);
        _binding.SetColumnVisible("saved", true);
        _binding.RefreshCells();
    }

    /// <summary>Closes the file and stops reading.</summary>
    public async ValueTask DisposeAsync()
    {
        _columns.Dispose();
        _table.Dispose();
        await _bytes.DisposeAsync();
    }

    private static string Hex(long offset) => "0x" + offset.ToString("X8", System.Globalization.CultureInfo.InvariantCulture);

    private static void Identify(DependencyObject control, string id) => AutomationProperties.SetAutomationId(control, id);

    private void Open(RawFile file) => Open(file.Offset);

    private RawFile? FileAt(long offset) => _files.FirstOrDefault(file => offset >= file.Offset && offset <= file.End);

    private void Select(RawFile? file, long offset = -1)
    {
        _current = file;
        _save.IsEnabled = file is { CanSave: true, Name: not null };
        _updating = true;
        _binding.SelectedItem = file is not null && _rows.Roots.Contains(file) ? file : null;
        int region = -1;
        for (int i = 0; offset >= 0 && region < 0 && i < _map.Regions.Count; i++)
        {
            if (_map.Regions[i].Contains(offset))
            {
                region = i;
            }
        }
        _regions.SelectedIndex = region;
        _updating = false;
        _foot.Visibility = file is null ? Visibility.Collapsed : Visibility.Visible;
        if (file is null)
        {
            return;
        }
        _name.Text = file.Name ?? file.Type;
        _copyName.IsEnabled = file.Name is not null;
        _localization.Bind(_detail, TextBlock.TextProperty, _localization.SharedFormat("Raw.Detail", file.Type, file.Length, Hex(file.Offset), Hex(file.End)));
    }

    private void OnRegionChosen()
    {
        if (!_updating && _regions.SelectedIndex is >= 0 and var at)
        {
            Open(_map.Regions[at].Start);
        }
    }

    private void Filter()
    {
        if (_updating)
        {
            return;
        }
        string[] words = _search.Text.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        bool Finds(string? text, string word) => text?.Contains(word, StringComparison.CurrentCultureIgnoreCase) == true;
        _updating = true;
        _rows.Show([.. _files.Where(file => !_types.Hidden.Contains(file.Type) &&
            Array.TrueForAll(words, word => Finds(file.Name, word) || Finds(file.Type, word) || Finds(Hex(file.Offset), word)))]);
        _binding.SelectedItem = _current is not null && _rows.Roots.Contains(_current) ? _current : null;
        _updating = false;
        _localization.Bind(_count, TextBlock.TextProperty, _localization.SharedFormat("Raw.Count", _rows.Roots.Count, _files.Count));
    }

    private void NameToggle() => _localization.BindShared(_toggle, ContentControl.ContentProperty, ShowsFiles ? "Raw.HideFiles" : "Raw.ShowFiles");

    // The same columns as the offset row below it, so every command stands over its neighbor.
    private StackPanel Commands()
    {
        var row = new Grid { ColumnSpacing = WorkspaceMetrics.Gap };
        foreach (var width in new[] { new GridLength(LabelWidth), new GridLength(1, GridUnitType.Star), new GridLength(CommandWidth), new GridLength(CommandWidth) })
        {
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = width });
        }
        var label = new TextBlock { FontSize = 13, VerticalAlignment = VerticalAlignment.Center };
        _localization.BindShared(label, TextBlock.TextProperty, "Raw.Region");
        FrameworkElement[] items = [label, _regions, _save, _toggle];
        for (int column = 0; column < items.Length; column++)
        {
            Grid.SetColumn(items[column], column);
            row.Children.Add(items[column]);
        }
        return new StackPanel { Spacing = WorkspaceMetrics.Gap, Children = { row, _message } };
    }

    private Grid Files()
    {
        var title = new TextBlock { Style = (Style)Application.Current.Resources["BodyStrongTextBlockStyle"], VerticalAlignment = VerticalAlignment.Center };
        _localization.BindShared(title, TextBlock.TextProperty, "Raw.Files");
        AutomationProperties.SetHeadingLevel(title, AutomationHeadingLevel.Level2);
        var head = new Grid
        {
            ColumnSpacing = WorkspaceMetrics.Gap,
            RowSpacing = WorkspaceMetrics.Gap,
            Padding = new Thickness(WorkspaceMetrics.Inset, 8, WorkspaceMetrics.Inset, WorkspaceMetrics.Gap)
        };
        head.ColumnDefinitions.Add(new ColumnDefinition());
        head.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        head.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        head.RowDefinitions.Add(new RowDefinition { Height = new GridLength(WorkspaceMetrics.ControlHeight) });
        head.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        Grid.SetColumn(_count, 1);
        Grid.SetColumn(_types.Button, 2);
        Grid.SetRow(_search, 1);
        Grid.SetColumnSpan(_search, 3);
        foreach (var part in new FrameworkElement[] { title, _count, _types.Button, _search })
        {
            head.Children.Add(part);
        }
        var list = new Grid();
        FrameworkElement[] rows = [head, _table, _foot];
        for (int row = 0; row < rows.Length; row++)
        {
            list.RowDefinitions.Add(new RowDefinition { Height = rows[row] == _table ? new GridLength(1, GridUnitType.Star) : GridLength.Auto });
            Grid.SetRow(rows[row], row);
            list.Children.Add(rows[row]);
        }
        return list;
    }

    private Border Foot(string automationPrefix)
    {
        _name.Style = (Style)Application.Current.Resources["BodyStrongTextBlockStyle"];
        _name.FontWeight = FontWeights.SemiBold;
        var commands = new ResponsiveCommandPanel { Gap = WorkspaceMetrics.Gap, Margin = new Thickness(0, 4, 0, 0) };
        Add("Start", "Raw.GoToStart", file => Open(file.Offset));
        Add("End", "Raw.GoToEnd", OpenEnd);
        Add("CopyOffset", "Raw.CopyOffset", CopyOffset);
        Add("CopyName", "Raw.CopyName", CopyName, _copyName);
        return new Border
        {
            Margin = new Thickness(WorkspaceMetrics.Inset, 0, WorkspaceMetrics.Inset, 0),
            Padding = new Thickness(0, WorkspaceMetrics.Inset, 0, 8),
            BorderThickness = new Thickness(0, 1, 0, 0),
            Child = new StackPanel { Spacing = WorkspaceMetrics.Gap, Children = { _name, _detail, commands } },
            Visibility = Visibility.Collapsed
        }.Paint(Border.BorderBrushProperty, "ExploreDividerBrush");

        void Add(string id, string key, Action<RawFile> run, Button? button = null)
        {
            button ??= new Button();
            Identify(button, $"{automationPrefix}.{id}");
            _localization.BindShared(button, ContentControl.ContentProperty, key);
            button.Click += (_, _) =>
            {
                if (_current is { } file)
                {
                    run(file);
                }
            };
            commands.Children.Add(button);
        }
    }

    private void OpenEnd(RawFile file)
    {
        Select(file, file.End);
        _bytes.NavigateToOffset(Math.Max(file.Offset, file.End - 15), 1);
    }

    private void CopyOffset(RawFile file) => Copy(Hex(file.Offset));

    private void CopyName(RawFile file) => Copy(file.Name!);

    private void Copy(string text)
    {
        CodeView.Copy(text);
        Message = _localization.SharedFormat("Raw.Copied", text)(_localization.Language.Catalog);
    }

    private void OnContextRequested(object? sender, ItemTableContextRequestedEventArgs<RawFile> args)
    {
        var file = args.Item;
        Add("Raw.GoToStart", () => Open(file));
        Add("Raw.GoToEnd", () => OpenEnd(file));
        args.Items.Add(new MenuFlyoutSeparator());
        Add("Raw.CopyOffset", () => CopyOffset(file));
        if (file.Name is null)
        {
            return;
        }
        Add("Raw.CopyName", () => CopyName(file));
        if (file.CanSave)
        {
            Add("Raw.SaveAsset", () => SaveRequested?.Invoke(this, file));
        }

        void Add(string key, Action run)
        {
            var item = new MenuFlyoutItem();
            _localization.BindShared(item, MenuFlyoutItem.TextProperty, key);
            item.Click += (_, _) => run();
            args.Items.Add(item);
        }
    }

    private sealed class FileRows : ITableRows<RawFile>
    {
        public IReadOnlyList<RawFile> Roots { get; private set; } = [];
        public event EventHandler? RowsChanged;
        public void Show(IReadOnlyList<RawFile> files)
        {
            Roots = files;
            RowsChanged?.Invoke(this, EventArgs.Empty);
        }
        public bool CanExpand(RawFile row) => false;
        public ValueTask<IReadOnlyList<RawFile>> ChildrenAsync(RawFile row, CancellationToken cancellationToken) => ValueTask.FromResult<IReadOnlyList<RawFile>>([]);
        public bool CanCheck(RawFile row) => false;
        public string? CheckBlockedReason(RawFile row) => null;
        public TableStatus? Status(RawFile row) => null;
    }
}
