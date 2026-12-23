// SPDX-License-Identifier: 0BSD

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.Core.Dialogue;
using Slfx77.Multitool.Core.Dialogue.Browse;
using Slfx77.Multitool.Core.Dialogue.Lines;
using Slfx77.Multitool.Core.Presentation.Dialogue;
using Slfx77.Multitool.Core.Tables;
using Slfx77.Multitool.WinUI.Browsing;
using Slfx77.Multitool.WinUI.Localization;
using Slfx77.Multitool.WinUI.Tables;
using Slfx77.Multitool.WinUI.Workspaces;
using UiLocalization = Slfx77.Multitool.WinUI.Localization.Localization;

namespace Slfx77.Multitool.WinUI.Dialogue;

/// <summary>Hosts the Shared dialogue Browse and Lines views and the application's retained speech control.</summary>
public sealed partial class DialogueWorkspace : UserControl, IDisposable
{
    private LocalizationController? _localization;
    private ConversationBrowseSource? _browseSource;
    private ItemTableBinding<ConversationLinesRow>? _lineBinding;
    private ConversationLinesRows? _rows;
    private bool _disposed;

    private readonly PaneHeading _topic = new();
    private readonly ColumnMenu<ConversationLinesRow> _columns = new(ConversationLinesColumns.LineId, "Dialogue.Columns");
    private readonly Grid _speechHead = new()
    {
        ColumnDefinitions = { new ColumnDefinition(), new ColumnDefinition { Width = GridLength.Auto } }
    };
    private TextBlock? _speechTitle;
    private bool _hasVoices = true;
    private double? _browseWidth;
    private object? _opened;

    /// <summary>Creates a dialogue workspace before a conversation source is loaded.</summary>
    public DialogueWorkspace()
    {
        InitializeComponent();
        _columns.Button.Margin = new Thickness(0, 0, WorkspaceMetrics.Inset, 0);
        Grid.SetColumn(_columns.Button, 1);
        LinesPane.Header = new Grid
        {
            ColumnSpacing = WorkspaceMetrics.Gap,
            ColumnDefinitions = { new ColumnDefinition(), new ColumnDefinition { Width = GridLength.Auto } },
            Children = { _topic, _columns.Button }
        };
        _columns.Changed += (_, _) => _columns.ApplyTo(_lineBinding);
        LinesPane.UseCanvas();
    }

    /// <summary>Raised on the UI thread when a Browse row is selected.</summary>
    public event EventHandler<ConversationBrowseNode?>? BrowseSelectionChanged;

    /// <summary>Raised on the UI thread when a line or its group is selected.</summary>
    public event EventHandler<ConversationLinesRow?>? LineSelectionChanged;

    /// <summary>Application choices such as the Browse-by mode or Show ID option.</summary>
    public UIElement? BrowseCommands
    {
        get => BrowseCommandsHost.Content as UIElement;
        set
        {
            BrowseCommandsHost.Content = value;
            BrowseCommandsHost.Visibility = value is null ? Visibility.Collapsed : Visibility.Visible;
        }
    }

    /// <summary>Names the open topic in the bar over its lines.</summary>
    /// <param name="name">The topic's name, or an empty text.</param>
    /// <param name="source">The file or table it comes from, or null.</param>
    public void ShowTopic(string name, string? source = null) => _topic.Show(name, source);

    /// <summary>Hides columns a game leaves empty, such as Then or Voice, until the person asks for them.</summary>
    /// <param name="columnIds">Column identities from <see cref="ConversationLinesColumns" />.</param>
    public void HideColumns(params IEnumerable<string> columnIds) => _columns.Hide(columnIds);

    /// <summary>Optional application content between the topic's bar and its lines.</summary>
    public UIElement? ConversationHeader
    {
        get => ConversationHeaderHost.Content as UIElement;
        set
        {
            ConversationHeaderHost.Content = value;
            ConversationHeaderHost.Visibility = value is null ? Visibility.Collapsed : Visibility.Visible;
        }
    }

    /// <summary>The chosen line's details, replies or end-of-conversation actions. A divider separates them from the lines; a strip of tabs stands directly below it.</summary>
    public UIElement? ConversationFooter
    {
        get => ConversationFooterHost.Content as UIElement;
        set
        {
            ConversationFooterHost.Content = value;
            ConversationFooterFrame.Visibility = value is null ? Visibility.Collapsed : Visibility.Visible;
        }
    }

    /// <summary>The host-owned speech control, or null when the source does not offer speech. It fills the pane's width, so content without panel sections brings its own inset.</summary>
    public UIElement? SpeechContent
    {
        get => SpeechHost.Content as UIElement;
        set
        {
            SpeechHost.Content = value;
            PlaceSpeechPane(ActualWidth);
        }
    }

    /// <summary>Whether the open source has recorded lines. Without them the pane beside the lines is headed as the line's details, not as audio.</summary>
    public bool HasVoices
    {
        get => _hasVoices;
        set
        {
            _hasVoices = value;
            NameSpeechPane();
        }
    }

    /// <summary>Shows the selected line's state at the end of the speech pane's head, such as "Matched".</summary>
    /// <param name="text">The localized state, or null for none.</param>
    /// <param name="severity">Colors the state: success in green, a warning or failure in amber, anything else plain.</param>
    /// <param name="hint">Hover text that says more, or null.</param>
    public void ShowSpeechState(string? text, TableStatusSeverity severity = TableStatusSeverity.None, string? hint = null)
    {
        while (_speechHead.Children.Count > 1)
        {
            _speechHead.Children.RemoveAt(1);
        }
        if (string.IsNullOrEmpty(text))
        {
            return;
        }
        var badge = StatusBadge.Create(text, severity);
        badge.VerticalAlignment = VerticalAlignment.Center;
        badge.Margin = new Thickness(0, 0, WorkspaceMetrics.Inset, 0);
        ToolTipService.SetToolTip(badge, hint);
        Grid.SetColumn(badge, 1);
        _speechHead.Children.Add(badge);
    }

    /// <summary>Binds the workspace to its window's display language on the UI thread.</summary>
    public void Initialize(LocalizationController localization)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentNullException.ThrowIfNull(localization);
        if (_localization is not null)
        {
            throw new InvalidOperationException("The dialogue workspace already belongs to a window.");
        }

        _localization = localization;
        UiLocalization.SetContext(this, localization);
        UiLocalization.BindShared(BrowseSearch, TextBox.PlaceholderTextProperty, "Dialogue.Browse.Search");
        UiLocalization.BindShared(BrowseSearch, AutomationProperties.NameProperty, "Dialogue.Browse.Search");
        _speechTitle = WorkspacePane.Title(string.Empty);
        NameSpeechPane();
        _speechHead.Children.Add(_speechTitle);
        SpeechPane.Header = _speechHead;
        _columns.Initialize(localization);
        var topics = WorkspacePane.Title(string.Empty);
        localization.BindShared(topics, TextBlock.TextProperty, "Dialogue.Browse.Topics");
        BrowsePane.Header = topics;
        BrowsePane.EnableFold(localization, localization.Shared("Dialogue.Browse.Topics"), "Dialogue.Browse.Fold", foldsRight: false);
        BrowsePane.OpenChanged += (_, _) =>
        {
            if (!BrowsePane.IsOpen)
            {
                _browseWidth = BrowseWidth.ActualWidth;
            }
            PlaceSpeechPane(ActualWidth);
            if (BrowsePane.IsOpen && _browseWidth is { } width)
            {
                BrowseWidth.Width = new GridLength(width);
            }
        };
        Browse.Initialize(localization, "Dialogue.Browse");
        Browse.ShowsSource = false;
        Browse.SelectionChanged += OnBrowseSelectionChanged;
    }

    /// <summary>Replaces the browse tree after a source or browse mode change.</summary>
    public void SetBrowseSource(ConversationBrowseSource? source)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (source is not null && _localization is null)
        {
            throw new InvalidOperationException("Initialize the dialogue workspace first.");
        }

        _browseSource = source;
        _opened = null;
        if (source is null)
        {
            Browse.Unbind();
            return;
        }

        source.SetFilter(BrowseSearch.Text);
        Browse.Bind(source);
    }

    /// <summary>Replaces the Lines table; the application supplies the visible topic scope.</summary>
    public void SetLines(ConversationLinesRows? rows, bool showSpeaker = true)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (_lineBinding is { } previous)
        {
            previous.SelectionChanged -= OnLineSelectionChanged;
            _lineBinding = null;
        }

        _rows = rows;
        if (rows is null)
        {
            Lines.Unbind();
            _columns.Button.Visibility = Visibility.Collapsed;
            return;
        }

        var localization = _localization ?? throw new InvalidOperationException("Initialize the dialogue workspace first.");
        var columns = ConversationLinesColumns.Create(showSpeaker);
        _lineBinding = Lines.Bind(columns, rows,
            ConversationLinesColumns.Options(null), localization, searchFields: ConversationLinesColumns.SearchFields);
        _lineBinding.SelectionChanged += OnLineSelectionChanged;
        _columns.Show(columns);
        _columns.ApplyTo(_lineBinding);
        // One topic needs no click on its heading to show its lines.
        if (rows.Roots.Count == 1)
        {
            _ = _lineBinding.ExpandAllAsync();
        }
    }

    /// <summary>Opens a topic as if the person had chosen it: its place in the tree, its lines, and one of them.</summary>
    /// <param name="topic">The topic.</param>
    /// <param name="line">The line to select, or null for none.</param>
    /// <returns>True when the tree holds the topic.</returns>
    public async Task<bool> OpenTopicAsync(ConversationKey topic, ConversationKey? line = null)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentNullException.ThrowIfNull(topic);
        if (_browseSource?.Find(topic, ConversationBrowseNodeKind.Topic) is not { } node || !Browse.Reveal(node))
        {
            return false;
        }

        _opened = node;
        BrowseSelectionChanged?.Invoke(this, node);
        if (line is null || _lineBinding is not { } binding || _rows is not { Roots: [var group, ..] } rows)
        {
            return true;
        }

        await binding.ExpandAllAsync();
        var lines = await rows.ChildrenAsync(group, CancellationToken.None);
        if (ReferenceEquals(binding, _lineBinding) && lines.FirstOrDefault(row => row.Line?.Key == line) is { } found)
        {
            binding.SelectedItem = found;
            binding.ShowSelected();
            LineSelectionChanged?.Invoke(this, found);
        }

        return true;
    }

    /// <summary>Detaches projections. The application owns and retires any supplied speech content.</summary>
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        Browse.SelectionChanged -= OnBrowseSelectionChanged;
        _browseSource = null;
        Browse.Unbind();
        if (_lineBinding is { } binding)
        {
            binding.SelectionChanged -= OnLineSelectionChanged;
            _lineBinding = null;
        }

        Lines.Dispose();
        SpeechContent = null;
    }

    private void NameSpeechPane()
    {
        if (_localization is { } localization && _speechTitle is { } title)
        {
            localization.BindShared(title, TextBlock.TextProperty, _hasVoices ? "Dialogue.Audio" : "Dialogue.LineDetails");
        }
    }

    private void OnBrowseSearchChanged(object sender, TextChangedEventArgs args)
    {
        if (_browseSource is { } source)
        {
            source.SetFilter(BrowseSearch.Text);
            Browse.Refresh();
        }
    }

    private void OnBrowseSelectionChanged(object? sender, AssetTreeEventArgs args)
    {
        // The tree reports a topic opened by code again when it draws the row; its lines and selection stay.
        if (args.Node is not null && ReferenceEquals(args.Node, _opened))
        {
            return;
        }
        _opened = args.Node;
        BrowseSelectionChanged?.Invoke(this, args.Node as ConversationBrowseNode);
    }

    private void OnLineSelectionChanged(object? sender, ConversationLinesRow? row) =>
        LineSelectionChanged?.Invoke(this, row);

    private void OnWorkspaceSizeChanged(object sender, SizeChangedEventArgs args) =>
        PlaceSpeechPane(args.NewSize.Width);

    private void PlaceSpeechPane(double width)
    {
        var layout = DialoguePaneLayout.Fit(width, SpeechContent is not null);
        var beside = layout.Mode == DialogueSpeechMode.Beside;
        var below = layout.Mode == DialogueSpeechMode.Below;
        bool open = BrowsePane.IsOpen;
        BrowseWidth.MinWidth = open ? 120 : 0;
        double picker = beside ? layout.Picker : Math.Min(layout.Picker, width * (below ? .33 : .45));
        BrowseWidth.Width = new GridLength(open ? picker : WorkspaceMetrics.FoldedWidth);
        BrowseSplitter.IsHitTestVisible = open;
        SpeechWidth.Width = new GridLength(layout.Speech);
        SpeechGap.Width = new GridLength(beside ? DialoguePaneLayout.SplitterWidth : 0);
        SpeechSplitter.Visibility = beside ? Visibility.Visible : Visibility.Collapsed;
        SpeechBelowHeight.Height = below ? GridLength.Auto : new GridLength(0);
        SpeechPane.MaxHeight = below ? Math.Min(400, (XamlRoot?.Size.Height ?? 900) * .4) : double.PositiveInfinity;
        Grid.SetRow(SpeechPane, below ? 1 : 0);
        Grid.SetColumn(SpeechPane, below ? 2 : 4);
        SpeechPane.Visibility = layout.Mode == DialogueSpeechMode.Absent ? Visibility.Collapsed : Visibility.Visible;
    }
}
