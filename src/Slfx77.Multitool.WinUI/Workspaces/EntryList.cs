// SPDX-License-Identifier: 0BSD
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.Core.Localization;
using Slfx77.Multitool.WinUI.Browsing;
using Slfx77.Multitool.WinUI.Localization;

namespace Slfx77.Multitool.WinUI.Workspaces;

/// <summary>A searchable list of two-line entries that runs to its pane's edges, narrowed to one kind at a time.</summary>
public sealed partial class EntryList : UserControl
{
    private readonly LocalizationController _localization;
    private readonly IReadOnlyList<WorkspaceEntryKind> _kinds;
    private readonly ComboBox _kind = new() { HorizontalAlignment = HorizontalAlignment.Stretch };
    private readonly TextBox _search = new();
    private readonly ListView _rows = new() { SelectionMode = ListViewSelectionMode.Single };
    private IReadOnlyList<WorkspaceEntry> _entries = [];
    private WorkspaceEntry? _selected;
    private readonly StackPanel _top;
    private readonly bool _showsPictures;
    private readonly KeepRowInView _keep;
    private bool _updating;

    /// <summary>Creates an empty list.</summary>
    /// <param name="localization">The window's display language.</param>
    /// <param name="kinds">The kinds in display order; with fewer than two there is no choice of kinds.</param>
    /// <param name="automationPrefix">The stable automation prefix.</param>
    public EntryList(LocalizationController localization, IReadOnlyList<WorkspaceEntryKind> kinds, string automationPrefix)
    {
        ArgumentNullException.ThrowIfNull(localization);
        ArgumentNullException.ThrowIfNull(kinds);
        ArgumentException.ThrowIfNullOrWhiteSpace(automationPrefix);
        _localization = localization;
        _kinds = kinds;
        var resources = Application.Current.Resources;
        _rows.ItemContainerStyleSelector = new EntryStyles();
        _rows.ItemTemplateSelector = new EntryTemplates((DataTemplate)resources["WorkspaceEntryTemplate"], (DataTemplate)resources["WorkspaceLineEntryTemplate"]);
        _kind.Visibility = kinds.Count > 1 ? Visibility.Visible : Visibility.Collapsed;
        foreach (var kind in kinds)
        {
            _kind.Items.Add(new ComboBoxItem { Tag = kind.Id });
        }
        if (kinds.Count > 0)
        {
            _kind.SelectedIndex = 0;
        }
        localization.BindShared(_kind, AutomationProperties.NameProperty, "Entries.Kind");
        AutomationProperties.SetAutomationId(_kind, automationPrefix + ".Kind");
        AutomationProperties.SetAutomationId(_search, automationPrefix + ".Search");
        AutomationProperties.SetAutomationId(_rows, automationPrefix + ".List");
        _kind.SelectionChanged += (_, _) =>
        {
            if (!_updating)
            {
                ShowKind();
            }
        };
        _search.TextChanged += (_, _) => Filter();
        _rows.SelectionChanged += OnSelectionChanged;
        // Before the first layout there is no row to scroll to.
        _rows.Loaded += (_, _) => _rows.DispatcherQueue.TryEnqueue(ShowSelected);
        _keep = new KeepRowInView(_rows, ShowSelected);

        var page = new Grid();
        page.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        page.RowDefinitions.Add(new RowDefinition());
        _top = new StackPanel { Spacing = WorkspaceMetrics.Inset, Padding = new Thickness(WorkspaceMetrics.Inset) };
        _top.Children.Add(_kind);
        _top.Children.Add(_search);
        page.Children.Add(_top);
        Grid.SetRow(_rows, 1);
        page.Children.Add(_rows);
        HorizontalContentAlignment = HorizontalAlignment.Stretch;
        VerticalContentAlignment = VerticalAlignment.Stretch;
        Content = page;
        NameKinds();
        NameSearch();
    }

    /// <summary>Whether the list has its own search box. Without one the page sets <see cref="SearchText" />.</summary>
    public bool HasSearch
    {
        get => _search.Visibility == Visibility.Visible;
        init
        {
            _search.Visibility = value ? Visibility.Visible : Visibility.Collapsed;
            _top.Visibility = value || _kinds.Count > 1 ? Visibility.Visible : Visibility.Collapsed;
        }
    }

    /// <summary>The text the rows must contain.</summary>
    public string SearchText
    {
        get => _search.Text;
        set
        {
            ArgumentNullException.ThrowIfNull(value);
            if (_search.Text == value)
            {
                return;
            }
            _search.Text = value;
            Filter();
        }
    }

    /// <summary>A further condition on the rows shown, such as chosen file kinds, or null for none.</summary>
    public Func<WorkspaceEntry, bool>? Predicate
    {
        get;
        set
        {
            field = value;
            Filter();
        }
    }

    /// <summary>Controls below the search box that change what the rows show, such as a check box for editor IDs.</summary>
    public IReadOnlyList<UIElement> Options
    {
        get;
        init
        {
            ArgumentNullException.ThrowIfNull(value);
            field = value;
            if (value.Count == 0)
            {
                return;
            }
            var options = new StackPanel { Spacing = WorkspaceMetrics.Gap, Margin = new Thickness(0, WorkspaceMetrics.Gap - WorkspaceMetrics.Inset, 0, WorkspaceMetrics.Gap - WorkspaceMetrics.Inset) };
            foreach (var option in value)
            {
                options.Children.Add(option);
            }
            _top.Children.Add(options);
        }
    } = [];

    /// <summary>Whether the rows have a picture, a third line and a mark.</summary>
    public bool ShowsPictures
    {
        get => _showsPictures;
        init
        {
            _showsPictures = value;
            if (value)
            {
                _rows.ItemTemplateSelector = new EntryTemplates((DataTemplate)Application.Current.Resources["WorkspacePictureEntryTemplate"]);
            }
        }
    }

    /// <summary>Whether long titles wrap and an entry without a second line is one line high.</summary>
    public bool WrapsTitles
    {
        get;
        init
        {
            field = value;
            if (value)
            {
                _rows.ItemTemplateSelector = new EntryTemplates((DataTemplate)Application.Current.Resources["WorkspaceLongEntryTemplate"]);
            }
        }
    }

    /// <summary>Raised when the person opens another entry.</summary>
    public event EventHandler? SelectionChanged;

    /// <summary>Raised after the rows shown changed, for the counts under the list.</summary>
    public event EventHandler? RowsChanged;

    /// <summary>The rows that match the kind and the search.</summary>
    public IReadOnlyList<WorkspaceEntry> Shown { get; private set; } = [];

    /// <summary>The number of entries of the chosen kind.</summary>
    public int Total { get; private set; }

    /// <summary>The chosen kind, or null in a list without kinds.</summary>
    public WorkspaceEntryKind? Kind => _kinds.Count == 0 ? null : _kinds[Math.Max(0, _kind.SelectedIndex)];

    /// <summary>The open entry. Setting it shows its row, if need be without the search, and raises no event.</summary>
    public WorkspaceEntry? Selected
    {
        get => _selected;
        set
        {
            _selected = value;
            if (value is null)
            {
                Mark();
                return;
            }
            int kind = Kind?.Holds(value) == true ? -1 : Index(value.Kind);
            if (kind >= 0 && kind != _kind.SelectedIndex)
            {
                _updating = true;
                _kind.SelectedIndex = kind;
                _updating = false;
                NameSearch();
                Filter();
            }
            if (!Shown.Contains(value))
            {
                _search.Text = string.Empty;
            }
            Mark();
            _keep.Start();
            ShowSelected();
        }
    }

    /// <summary>Replaces the entries and clears the search.</summary>
    public void SetEntries(IReadOnlyList<WorkspaceEntry> entries)
    {
        ArgumentNullException.ThrowIfNull(entries);
        _entries = entries;
        if (_selected is not null && !entries.Contains(_selected))
        {
            _selected = null;
        }
        NameKinds();
        if (_search.Text.Length > 0)
        {
            _search.Text = string.Empty;
        }
        else
        {
            Filter();
        }
    }

    /// <summary>Counts every kind's entries again, after something a <see cref="WorkspaceEntryKind.Filter" /> looks at changed.</summary>
    public void Recount() => NameKinds();

    private int Index(string? kind)
    {
        for (int i = 0; i < _kinds.Count; i++)
        {
            if (_kinds[i].Id == kind)
            {
                return i;
            }
        }
        return -1;
    }

    // Each kind is named with its count, for example "Terminals (344)".
    private void NameKinds()
    {
        for (int i = 0; i < _kinds.Count; i++)
        {
            var kind = _kinds[i];
            int count = _entries.Count(kind.Holds);
            _localization.Bind((ComboBoxItem)_kind.Items[i], ContentControl.ContentProperty,
                catalog => $"{catalog.GetString(kind.NameKey)} ({count.ToString("N0", catalog.Culture)})");
        }
    }

    private void NameSearch()
    {
        Func<IStringCatalog, string> name = Kind is { } kind ? catalog => catalog.GetString(kind.SearchKey) : _localization.Shared("Entries.Search");
        _localization.Bind(_search, TextBox.PlaceholderTextProperty, name);
        _localization.Bind(_search, AutomationProperties.NameProperty, name);
    }

    private void ShowKind()
    {
        NameSearch();
        if (_search.Text.Length > 0)
        {
            _search.Text = string.Empty;
        }
        else
        {
            Filter();
        }
    }

    private void Filter()
    {
        string text = _search.Text.Trim();
        var kind = _kinds.Count > 1 ? Kind : null;
        var held = kind is null ? _entries : _entries.Where(kind.Holds).ToArray();
        Total = held.Count;
        if (Predicate is not null)
        {
            held = held.Where(Predicate).ToArray();
        }
        Shown = text.Length == 0 ? held : held.Where(entry => entry.Title.Contains(text, StringComparison.CurrentCultureIgnoreCase) ||
            entry.Detail?.Contains(text, StringComparison.CurrentCultureIgnoreCase) == true ||
            entry.Caption?.Contains(text, StringComparison.CurrentCultureIgnoreCase) == true).ToArray();
        _updating = true;
        _rows.ItemsSource = WithHeadings(Shown);
        _updating = false;
        Mark();
        RowsChanged?.Invoke(this, EventArgs.Empty);
    }

    // The heading of a group stands over its first entry that is shown.
    private static IReadOnlyList<WorkspaceEntry> WithHeadings(IReadOnlyList<WorkspaceEntry> entries)
    {
        if (entries.All(static entry => entry.Group is null))
        {
            return entries;
        }
        List<WorkspaceEntry> rows = [];
        string? group = null;
        foreach (var entry in entries)
        {
            if (entry.Group is { } next && next != group)
            {
                rows.Add(new WorkspaceEntry(next, next) { IsHeading = true });
            }
            group = entry.Group;
            rows.Add(entry);
        }
        return rows;
    }

    private void ShowSelected()
    {
        if (_rows.SelectedItem is not { } row)
        {
            return;
        }
        if (IsInView(row))
        {
            return;
        }
        _rows.ScrollIntoView(row);
        Follow(row, 4);
    }

    // The list only guesses the height of rows it hasn't made yet, so a far row can stay outside until those before it are laid out.
    private void Follow(object row, int tries) => _rows.DispatcherQueue.TryEnqueue(DispatcherQueuePriority.Low, () =>
    {
        if (tries == 0 || !ReferenceEquals(_rows.SelectedItem, row))
        {
            return;
        }
        _rows.UpdateLayout();
        if (_rows.ContainerFromItem(row) is ListViewItem shown && _rows.ActualHeight > 0)
        {
            // In the middle, so the entries before and after it show too.
            shown.StartBringIntoView(new BringIntoViewOptions { AnimationDesired = false, VerticalAlignmentRatio = .5 });
            return;
        }

        _rows.ScrollIntoView(row);
        Follow(row, tries - 1);
    });

    private bool IsInView(object row)
    {
        if (_rows.ContainerFromItem(row) is not ListViewItem { ActualHeight: > 0 } shown)
        {
            return false;
        }
        double top = shown.TransformToVisual(_rows).TransformPoint(default).Y;
        return top >= 0 && top + shown.ActualHeight <= _rows.ActualHeight;
    }

    private void Mark()
    {
        _updating = true;
        _rows.SelectedItem = _selected is not null && Shown.Contains(_selected) ? _selected : null;
        _updating = false;
    }

    private void OnSelectionChanged(object sender, SelectionChangedEventArgs args)
    {
        if (_updating || _rows.SelectedItem is not WorkspaceEntry { IsHeading: false } entry || entry == _selected)
        {
            return;
        }
        _selected = entry;
        SelectionChanged?.Invoke(this, EventArgs.Empty);
    }
}
