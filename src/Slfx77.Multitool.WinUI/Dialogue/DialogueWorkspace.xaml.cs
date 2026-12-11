// SPDX-License-Identifier: 0BSD

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.Core.Dialogue.Browse;
using Slfx77.Multitool.Core.Dialogue.Lines;
using Slfx77.Multitool.Core.Presentation.Dialogue;
using Slfx77.Multitool.WinUI.Browsing;
using Slfx77.Multitool.WinUI.Localization;
using Slfx77.Multitool.WinUI.Tables;
using UiLocalization = Slfx77.Multitool.WinUI.Localization.Localization;

namespace Slfx77.Multitool.WinUI.Dialogue;

/// <summary>Hosts the Shared dialogue Browse and Lines views and the application's retained speech control.</summary>
public sealed partial class DialogueWorkspace : UserControl, IDisposable
{
    private LocalizationController? _localization;
    private ConversationBrowseSource? _browseSource;
    private ItemTableBinding<ConversationLinesRow>? _lineBinding;
    private bool _disposed;

    /// <summary>Creates a dialogue workspace before a conversation source is loaded.</summary>
    public DialogueWorkspace() => InitializeComponent();

    /// <summary>Raised on the UI thread when a Browse row is selected.</summary>
    public event EventHandler<ConversationBrowseNode?>? BrowseSelectionChanged;

    /// <summary>Raised on the UI thread when a line or its group is selected.</summary>
    public event EventHandler<ConversationLinesRow?>? LineSelectionChanged;

    /// <summary>Application choices such as the Browse-by mode or Show ID option.</summary>
    public UIElement? BrowseCommands
    {
        get => BrowseCommandsHost.Content as UIElement;
        set => BrowseCommandsHost.Content = value;
    }

    /// <summary>Application breadcrumbs, topic title and commands.</summary>
    public UIElement? ConversationHeader
    {
        get => ConversationHeaderHost.Content as UIElement;
        set => ConversationHeaderHost.Content = value;
    }

    /// <summary>Application replies, repeated lines or end-of-conversation actions.</summary>
    public UIElement? ConversationFooter
    {
        get => ConversationFooterHost.Content as UIElement;
        set => ConversationFooterHost.Content = value;
    }

    /// <summary>The host-owned speech control, or null when the source does not offer speech.</summary>
    public UIElement? SpeechContent
    {
        get => SpeechHost.Content as UIElement;
        set
        {
            SpeechHost.Content = value;
            PlaceSpeechPane(ActualWidth);
        }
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
        Browse.Initialize(localization, "Dialogue.Browse");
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

        if (rows is null)
        {
            Lines.Unbind();
            return;
        }

        var localization = _localization ?? throw new InvalidOperationException("Initialize the dialogue workspace first.");
        _lineBinding = Lines.Bind(ConversationLinesColumns.Create(showSpeaker), rows,
            ConversationLinesColumns.Options(null), localization, searchFields: ConversationLinesColumns.SearchFields);
        _lineBinding.SelectionChanged += OnLineSelectionChanged;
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

    private void OnBrowseSearchChanged(object sender, TextChangedEventArgs args)
    {
        if (_browseSource is { } source)
        {
            source.SetFilter(BrowseSearch.Text);
            Browse.Refresh();
        }
    }

    private void OnBrowseSelectionChanged(object? sender, AssetTreeEventArgs args) =>
        BrowseSelectionChanged?.Invoke(this, args.Node as ConversationBrowseNode);

    private void OnLineSelectionChanged(object? sender, ConversationLinesRow? row) =>
        LineSelectionChanged?.Invoke(this, row);

    private void OnWorkspaceSizeChanged(object sender, SizeChangedEventArgs args) =>
        PlaceSpeechPane(args.NewSize.Width);

    private void PlaceSpeechPane(double width)
    {
        var layout = DialoguePaneLayout.Fit(width, SpeechContent is not null);
        var beside = layout.Mode == DialogueSpeechMode.Beside;
        var below = layout.Mode == DialogueSpeechMode.Below;
        BrowseWidth.Width = new GridLength(layout.Picker);
        SpeechWidth.Width = new GridLength(layout.Speech);
        SpeechGap.Width = new GridLength(beside ? DialoguePaneLayout.SplitterWidth : 0);
        SpeechBelowHeight.Height = below ? GridLength.Auto : new GridLength(0);
        Grid.SetRow(SpeechCard, below ? 1 : 0);
        Grid.SetColumn(SpeechCard, below ? 2 : 4);
        SpeechCard.Visibility = layout.Mode == DialogueSpeechMode.Absent ? Visibility.Collapsed : Visibility.Visible;
    }
}
