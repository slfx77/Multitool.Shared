// SPDX-License-Identifier: 0BSD

using System.Globalization;
using Windows.System;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Slfx77.Multitool.Core.Documents;
using Slfx77.Multitool.Core.Localization;
using Slfx77.Multitool.WinUI.Layout;
using Slfx77.Multitool.WinUI.Localization;
using WinRT;

namespace Slfx77.Multitool.WinUI.Documents;

/// <summary>Displays and searches exact leased asset bytes through bounded native text and hex pages.</summary>
/// <remarks>
///     All public calls belong to the window UI thread. Reader replacement takes ownership immediately;
///     retirement cancels and drains pending reads before releasing the old reader. Localization changes only
///     retained captions. No browser, decoded whole-file string, or independent source session is created.
/// </remarks>
[GeneratedWinRTExposedType]
public sealed partial class AssetContentView : UserControl, IAsyncDisposable
{
    private const int PageBytes = 4096;
    private readonly PresentationActivity _activity;
    private readonly Button _cancel = new() { MinWidth = 0 };
    private readonly StackPanel _commands = new() { Spacing = 6 };

    private readonly TextBox _content = new()
    {
        IsReadOnly = true, AcceptsReturn = true, TextWrapping = TextWrapping.NoWrap,
        FontFamily = new FontFamily("Cascadia Mono, Consolas"), FontSize = 13,
        CornerRadius = new CornerRadius(8), HorizontalAlignment = HorizontalAlignment.Stretch,
        VerticalAlignment = VerticalAlignment.Stretch, Padding = new Thickness(8)
    };

    private readonly ComboBox _encoding = new() { MinWidth = 120, HorizontalAlignment = HorizontalAlignment.Stretch };
    private readonly Button _find = new() { MinWidth = 0 };

    private readonly KeyboardAccelerator _findAccelerator = new()
        { Key = VirtualKey.F, Modifiers = VirtualKeyModifiers.Control };

    private readonly Button _go = new() { MinWidth = 0 };
    private readonly Button _next = new() { MinWidth = 0, Content = new FontIcon { Glyph = "\uE76C", FontSize = 14 } };
    private readonly TextBox _offsetInput = new() { MinWidth = 80, MaxLength = 32, CornerRadius = new CornerRadius(8) };

    private readonly Button _previous = new()
        { MinWidth = 0, Content = new FontIcon { Glyph = "\uE76B", FontSize = 14 } };

    private readonly LinkedList<long> _previousOffsets = new();
    private readonly TextBlock _range = new() { TextWrapping = TextWrapping.Wrap, IsTextSelectionEnabled = true };
    private readonly HashSet<AssetContentReader> _retiredReaders = [];

    private readonly TextBox _searchInput = new()
        { MinWidth = 80, CornerRadius = new CornerRadius(8), MaxLength = 12288 };

    private readonly ComboBox _searchMode = new() { MinWidth = 100, HorizontalAlignment = HorizontalAlignment.Stretch };
    private readonly TextBlock _status = new() { TextWrapping = TextWrapping.Wrap, IsTextSelectionEnabled = true };
    private readonly ComboBox _viewMode = new() { MinWidth = 110, HorizontalAlignment = HorizontalAlignment.Stretch };
    private bool _active = true;
    private long _binding;
    private bool _busy;
    private int _consumed;
    private Task? _disposal;
    private bool _disposed;
    private bool _initializing;
    private long? _lastMatch;
    private string? _lastQuery;
    private LocalizationController? _localization;
    private bool _needsRefresh;
    private long _offset;
    private AssetContentReader? _reader;
    private bool _ready;
    private long _request;
    private CancellationTokenSource? _requestCancellation;
    private CancellationTokenRegistration _sourceRetirement;
    private Task _transition = Task.CompletedTask;
    private Task _work = Task.CompletedTask;

    /// <summary>Creates retained native fields, commands and a selectable bounded content surface.</summary>
    public AssetContentView()
    {
        var selectors = Row(_viewMode, _encoding);
        var navigation = Row(_previous, _next, _offsetInput, _go);
        navigation.ColumnDefinitions[2].Width = new GridLength(1, GridUnitType.Star);
        navigation.ColumnDefinitions[3].Width = GridLength.Auto;
        var search = Row(_searchInput, _searchMode, _find, _cancel);
        search.ColumnDefinitions[0].Width = new GridLength(1, GridUnitType.Star);
        search.ColumnDefinitions[3].Width = GridLength.Auto;
        _commands.Children.Add(selectors);
        _commands.Children.Add(navigation);
        _commands.Children.Add(search);
        _commands.Children.Add(_range);
        var layout = new Grid { RowSpacing = 8, Margin = new Thickness(8) };
        layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        layout.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        Grid.SetRow(_content, 1);
        Grid.SetRow(_status, 2);
        layout.Children.Add(_commands);
        layout.Children.Add(_content);
        layout.Children.Add(_status);
        ScrollViewer.SetHorizontalScrollBarVisibility(_content, ScrollBarVisibility.Auto);
        ScrollViewer.SetVerticalScrollBarVisibility(_content, ScrollBarVisibility.Auto);
        Content = layout;
        _activity = new PresentationActivity(this, UpdatePresentationActivity, UpdatePresentationActivity);
        _viewMode.SelectionChanged += OnDisplayChanged;
        _encoding.SelectionChanged += OnDisplayChanged;
        _previous.Click += OnPrevious;
        _next.Click += OnNext;
        _go.Click += OnGo;
        _find.Click += OnFind;
        _cancel.Click += OnCancel;
        _offsetInput.KeyDown += OnOffsetKeyDown;
        _searchInput.KeyDown += OnSearchKeyDown;
        _findAccelerator.Invoked += OnFindAccelerator;
        KeyboardAccelerators.Add(_findAccelerator);
        RefreshCommands();
    }

    /// <summary>Combines explicit workflow activation with current loaded ancestor visibility.</summary>
    private bool IsPresentationActive => _active && _activity.IsActive;

    /// <summary>The retained display mode, independent of translated captions.</summary>
    private bool IsText => _viewMode.SelectedItem is ComboBoxItem { Tag: true };

    /// <summary>The retained encoding identity used for both text pages and textual search patterns.</summary>
    private AssetContentEncoding SelectedEncoding =>
        _encoding.SelectedItem is ComboBoxItem { Tag: AssetContentEncoding encoding }
            ? encoding
            : AssetContentEncoding.Utf8;

    /// <summary>Cancels and drains all requests and replacements before disposing the final reader exactly once.</summary>
    public ValueTask DisposeAsync()
    {
        if (_disposal is { IsCompleted: false } ||
            (_disposal is { IsCompletedSuccessfully: true } && _retiredReaders.Count == 0))
        {
            return new ValueTask(_disposal);
        }

        _disposed = true;
        ++_binding;
        _sourceRetirement.Dispose();
        _sourceRetirement = default;
        CancelRequest();
        if (_reader is { } reader)
        {
            _retiredReaders.Add(reader);
        }

        _reader = null;
        _activity.Dispose();
        _viewMode.SelectionChanged -= OnDisplayChanged;
        _encoding.SelectionChanged -= OnDisplayChanged;
        _previous.Click -= OnPrevious;
        _next.Click -= OnNext;
        _go.Click -= OnGo;
        _find.Click -= OnFind;
        _cancel.Click -= OnCancel;
        _offsetInput.KeyDown -= OnOffsetKeyDown;
        _searchInput.KeyDown -= OnSearchKeyDown;
        _findAccelerator.Invoked -= OnFindAccelerator;
        KeyboardAccelerators.Remove(_findAccelerator);
        RefreshCommands();
        _disposal = RetireAsync(_transition, _work);
        return new ValueTask(_disposal);
    }

    /// <summary>Reports source or decoding failures through the containing workflow's existing diagnostic owner.</summary>
    public event EventHandler<Exception>? Failed;

    /// <summary>Uses the existing window's display owner without creating another language or source service.</summary>
    /// <param name="localization">The borrowed retained localization controller.</param>
    /// <param name="automationPrefix">The stable consumer-specific automation namespace.</param>
    /// <exception cref="InvalidOperationException">A different window already owns this control.</exception>
    public void Initialize(LocalizationController localization, string automationPrefix = "AssetContent") =>
        Initialize(localization, automationPrefix, alignCommands: false);

    /// <summary>Initializes the same content commands, optionally arranging them in two aligned columns.</summary>
    /// <param name="localization">The borrowed retained localization controller.</param>
    /// <param name="automationPrefix">The stable consumer-specific automation namespace.</param>
    /// <param name="alignCommands">Whether paging, offset and search use equal-width paired rows.</param>
    public void Initialize(LocalizationController localization, string automationPrefix, bool alignCommands)
    {
        ArgumentNullException.ThrowIfNull(localization);
        ArgumentException.ThrowIfNullOrWhiteSpace(automationPrefix);
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (_localization is not null)
        {
            if (!ReferenceEquals(_localization, localization))
            {
                throw new InvalidOperationException("The content view belongs to another window.");
            }

            return;
        }

        if (alignCommands)
        {
            ArrangeAlignedCommands();
        }

        _localization = localization;
        Localization.Localization.SetContext(this, localization);
        _initializing = true;
        try
        {
            Choice(_viewMode, "AssetContent.Hex", false);
            Choice(_viewMode, "AssetContent.Text", true);
            Choice(_encoding, "AssetContent.Utf8", AssetContentEncoding.Utf8);
            Choice(_encoding, "AssetContent.Utf16Le", AssetContentEncoding.Utf16LittleEndian);
            Choice(_encoding, "AssetContent.Utf16Be", AssetContentEncoding.Utf16BigEndian);
            Choice(_encoding, "AssetContent.Latin1", AssetContentEncoding.Latin1);
            Choice(_searchMode, "AssetContent.Text", false);
            Choice(_searchMode, "AssetContent.Hex", true);
            _viewMode.SelectedIndex = 0;
            _encoding.SelectedIndex = 0;
            _searchMode.SelectedIndex = 0;
        }
        finally
        {
            _initializing = false;
        }

        Identify(_viewMode, "View", "AssetContent.View");
        Identify(_encoding, "Encoding", "AssetContent.Encoding");
        Identify(_searchMode, "SearchMode", "AssetContent.SearchMode");
        Identify(_previous, "Previous", "AssetContent.Previous");
        Identify(_next, "Next", "AssetContent.Next");
        Identify(_go, "Go", "AssetContent.Go");
        Identify(_find, "Find", "AssetContent.FindNext");
        Identify(_cancel, "Cancel", "AssetContent.Cancel");
        Identify(_content, "Content", "AssetContent.Content");
        Identify(_offsetInput, "Offset", "AssetContent.Offset");
        Identify(_searchInput, "Search", "AssetContent.Search");
        AutomationProperties.SetAutomationId(_range, automationPrefix + ".Range");
        AutomationProperties.SetAutomationId(_status, automationPrefix + ".Status");
        Bind(_offsetInput, TextBox.PlaceholderTextProperty, "AssetContent.OffsetHint");
        Bind(_searchInput, TextBox.PlaceholderTextProperty, "AssetContent.SearchHint");
        Bind(_go, ContentControl.ContentProperty, "AssetContent.Go");
        Bind(_find, ContentControl.ContentProperty, "AssetContent.FindNext");
        Bind(_cancel, ContentControl.ContentProperty, "AssetContent.Cancel");
        Bind(_content, ToolTipService.ToolTipProperty, "AssetContent.Boundaries");
        Bind(_range, TextBlock.TextProperty, "AssetContent.Empty");
        Status("AssetContent.Ready");
        RefreshCommands();

        // Captures only display identity; no source operation runs during language changes.
        // <summary>Assigns a stable automation identity and binds the element's localized name and tooltip.</summary>
        // <param name="element">The existing UI element; ownership remains with the containing control.</param>
        // <param name="suffix">The invariant suffix appended to the captured automation namespace.</param>
        // <param name="key">The shared display-resource key used for both name and tooltip.</param>
        // <remarks>Uses the current window's retained localization bindings without starting source operations.</remarks>
        void Identify(FrameworkElement element, string suffix, string key)
        {
            AutomationProperties.SetAutomationId(element, automationPrefix + "." + suffix);
            Bind(element, AutomationProperties.NameProperty, key);
            Bind(element, ToolTipService.ToolTipProperty, key);
        }
    }

    /// <summary>Takes ownership immediately, cancels obsolete work and drains old readers before presenting the new source.</summary>
    /// <param name="reader">The new owner, or null to clear. A superseded reader is still disposed exactly once.</param>
    /// <returns>Completion after prior retirement and, when active, the first bounded page attempt.</returns>
    /// <exception cref="InvalidOperationException">Initialize was not called; the incoming reader is still retired.</exception>
    /// <exception cref="ObjectDisposedException">This view retired; the incoming reader is still retired.</exception>
    public Task SetReaderAsync(AssetContentReader? reader)
    {
        if (_disposed || _localization is null)
        {
            if (reader is not null)
            {
                _retiredReaders.Add(reader);
            }

            _transition = RejectReaderAsync(_disposal ?? _transition);
            return _transition;
        }

        if (ReferenceEquals(reader, _reader) && _retiredReaders.Count == 0 && !_transition.IsFaulted)
        {
            return _transition;
        }

        var previous = _reader;
        if (previous is not null && !ReferenceEquals(previous, reader))
        {
            _retiredReaders.Add(previous);
        }

        _reader = reader;
        var binding = ++_binding;
        _sourceRetirement.Dispose();
        _sourceRetirement = default;
        if (reader is not null)
        {
            _sourceRetirement = reader.SourceCancellation.Register(() => DispatcherQueue.TryEnqueue(() =>
            {
                if (!_disposed && binding == _binding && ReferenceEquals(reader, _reader))
                {
                    _ = ClearRetiredSourceAsync();
                }
            }));
        }

        CancelRequest();
        var oldWork = _work;
        _work = Task.CompletedTask;
        _ready = false;
        _busy = false;
        _offset = 0;
        _consumed = 0;
        _previousOffsets.Clear();
        _lastQuery = null;
        _lastMatch = null;
        _needsRefresh = reader is not null;
        _content.Text = string.Empty;
        _offsetInput.Text = "0";
        Bind(_range, TextBlock.TextProperty, "AssetContent.Empty");
        Status("AssetContent.Ready");
        RefreshCommands();
        _transition = ReplaceAsync(_transition, oldWork, reader, binding);
        return _transition;
    }

    /// <summary>Cancels and drains all source work and retires the current reader without disposing the window service.</summary>
    public Task ClearAsync()
    {
        return SetReaderAsync(null);
    }

    /// <summary>Stops hidden work without resetting the retained source, search, mode or page.</summary>
    /// <param name="active">Whether the preview itself is visible and its owning workflow is active.</param>
    public void SetPresentationActive(bool active)
    {
        if (_disposed || _active == active)
        {
            return;
        }

        _active = active;
        UpdatePresentationActivity();
    }

    /// <summary>Cancels work during visual departure and resumes only the retained page after activation.</summary>
    private void UpdatePresentationActivity()
    {
        if (_disposed)
        {
            return;
        }

        if (!IsPresentationActive)
        {
            if (_busy)
            {
                _needsRefresh = true;
            }

            CancelRequest();
            _busy = false;
        }
        else if (_ready && _reader is not null && _needsRefresh)
        {
            _ = LoadPageAsync();
        }

        RefreshCommands();
    }

    /// <summary>Observes source-triggered retirement failures while keeping failed owners available for retry.</summary>
    private async Task ClearRetiredSourceAsync()
    {
        try
        {
            await ClearAsync();
        }
        catch (Exception error)
        {
            ReportFailure(error);
        }
    }

    /// <summary>Retires an incoming owner even when the view cannot admit it.</summary>
    private async Task RejectReaderAsync(Task previous)
    {
        await DrainPreviousAsync(previous);
        await RetireReadersAsync();
        ObjectDisposedException.ThrowIf(_disposed, this);
        throw new InvalidOperationException("Initialize the content view first.");
    }

    /// <summary>Serializes replacement and retirement while rejecting an already superseded incoming source.</summary>
    private async Task ReplaceAsync(Task priorTransition, Task oldWork, AssetContentReader? incoming, long binding)
    {
        await Task.Yield();
        await DrainPreviousAsync(priorTransition);
        try
        {
            await oldWork;
        }
        finally
        {
            await RetireReadersAsync();
        }

        if (_disposed || binding != _binding || !ReferenceEquals(incoming, _reader))
        {
            return;
        }

        _ready = incoming is not null;
        RefreshCommands();
        if (IsPresentationActive && _ready)
        {
            await LoadPageAsync();
        }
    }

    /// <summary>Queues one cancellable request after earlier work drains, containing native event failures.</summary>
    private Task RunAsync(Func<AssetContentReader, CancellationToken, Task> action)
    {
        if (_disposed || !IsPresentationActive || !_ready || _reader is not { } reader)
        {
            return Task.CompletedTask;
        }

        CancelRequest();
        var cancellation = new CancellationTokenSource();
        _requestCancellation = cancellation;
        var request = ++_request;
        var binding = _binding;
        _busy = true;
        RefreshCommands();
        _work = ExecuteAsync(_work, reader, action, cancellation, binding, request);
        return _work;
    }

    /// <summary>Waits for the previous request, then admits publication only for the still-visible exact binding.</summary>
    private async Task ExecuteAsync(Task previous, AssetContentReader reader,
        Func<AssetContentReader, CancellationToken, Task> action, CancellationTokenSource cancellation,
        long binding, long request)
    {
        await Task.Yield();
        try
        {
            await previous;
            cancellation.Token.ThrowIfCancellationRequested();
            if (_disposed || !IsPresentationActive || binding != _binding || request != _request)
            {
                return;
            }

            reader.SourceCancellation.ThrowIfCancellationRequested();
            await action(reader, cancellation.Token);
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested ||
                                                 reader.SourceCancellation.IsCancellationRequested)
        {
            if (!_disposed && IsPresentationActive && binding == _binding && request == _request)
            {
                Status("AssetContent.Canceled");
            }
        }
        catch (Exception error)
        {
            if (!_disposed && IsPresentationActive && binding == _binding && request == _request)
            {
                Status("AssetContent.Failed", error.Message);
                ReportFailure(error);
            }
        }
        finally
        {
            if (ReferenceEquals(_requestCancellation, cancellation))
            {
                _requestCancellation = null;
            }

            cancellation.Dispose();
            if (!_disposed && binding == _binding && request == _request)
            {
                _busy = false;
                RefreshCommands();
            }
        }
    }

    /// <summary>Reads just one page and text lookahead, preserving complete trailing code points for the next page.</summary>
    private Task LoadPageAsync()
    {
        var offset = _offset;
        var text = IsText;
        var encoding = SelectedEncoding;
        _needsRefresh = true;
        _consumed = 0;
        return RunAsync(async (reader, token) =>
        {
            Status("AssetContent.Loading");
            var result = await PresentPageAsync(reader, offset, text, encoding, token);
            if (result.Presented)
            {
                Status(result.Invalid ? "AssetContent.InvalidText" : "AssetContent.Ready");
            }
        });
    }

    /// <summary>Reads and formats one bounded window, checking visibility before both formatting and publication.</summary>
    private async Task<(bool Presented, bool Invalid)> PresentPageAsync(AssetContentReader reader, long offset,
        bool text, AssetContentEncoding encoding, CancellationToken token)
    {
        var page = await reader.ReadAsync(offset, text ? PageBytes + 4 : PageBytes, token);
        token.ThrowIfCancellationRequested();
        reader.SourceCancellation.ThrowIfCancellationRequested();
        if (!IsPresentationActive)
        {
            _needsRefresh = true;
            return (false, false);
        }

        var content = text ? AssetContentFormatting.FormatText(page.Bytes.Span, offset, encoding) : null;
        var rendered = content?.Text ?? AssetContentFormatting.FormatHex(page.Bytes.Span, offset);
        token.ThrowIfCancellationRequested();
        reader.SourceCancellation.ThrowIfCancellationRequested();
        if (!IsPresentationActive)
        {
            _needsRefresh = true;
            return (false, false);
        }

        _content.Text = rendered;
        _consumed = content?.ConsumedByteCount ?? page.Bytes.Length;
        _needsRefresh = false;
        _offsetInput.Text = offset.ToString(CultureInfo.InvariantCulture);
        Bind(_range, TextBlock.TextProperty, "AssetContent.Range", offset, offset + _consumed, reader.Length);
        return (true, content?.HadInvalidBytes == true);
    }

    /// <summary>Finds the next exact encoded pattern and then presents the bounded page beginning at that match.</summary>
    private Task FindAsync()
    {
        var query = _searchInput.Text;
        var hex = _searchMode.SelectedItem is ComboBoxItem { Tag: true };
        var encoding = SelectedEncoding;
        byte[] pattern;
        try
        {
            pattern = hex
                ? AssetContentFormatting.ParseHexPattern(query)
                : AssetContentFormatting.EncodeSearchPattern(query, encoding);
        }
        catch (Exception error) when (error is ArgumentException or FormatException)
        {
            Status("AssetContent.InvalidPattern", error.Message);
            return Task.CompletedTask;
        }

        var identity = string.Create(CultureInfo.InvariantCulture, $"{hex}:{encoding}:{query}");
        var start = identity == _lastQuery && _lastMatch is { } previous ? previous + 1 : _offset;
        _lastQuery = identity;
        return RunAsync(async (reader, token) =>
        {
            Status("AssetContent.Searching");
            var match = await reader.FindAsync(pattern, start, token);
            token.ThrowIfCancellationRequested();
            reader.SourceCancellation.ThrowIfCancellationRequested();
            if (!IsPresentationActive)
            {
                _needsRefresh = true;
                return;
            }

            if (match is null)
            {
                Status("AssetContent.NotFound");
                return;
            }

            var offset = match.Value;
            var result = await PresentPageAsync(reader, offset, IsText, encoding, token);
            if (!result.Presented)
            {
                return;
            }

            RememberOffset(_offset);
            _offset = offset;
            _lastMatch = offset;
            Status(result.Invalid ? "AssetContent.FoundInvalidText" : "AssetContent.Found", offset);
        });
    }

    /// <summary>Admits an explicit decimal or 0x-prefixed hexadecimal source offset without narrowing to an int.</summary>
    private void GoToOffset()
    {
        if (_reader is null || _busy)
        {
            return;
        }

        var value = _offsetInput.Text.Trim();
        var hex = value.StartsWith("0x", StringComparison.OrdinalIgnoreCase);
        if (!long.TryParse(hex ? value.AsSpan(2) : value.AsSpan(),
                hex ? NumberStyles.AllowHexSpecifier : NumberStyles.None,
                CultureInfo.InvariantCulture, out var offset) || offset < 0 || offset > _reader.Length)
        {
            Status("AssetContent.InvalidOffset", _reader.Length);
            return;
        }

        RememberOffset(_offset);
        _offset = offset;
        _lastMatch = null;
        _lastQuery = null;
        _ = LoadPageAsync();
    }

    /// <summary>Updates retained native command admission without changing source or search state.</summary>
    private void RefreshCommands()
    {
        var available = !_disposed && IsPresentationActive && _ready && _reader is not null;
        _viewMode.IsEnabled = available && !_busy;
        _encoding.IsEnabled = available && !_busy;
        _previous.IsEnabled = available && !_busy && (_previousOffsets.Count > 0 || _offset > 0);
        _next.IsEnabled = available && !_busy && _consumed > 0 && _offset + _consumed < _reader!.Length;
        _go.IsEnabled = available && !_busy;
        _offsetInput.IsEnabled = available && !_busy;
        _searchInput.IsEnabled = available && !_busy;
        _searchMode.IsEnabled = available && !_busy;
        _find.IsEnabled = available && !_busy;
        _cancel.IsEnabled = available && _busy;
    }

    /// <summary>Keeps at most 256 recent exact boundaries without growing memory with asset length or navigation duration.</summary>
    private void RememberOffset(long offset)
    {
        _previousOffsets.AddLast(offset);
        if (_previousOffsets.Count > 256)
        {
            _previousOffsets.RemoveFirst();
        }
    }

    /// <summary>Requests cancellation without releasing a reader that still owns in-flight I/O.</summary>
    private void CancelRequest()
    {
        _requestCancellation?.Cancel();
    }

    /// <summary>Reloads the same offset only for an explicit mode or encoding selection.</summary>
    private void OnDisplayChanged(object sender, SelectionChangedEventArgs args)
    {
        if (!_initializing && !_disposed)
        {
            _previousOffsets.Clear();
            _ = LoadPageAsync();
        }
    }

    /// <summary>Moves back to the preceding exact text boundary, or one bounded page before an explicit offset.</summary>
    private void OnPrevious(object sender, RoutedEventArgs args)
    {
        if (_busy || !_ready)
        {
            return;
        }

        _lastMatch = null;
        _lastQuery = null;
        if (_previousOffsets.Last is { } previous)
        {
            _offset = previous.Value;
            _previousOffsets.RemoveLast();
            _ = LoadPageAsync();
        }
        else
        {
            _ = LoadPreviousPageAsync();
        }
    }

    /// <summary>Aligns an older previous page using eight bytes of context instead of retaining unbounded page history.</summary>
    private Task LoadPreviousPageAsync()
    {
        var candidate = Math.Max(0, _offset - PageBytes);
        var text = IsText;
        var encoding = SelectedEncoding;
        return RunAsync(async (reader, token) =>
        {
            Status("AssetContent.Loading");
            var target = candidate;
            if (text && candidate > 0)
            {
                var windowOffset = Math.Max(0, candidate - 4);
                var window = await reader.ReadAsync(windowOffset, 8, token);
                token.ThrowIfCancellationRequested();
                reader.SourceCancellation.ThrowIfCancellationRequested();
                if (!IsPresentationActive)
                {
                    _needsRefresh = true;
                    return;
                }

                target = AssetContentFormatting.AlignTextOffset(window.Bytes.Span, windowOffset, candidate, encoding);
            }

            var result = await PresentPageAsync(reader, target, text, encoding, token);
            if (!result.Presented)
            {
                return;
            }

            _offset = target;
            Status(result.Invalid ? "AssetContent.InvalidText" : "AssetContent.Ready");
        });
    }

    /// <summary>Advances by the bytes consumed by this page, including complete code points beyond the nominal boundary.</summary>
    private void OnNext(object sender, RoutedEventArgs args)
    {
        if (_busy || !_ready || _consumed == 0)
        {
            return;
        }

        RememberOffset(_offset);
        _offset += _consumed;
        _lastMatch = null;
        _lastQuery = null;
        _ = LoadPageAsync();
    }

    /// <summary>Handles the explicit go-to-offset command.</summary>
    private void OnGo(object sender, RoutedEventArgs args)
    {
        GoToOffset();
    }

    /// <summary>Handles the explicit forward-search command.</summary>
    private void OnFind(object sender, RoutedEventArgs args)
    {
        _ = FindAsync();
    }

    /// <summary>Cancels the active page read or search while retaining the current source.</summary>
    private void OnCancel(object sender, RoutedEventArgs args)
    {
        CancelRequest();
    }

    /// <summary>Uses Enter in the offset field without interfering with other native text editing keys.</summary>
    private void OnOffsetKeyDown(object sender, KeyRoutedEventArgs args)
    {
        if (args.Key == VirtualKey.Enter)
        {
            args.Handled = true;
            GoToOffset();
        }
    }

    /// <summary>Uses Enter in the search field while preserving the native edit buffer.</summary>
    private void OnSearchKeyDown(object sender, KeyRoutedEventArgs args)
    {
        if (args.Key == VirtualKey.Enter && !_busy)
        {
            args.Handled = true;
            _ = FindAsync();
        }
    }

    /// <summary>Focuses the existing search field for Ctrl+F without creating a flyout or changing the source.</summary>
    private void OnFindAccelerator(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        if (IsPresentationActive && !_disposed)
        {
            _searchInput.Focus(FocusState.Keyboard);
            _searchInput.SelectAll();
            args.Handled = true;
        }
    }

    /// <summary>Creates one retained selector item with an invariant tag and a live shared caption.</summary>
    private void Choice(ComboBox selector, string key, object tag)
    {
        var item = new ComboBoxItem { Tag = tag };
        var localization = _localization!;
        localization.BindChoice(item, catalog => SharedStrings.Create(catalog.Culture,
            localization.Language.IsPseudoLocalized).GetString(key));
        selector.Items.Add(item);
    }

    /// <summary>Binds only presentation properties through the containing window's shared string catalog.</summary>
    private void Bind(DependencyObject target, DependencyProperty property, string key, params object?[] arguments)
    {
        var localization = _localization;
        if (localization is null)
        {
            return;
        }

        localization.Bind(target, property, catalog => SharedStrings.Create(catalog.Culture,
            localization.Language.IsPseudoLocalized).Format(key, arguments));
    }

    /// <summary>Changes the live status caption without rerunning reads when the language changes.</summary>
    private void Status(string key, params object?[] arguments)
    {
        Bind(_status, TextBlock.TextProperty, key, arguments);
    }

    private void ArrangeAlignedCommands()
    {
        foreach (var row in _commands.Children.OfType<Grid>())
        {
            row.Children.Clear();
        }
        _commands.Children.Clear();

        _commands.Children.Add(AlignedRow(_viewMode, _encoding));
        _commands.Children.Add(AlignedRow(_previous, _next));
        _commands.Children.Add(AlignedRow(_offsetInput, _go));
        _commands.Children.Add(AlignedRow(_searchInput, _find));
        _commands.Children.Add(AlignedRow(_searchMode, _cancel));
        _commands.Children.Add(_range);
    }

    private static Grid AlignedRow(FrameworkElement left, FrameworkElement right)
    {
        left.MinWidth = right.MinWidth = 0;
        left.HorizontalAlignment = right.HorizontalAlignment = HorizontalAlignment.Stretch;
        var row = Row(left, right);
        row.ColumnDefinitions[0].Width = new GridLength(1, GridUnitType.Star);
        return row;
    }

    /// <summary>Builds a compact row with flexible final content and consistent spacing.</summary>
    private static Grid Row(params FrameworkElement[] children)
    {
        var row = new Grid { ColumnSpacing = 6 };
        for (var index = 0; index < children.Length; index++)
        {
            row.ColumnDefinitions.Add(new ColumnDefinition
            {
                Width = index == children.Length - 1
                    ? new GridLength(1, GridUnitType.Star)
                    : GridLength.Auto
            });
            Grid.SetColumn(children[index], index);
            row.Children.Add(children[index]);
        }

        return row;
    }

    /// <summary>Drains replacement and UI continuations, then retries all reader owners retained after failed retirement.</summary>
    private async Task RetireAsync(Task transition, Task work)
    {
        await DrainPreviousAsync(transition);
        try
        {
            await work;
        }
        finally
        {
            await RetireReadersAsync();
        }
    }

    /// <summary>Waits for a previously reported transition without poisoning every later cleanup attempt.</summary>
    private static async Task DrainPreviousAsync(Task transition)
    {
        try
        {
            await transition;
        }
        catch (Exception)
        {
            /* Its awaiting caller received the failure; retained owners are retried below. */
        }
    }

    /// <summary>Releases retiring owners individually and retains every failure for a later clear or shutdown retry.</summary>
    private async Task RetireReadersAsync()
    {
        List<Exception>? failures = null;
        foreach (var reader in _retiredReaders.ToArray())
        {
            try
            {
                await reader.DisposeAsync();
                _retiredReaders.Remove(reader);
            }
            catch (Exception error)
            {
                (failures ??= []).Add(error);
                ReportFailure(error);
            }
        }

        if (failures is not null)
        {
            throw new AggregateException("Asset content readers could not finish retirement.", failures);
        }
    }

    /// <summary>Reports an operation or ownership failure without letting a diagnostic callback abandon retained owners.</summary>
    private void ReportFailure(Exception error)
    {
        try
        {
            Failed?.Invoke(this, error);
        }
        catch (Exception callbackError)
        {
            error.Data["AssetContentView.FailedCallback"] = callbackError;
        }
    }
}
