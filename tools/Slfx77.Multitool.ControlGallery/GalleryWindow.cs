using Slfx77.Multitool.WinUI.Browsing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Windows.Graphics;
using Slfx77.Multitool.Core.Caching;
using Slfx77.Multitool.Core.Localization;
using Slfx77.Multitool.WinUI.Dialogs;
using Slfx77.Multitool.WinUI.Images;
using Slfx77.Multitool.WinUI.Localization;
using Slfx77.Multitool.WinUI.Playback;
using Slfx77.Multitool.WinUI.Settings;
using Slfx77.Multitool.WinUI.Shell;

namespace Slfx77.Multitool.ControlGallery;

/// <summary>Composes the actual reusable shell, image, settings and playback controls in one development window.</summary>
internal sealed class GalleryWindow : Window, IAsyncDisposable
{
    private const string DefaultWorkflowPath = @"C:\Synthetic samples\default.sf2";
    private const string ChosenWorkflowPath = @"C:\Synthetic samples\chosen.sf2";
    private readonly DisplayLanguage _language = new(GalleryStrings.Create);
    private readonly ApplicationShell _shell = new();
    private readonly LocalizationController _localization;
    private readonly PresentationActivityProbe _activityProbe;
    private readonly WindowChrome _chrome;
    private readonly ExternalPlaybackTransport _transport = new() { AutomationPrefix = "Gallery.ExternalPlayback" };
    private readonly NativeMediaPreview _nativePreview = new() { Height = 72, IsAudioOnly = true };
    private readonly TextBlock _nativeSourceName = new();
    private readonly SourceToolbar _sourceToolbar = new() { Width = 360, HorizontalAlignment = HorizontalAlignment.Left };
    private readonly TextBlock _toolbarCount = new();
    private readonly ScrollViewer _toolbarPage;
    private readonly WorkflowPathSelector _workflowPath = new();
    private readonly TextBox _workflowPathEditor = new() { MinWidth = 0, Text = DefaultWorkflowPath };
    private readonly Button _workflowPathApply = new()
    {
        MinWidth = 0, HorizontalAlignment = HorizontalAlignment.Stretch,
        HorizontalContentAlignment = HorizontalAlignment.Stretch
    };
    private readonly TextBlock _workflowPathApplied = new()
        { MinWidth = 0, TextWrapping = TextWrapping.Wrap, IsTextSelectionEnabled = true };
    private readonly LayoutPreview _layout;
    private readonly VideoPreview _video;
    private readonly ImageZoomPreview _imageZoom;
    private readonly ThumbnailGalleryPreview _thumbnails;
    private readonly ActorBrowserPreview _actors;
    private readonly ExploreGallery _explore;
    private readonly GroupedThumbnailGalleryPreview _audioGroups;
    private readonly MediaRemountPreview _remount;
    private readonly WaveformPreview _waveform;
    private readonly PaneWidthPreview _panes;
    private AppBarButton? _toolbarRefresh;
    private int _toolbarClicks;
    private readonly Button _titleAction = new();
    private readonly Button _optionalTitleAction = new() { Visibility = Visibility.Collapsed };
    private readonly ImagePreviewControl _image = new() { MinHeight = 280, FilteringEnabled = false };
    private readonly TextBlock _sourceName = new();
    private readonly CheckBox _capabilities = new() { IsChecked = true };
    private readonly SettingsView _settings;
    private readonly ApplicationThumbnailCache _thumbnailCache = new("ControlGallery");
    private readonly ScrollViewer _media;
    private SyntheticPlaybackSession _source = new();
    private GeneratedWaveSource _nativeSource = new();
    private int _sourceNumber = 1;
    private int _nativeSourceNumber = 1;
    private int _titleActionCount;
    private Task? _disposeTask;

    /// <summary>Builds a retained gallery workspace without application-owned replicas of shared controls.</summary>
    public GalleryWindow()
    {
        _localization = new LocalizationController(_language);
        _activityProbe = new PresentationActivityProbe(_localization);
        _shell.BindLocalization(_localization);
        Content = _shell;
        _chrome = new WindowChrome(this, _shell);
        AppWindow.Resize(new SizeInt32(1100, 850));
        _localization.Bind(_shell, ApplicationShell.TitleProperty, "Gallery.Title");
        Title = _shell.Title;
        _localization.Bind(_shell.StatusElement, TextBlock.TextProperty, "Gallery.Status");
        BuildTitleActions();
        _media = BuildMedia();
        var workspace = new Grid();
        workspace.Children.Add(_media);
        _toolbarPage = BuildSourceToolbar();
        _toolbarPage.Visibility = Visibility.Collapsed;
        workspace.Children.Add(_toolbarPage);
        _layout = new LayoutPreview(_localization);
        workspace.Children.Add(_layout.View);
        _video = new VideoPreview(_localization);
        workspace.Children.Add(_video.View);
        _imageZoom = new ImageZoomPreview(_localization);
        workspace.Children.Add(_imageZoom.View);
        _thumbnails = new ThumbnailGalleryPreview(_localization);
        workspace.Children.Add(_thumbnails.View);
        _actors = new ActorBrowserPreview(_localization);
        _explore = new ExploreGallery(_shell, _localization, _actors, this);
        _settings = _explore.CreateSettings(_thumbnailCache);
        workspace.Children.Add(_explore.View);
        _audioGroups = new GroupedThumbnailGalleryPreview(_localization);
        workspace.Children.Add(_audioGroups.View);
        _remount = new MediaRemountPreview(_localization);
        _remount.View.Visibility = Visibility.Collapsed;
        workspace.Children.Add(_remount.View);
        _waveform = new WaveformPreview(_localization);
        workspace.Children.Add(_waveform.View);
        _panes = new PaneWidthPreview(_localization);
        workspace.Children.Add(_panes.View);
        _settings.Visibility = Visibility.Collapsed;
        _shell.Workspace = workspace;
        var mediaItem = new NavigationViewItem { Tag = "media", Icon = new SymbolIcon(Symbol.Play) };
        _localization.Bind(mediaItem, ContentControl.ContentProperty, "Gallery.Media");
        AutomationProperties.SetAutomationId(mediaItem, "Gallery.Media");
        _shell.ExploreNavigationItem.MenuItems.Add(mediaItem);
        var remountItem = new NavigationViewItem { Tag = "remount", Content = "Media remount" };
        AutomationProperties.SetAutomationId(remountItem, "Gallery.Remount");
        _shell.ExploreNavigationItem.MenuItems.Add(remountItem);
        var waveformItem = new NavigationViewItem { Tag = "waveform", Icon = new SymbolIcon(Symbol.Audio) };
        _localization.Bind(waveformItem, ContentControl.ContentProperty, "Gallery.Waveform");
        AutomationProperties.SetAutomationId(waveformItem, "Gallery.Waveform");
        _shell.ExploreNavigationItem.MenuItems.Add(waveformItem);
        var toolbarItem = new NavigationViewItem { Tag = "toolbar", Icon = new SymbolIcon(Symbol.OpenFile) };
        _localization.Bind(toolbarItem, ContentControl.ContentProperty, "Gallery.Toolbar");
        AutomationProperties.SetAutomationId(toolbarItem, "Gallery.SourceToolbar");
        _shell.ExploreNavigationItem.MenuItems.Add(toolbarItem);
        var layoutItem = new NavigationViewItem { Tag = "layout", Icon = new SymbolIcon(Symbol.AllApps) };
        _localization.Bind(layoutItem, ContentControl.ContentProperty, "Gallery.Layout");
        AutomationProperties.SetAutomationId(layoutItem, "Gallery.Layout");
        _shell.ExploreNavigationItem.MenuItems.Add(layoutItem);
        var videoItem = new NavigationViewItem { Tag = "video", Icon = new SymbolIcon(Symbol.Video) };
        _localization.Bind(videoItem, ContentControl.ContentProperty, "Gallery.Video");
        AutomationProperties.SetAutomationId(videoItem, "Gallery.Video");
        _shell.ExploreNavigationItem.MenuItems.Add(videoItem);
        var imageZoomItem = new NavigationViewItem { Tag = "imageZoom", Icon = new SymbolIcon(Symbol.Pictures) };
        _localization.Bind(imageZoomItem, ContentControl.ContentProperty, "Gallery.ImageZoom");
        AutomationProperties.SetAutomationId(imageZoomItem, "Gallery.ImageZoom");
        _shell.ExploreNavigationItem.MenuItems.Add(imageZoomItem);
        var thumbnailsItem = new NavigationViewItem { Tag = "thumbnails", Icon = new SymbolIcon(Symbol.Pictures) };
        _localization.Bind(thumbnailsItem, ContentControl.ContentProperty, "Gallery.Thumbnails");
        AutomationProperties.SetAutomationId(thumbnailsItem, "Gallery.Thumbnails");
        _shell.ExploreNavigationItem.MenuItems.Add(thumbnailsItem);
        var actorsItem = new NavigationViewItem { Tag = "actors", Icon = new SymbolIcon(Symbol.People) };
        _localization.Bind(actorsItem, ContentControl.ContentProperty, "Data.Tab.Actors");
        AutomationProperties.SetAutomationId(actorsItem, "Gallery.Actors");
        _shell.ExploreNavigationItem.MenuItems.Add(actorsItem);
        var audioGroupsItem = new NavigationViewItem { Tag = "audioGroups", Icon = new SymbolIcon(Symbol.Audio) };
        _localization.Bind(audioGroupsItem, ContentControl.ContentProperty, "Gallery.AudioGroups");
        AutomationProperties.SetAutomationId(audioGroupsItem, "Gallery.AudioGroups");
        _shell.ExploreNavigationItem.MenuItems.Add(audioGroupsItem);
        var panesItem = new NavigationViewItem { Tag = "panes", Content = "Pane widths", Icon = new SymbolIcon(Symbol.AllApps) };
        AutomationProperties.SetAutomationId(panesItem, "Gallery.Panes");
        _shell.ExploreNavigationItem.MenuItems.Add(panesItem);
        _shell.Navigation.SelectionChanged += OnNavigationChanged;
        _shell.Navigation.SelectedItem = _explore.HasArtwork ? _explore.DataItem : mediaItem;
        _transport.SetLocalization(_localization);
        _transport.Session = _source;
        _nativePreview.SetLocalization(_localization);
        _nativePreview.SetPlayer(_nativeSource.Player);
        _image.SetLocalization(_localization);
        _image.SetSource(CreateImage());
        _shell.Loaded += OnLoaded;
        Closed += OnClosed;
    }

    /// <summary>Builds gallery explanations and fixtures around shared controls, with no copied transport or image implementation.</summary>
    private ScrollViewer BuildMedia()
    {
        var panel = new StackPanel { Spacing = 16, Padding = new Thickness(24), MaxWidth = 1000 };
        var explanation = new TextBlock { TextWrapping = TextWrapping.Wrap };
        _localization.Bind(explanation, TextBlock.TextProperty, "Gallery.Explanation");
        panel.Children.Add(explanation);
        var nativeTitle = new TextBlock { FontSize = 20 };
        _localization.Bind(nativeTitle, TextBlock.TextProperty, "Gallery.NativePlayback");
        panel.Children.Add(nativeTitle);
        AutomationProperties.SetAutomationId(_nativeSourceName, "Gallery.NativeSource");
        _localization.Bind(_nativeSourceName, TextBlock.TextProperty, "Gallery.NativeSource", _nativeSourceNumber);
        panel.Children.Add(_nativeSourceName);
        AutomationProperties.SetAutomationId(_nativePreview, "Gallery.NativePlayback");
        panel.Children.Add(_nativePreview);
        var replaceNative = new Button();
        _localization.Bind(replaceNative, ContentControl.ContentProperty, "Gallery.ReplaceNative");
        AutomationProperties.SetAutomationId(replaceNative, "Gallery.ReplaceNativeSource");
        replaceNative.Click += OnReplaceNativeSource;
        panel.Children.Add(replaceNative);
        var imageTitle = new TextBlock { FontSize = 20 };
        _localization.Bind(imageTitle, TextBlock.TextProperty, "Gallery.Image");
        panel.Children.Add(imageTitle);
        panel.Children.Add(_image);
        var fallback = new StackPanel { Spacing = 12 };
        AutomationProperties.SetAutomationId(_sourceName, "Gallery.Source");
        _localization.Bind(_sourceName, TextBlock.TextProperty, "Gallery.Source", _sourceNumber);
        fallback.Children.Add(_sourceName);
        fallback.Children.Add(_transport);
        _localization.Bind(_capabilities, ContentControl.ContentProperty, "Gallery.Capabilities");
        AutomationProperties.SetAutomationId(_capabilities, "Gallery.Capabilities");
        _capabilities.Click += OnCapabilities;
        fallback.Children.Add(_capabilities);
        var replace = new Button();
        _localization.Bind(replace, ContentControl.ContentProperty, "Gallery.Replace");
        AutomationProperties.SetAutomationId(replace, "Gallery.ReplaceSource");
        replace.Click += OnReplaceSource;
        fallback.Children.Add(replace);
        var external = new Expander { Content = fallback, HorizontalAlignment = HorizontalAlignment.Stretch };
        _localization.Bind(external, Expander.HeaderProperty, "Gallery.Playback");
        AutomationProperties.SetAutomationId(external, "Gallery.ExternalBackend");
        panel.Children.Add(external);
        var nativeChecks = new StackPanel { Spacing = 8 };
        var retemplate = new Button();
        _localization.Bind(retemplate, ContentControl.ContentProperty, "Gallery.RetemplateNative");
        AutomationProperties.SetAutomationId(retemplate, "Gallery.RetemplateNative");
        retemplate.Click += OnRetemplateNative;
        nativeChecks.Children.Add(retemplate);
        var narrow = new Button();
        _localization.Bind(narrow, ContentControl.ContentProperty, "Gallery.NarrowNative");
        AutomationProperties.SetAutomationId(narrow, "Gallery.NarrowNative");
        narrow.Click += OnNarrowNative;
        nativeChecks.Children.Add(narrow);
        var language = new Button();
        _localization.Bind(language, ContentControl.ContentProperty, "Gallery.InPaneLanguage");
        AutomationProperties.SetAutomationId(language, "Gallery.InPaneLanguage");
        language.Click += OnInPaneLanguage;
        nativeChecks.Children.Add(language);
        var late = new Button();
        _localization.Bind(late, ContentControl.ContentProperty, "Gallery.LateNativePlay");
        AutomationProperties.SetAutomationId(late, "Gallery.LateNativePlay");
        late.Click += OnLateNativePlay;
        nativeChecks.Children.Add(late);
        var detach = new Button();
        _localization.Bind(detach, ContentControl.ContentProperty, "Gallery.DetachNative");
        AutomationProperties.SetAutomationId(detach, "Gallery.DetachNative");
        detach.Click += OnDetachNative;
        nativeChecks.Children.Add(detach);
        var attach = new Button();
        _localization.Bind(attach, ContentControl.ContentProperty, "Gallery.AttachNative");
        AutomationProperties.SetAutomationId(attach, "Gallery.AttachNative");
        attach.Click += OnAttachNative;
        nativeChecks.Children.Add(attach);
        nativeChecks.Children.Add(_activityProbe.Root);
        var nativeFixture = new Expander { Content = nativeChecks, HorizontalAlignment = HorizontalAlignment.Stretch };
        _localization.Bind(nativeFixture, Expander.HeaderProperty, "Gallery.NativeFixture");
        AutomationProperties.SetAutomationId(nativeFixture, "Gallery.NativeFixture");
        panel.Children.Add(nativeFixture);
        return new ScrollViewer { Content = panel, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };
    }

    /// <summary>Mounts the real shared source toolbar with synthetic data and observable command callbacks.</summary>
    /// <returns>A scrollable retained destination that leaves the actual-media demonstration unchanged.</returns>
    private ScrollViewer BuildSourceToolbar()
    {
        var panel = new StackPanel { Spacing = 12, Padding = new Thickness(24) };
        _sourceToolbar.SetLocalization(_localization, "Gallery.Toolbar.Empty");
        _sourceToolbar.SourcePath = @"C:\Synthetic source\Long directory name for native overflow acceptance\Retained source bytes are never opened\Example archive.zip";
        _sourceToolbar.AddCommand("Gallery.Toolbar.Folder", "Gallery.Toolbar.Folder", new SymbolIcon(Symbol.OpenFile), OnToolbarCommand);
        _sourceToolbar.AddCommand("Gallery.Toolbar.File", "Gallery.Toolbar.File", new SymbolIcon(Symbol.Library), OnToolbarCommand);
        _toolbarRefresh = _sourceToolbar.AddCommand("Gallery.Toolbar.Refresh", "Gallery.Toolbar.Refresh", new SymbolIcon(Symbol.Refresh), OnToolbarCommand);
        _toolbarRefresh.IsEnabled = false;
        _sourceToolbar.AddCommand("Gallery.Toolbar.Tools", "Gallery.Toolbar.Tools", new SymbolIcon(Symbol.Setting), OnToolbarCommand);
        _sourceToolbar.ContextContent = _toolbarCount;
        _localization.Bind(_toolbarCount, TextBlock.TextProperty, "Gallery.Toolbar.Count", _toolbarClicks);
        AutomationProperties.SetAutomationId(_toolbarCount, "Gallery.Toolbar.Count");
        panel.Children.Add(_sourceToolbar);
        var width = new Button();
        _localization.Bind(width, ContentControl.ContentProperty, "Gallery.Toolbar.Width");
        AutomationProperties.SetAutomationId(width, "Gallery.Toolbar.Width");
        width.Click += OnToolbarWidth;
        panel.Children.Add(width);
        panel.Children.Add(BuildEditableWorkflowPath());
        var scroll = new ScrollViewer
        {
            Content = panel, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            HorizontalScrollMode = ScrollMode.Disabled, VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            IsTabStop = false
        };
        AutomationProperties.SetAutomationId(scroll, "Gallery.Toolbar.Page");
        _localization.Bind(scroll, AutomationProperties.NameProperty, "Gallery.Toolbar");
        return scroll;
    }

    /// <summary>Composes the real shared selector with retained host-owned editing and explicit commit controls.</summary>
    /// <returns>One initially collapsed native example; all paths are synthetic text and are never opened.</returns>
    private Expander BuildEditableWorkflowPath()
    {
        var applyCaption = new TextBlock { MinWidth = 0, TextWrapping = TextWrapping.Wrap };
        _workflowPathApply.Content = applyCaption;
        _localization.Bind(applyCaption, TextBlock.TextProperty, "Gallery.Path.Apply");
        _localization.Bind(_workflowPathApply, AutomationProperties.NameProperty, "Gallery.Path.Apply");
        AutomationProperties.SetAutomationId(_workflowPathApply, "Gallery.Path.Apply");
        _localization.Bind(_workflowPathEditor, TextBox.HeaderProperty, "Gallery.Path.Label");
        _localization.Bind(_workflowPathEditor, AutomationProperties.NameProperty, "Gallery.Path.Label");
        AutomationProperties.SetAutomationId(_workflowPathEditor, "Gallery.Path.Editor");
        _workflowPath.EditorContent = _workflowPathEditor;
        _workflowPath.WorkflowActionContent = _workflowPathApply;
        _workflowPath.ShowLabel = false; // The retained TextBox supplies its own visible and accessible label.
        _workflowPath.StatusAutomationId = "Gallery.PathReadOnlyStatus";
        _workflowPath.BrowseAutomationId = "Gallery.PathPickSample";
        _workflowPath.ResetAutomationId = "Gallery.PathRestoreDefault";
        _workflowPath.CanBrowse = true;
        _workflowPath.CanReset = true;
        _workflowPath.Initialize(_localization, "Gallery.Path.Selector", "Gallery.Path.Label",
            "Gallery.Path.Browse", "Gallery.Path.Default", "Gallery.Path.Description");
        _workflowPath.BrowseRequested += OnWorkflowPathChoose;
        _workflowPath.ResetRequested += OnWorkflowPathDefault;
        _workflowPathApply.Click += OnWorkflowPathApply;
        AutomationProperties.SetAutomationId(_workflowPathApplied, "Gallery.Path.Applied");
        SetAppliedWorkflowPath(DefaultWorkflowPath);

        var content = new StackPanel { MinWidth = 0, Spacing = 8 };
        content.Children.Add(_workflowPath);
        content.Children.Add(_workflowPathApplied);
        var title = new TextBlock { MinWidth = 0, TextWrapping = TextWrapping.Wrap };
        _localization.Bind(title, TextBlock.TextProperty, "Gallery.Path.Title");
        var example = new Expander
        {
            Header = title, Content = content, IsExpanded = false,
            HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Stretch
        };
        AutomationProperties.SetAutomationId(example, "Gallery.Path.Example");
        _localization.Bind(example, AutomationProperties.NameProperty, "Gallery.Path.Title");
        return example;
    }

    /// <summary>Changes only the draft editor, demonstrating a browse result without applying or opening any path.</summary>
    /// <param name="sender">The retained shared selector.</param><param name="args">The native Browse notification.</param>
    private void OnWorkflowPathChoose(object sender, RoutedEventArgs args) => _workflowPathEditor.Text = ChosenWorkflowPath;

    /// <summary>Commits exactly the current draft text without trimming, path normalization or source access.</summary>
    /// <param name="sender">The host-owned Apply button.</param><param name="args">The native click notification.</param>
    private void OnWorkflowPathApply(object sender, RoutedEventArgs args) => SetAppliedWorkflowPath(_workflowPathEditor.Text);

    /// <summary>Explicitly restores both draft and committed sample defaults without changing any real workflow.</summary>
    /// <param name="sender">The retained shared selector.</param><param name="args">The native Reset notification.</param>
    private void OnWorkflowPathDefault(object sender, RoutedEventArgs args)
    {
        _workflowPathEditor.Text = DefaultWorkflowPath;
        SetAppliedWorkflowPath(DefaultWorkflowPath);
    }

    /// <summary>Captures applied text for live display localization while leaving the raw draft and native controls intact.</summary>
    /// <param name="path">The exact synthetic applied value, independently retained by the window's display bindings.</param>
    private void SetAppliedWorkflowPath(string path)
    {
        _localization.Bind(_workflowPathApplied, TextBlock.TextProperty, "Gallery.Path.Applied", path);
        _localization.Bind(_workflowPathApplied, AutomationProperties.NameProperty, "Gallery.Path.Applied", path);
        _localization.Bind(_workflowPathApplied, ToolTipService.ToolTipProperty, "Gallery.Path.Applied", path);
    }

    /// <summary>Records a synthetic source-command invocation while preserving the toolbar's raw source path.</summary>
    /// <param name="sender">The same native button in the primary strip or overflow menu.</param>
    /// <param name="args">The native click notification.</param>
    private void OnToolbarCommand(object sender, RoutedEventArgs args)
    {
        _toolbarClicks++;
        if (_toolbarRefresh is not null) _toolbarRefresh.IsEnabled = true;
        _localization.Bind(_toolbarCount, TextBlock.TextProperty, "Gallery.Toolbar.Count", _toolbarClicks);
    }

    /// <summary>Changes only the gallery fixture width so stock command overflow and restoration can be exercised.</summary>
    /// <param name="sender">The gallery's native fixture-width button.</param>
    /// <param name="args">The native click notification.</param>
    private void OnToolbarWidth(object sender, RoutedEventArgs args)
        => _sourceToolbar.Width = _sourceToolbar.Width == 360 ? 720 : 360;

    /// <summary>Demonstrates native titlebar hit regions with one retained action and a dynamically shown sibling.</summary>
    private void BuildTitleActions()
    {
        _shell.IconSource = new FontIconSource { Glyph = "\uE8A5" };
        var actions = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        _localization.Bind(_titleAction, ContentControl.ContentProperty, "Gallery.TitleAction", _titleActionCount);
        AutomationProperties.SetAutomationId(_titleAction, "Gallery.TitleAction");
        _titleAction.Click += OnTitleAction;
        actions.Children.Add(_titleAction);
        var toggle = new Button();
        _localization.Bind(toggle, ContentControl.ContentProperty, "Gallery.ToggleTitleAction");
        AutomationProperties.SetAutomationId(toggle, "Gallery.ToggleTitleAction");
        toggle.Click += OnToggleTitleAction;
        actions.Children.Add(toggle);
        _localization.Bind(_optionalTitleAction, ContentControl.ContentProperty, "Gallery.OptionalTitleAction");
        AutomationProperties.SetAutomationId(_optionalTitleAction, "Gallery.OptionalTitleAction");
        _optionalTitleAction.Click += OnTitleAction;
        actions.Children.Add(_optionalTitleAction);
        _shell.TitleActions = actions;
        var help = new Button
        {
            Content = new FontIcon { Glyph = "\uE897", FontSize = 14 }
        };
        AutomationProperties.SetAutomationId(help, "Gallery.TrailingTitleAction");
        _localization.Bind(help, AutomationProperties.NameProperty, "Gallery.TrailingTitleAction");
        _localization.Bind(help, ToolTipService.ToolTipProperty, "Gallery.TrailingTitleAction");
        help.Click += (sender, args) =>
        {
            if (!TryShowShortcuts()) OnTitleAction(sender, args);
        };
        var shortcut = new Microsoft.UI.Xaml.Input.KeyboardAccelerator { Key = Windows.System.VirtualKey.F1 };
        shortcut.Invoked += (_, args) => args.Handled = TryShowShortcuts();
        _shell.KeyboardAccelerators.Add(shortcut);
        _chrome.SetCaptionShortcut(help);
    }

    private DialogFrame? _shortcutReference;

    private bool TryShowShortcuts()
    {
        if (_shortcutReference is not null) return true;
        if (_explore.CreateShortcutReference() is not { } dialog) return false;
        _shortcutReference = dialog;
        ShowShortcutsAsync(dialog);
        return true;
    }

    private async void ShowShortcutsAsync(DialogFrame dialog)
    {
        try { await dialog.ShowAsync(Content.XamlRoot); }
        catch (System.Runtime.InteropServices.COMException ex) when (ex.HResult == unchecked((int)0x8000000E))
        {
            // WinUI permits only one ContentDialog on this thread at a time.
        }
        finally { _shortcutReference = null; }
    }

    /// <summary>Records a titlebar action without invoking window dragging or caption commands.</summary>
    private void OnTitleAction(object sender, RoutedEventArgs args)
    {
        _titleActionCount++;
        _localization.Bind(_titleAction, ContentControl.ContentProperty, "Gallery.TitleAction", _titleActionCount);
    }

    /// <summary>Changes titlebar content width so the native titlebar must refresh its interaction regions.</summary>
    private void OnToggleTitleAction(object sender, RoutedEventArgs args) =>
        _optionalTitleAction.Visibility = _optionalTitleAction.Visibility == Visibility.Visible ? Visibility.Collapsed : Visibility.Visible;

    /// <summary>Replaces the actual native WAVE source after detaching its borrowed view.</summary>
    private void OnReplaceNativeSource(object sender, RoutedEventArgs args)
    {
        var next = new GeneratedWaveSource();
        _nativePreview.SetPlayer(null);
        _nativeSource.Dispose();
        _nativeSource = next;
        _nativePreview.SetPlayer(next.Player);
        _nativeSourceNumber++;
        _localization.Bind(_nativeSourceName, TextBlock.TextProperty, "Gallery.NativeSource", _nativeSourceNumber);
    }

    /// <summary>Reapplies the same SDK template to verify the narrow cast exclusion survives native template replacement.</summary>
    private void OnRetemplateNative(object sender, RoutedEventArgs args)
    {
        var controls = _nativePreview.TransportControls;
        var template = controls.Template;
        controls.Template = null;
        controls.ApplyTemplate();
        controls.Template = template;
        controls.ApplyTemplate();
    }

    /// <summary>Exercises the SDK's 296-pixel control minimum plus its two 12-pixel margins without changing media.</summary>
    private void OnNarrowNative(object sender, RoutedEventArgs args) =>
        _nativePreview.Width = double.IsNaN(_nativePreview.Width) ? 320 : double.NaN;

    /// <summary>Changes only the current pane's display language so localization can be checked independently of departure.</summary>
    private void OnInPaneLanguage(object sender, RoutedEventArgs args) =>
        _language.SetLanguage(_language.IsPseudoLocalized ? "en-US" : "qps-ploc");

    /// <summary>Pauses the owned source before detaching it to exercise disabled stock commands during source preparation.</summary>
    private void OnDetachNative(object sender, RoutedEventArgs args)
    {
        _nativeSource.Player.Pause();
        _nativePreview.SetPlayer(null);
    }

    /// <summary>Reattaches the same paused source so readiness can be verified without replacing its player, volume or clock.</summary>
    private void OnAttachNative(object sender, RoutedEventArgs args) =>
        _nativePreview.SetPlayer(_nativeSource.Player);

    /// <summary>Simulates a late backend start so the shared native hidden-pane guard can be exercised.</summary>
    private async void OnLateNativePlay(object sender, RoutedEventArgs args)
    {
        var source = _nativeSource;
        await Task.Delay(700);
        if (_disposeTask is null && ReferenceEquals(source, _nativeSource))
        {
            source.Player.Play();
        }
    }

    /// <summary>Creates a small deterministic RGBA fixture with transparency using the shared bitmap upload helper.</summary>
    private static Microsoft.UI.Xaml.Media.Imaging.WriteableBitmap CreateImage()
    {
        const int dimension = 96;
        var pixels = new byte[dimension * dimension * 4];
        for (var y = 0; y < dimension; y++)
        for (var x = 0; x < dimension; x++)
        {
            var offset = (y * dimension + x) * 4;
            pixels[offset] = (byte)(x * 255 / (dimension - 1));
            pixels[offset + 1] = (byte)(y * 255 / (dimension - 1));
            pixels[offset + 2] = 180;
            pixels[offset + 3] = (byte)((x / 12 + y / 12) % 2 == 0 ? 255 : 96);
        }
        return BitmapHelper.CreateFromRgba(dimension, dimension, pixels);
    }

    /// <summary>Loads the gallery's own theme/language preferences without touching another application's settings.</summary>
    private async void OnLoaded(object sender, RoutedEventArgs args)
    {
        _shell.Loaded -= OnLoaded;
        await _settings.InitializeAsync();
    }

    /// <summary>Switches visibility only; the same image and playback instances survive Settings navigation.</summary>
    private void OnNavigationChanged(NavigationView sender, NavigationViewSelectionChangedEventArgs args)
    {
        var settings = ReferenceEquals(args.SelectedItem, _shell.SettingsNavigationItem);
        _settings.Visibility = settings ? Visibility.Visible : Visibility.Collapsed;
        // The cache section measures again each time Settings becomes the visible destination.
        if (settings) _ = _settings.RefreshAsync();
        var toolbar = args.SelectedItem is NavigationViewItem { Tag: "toolbar" };
        _toolbarPage.Visibility = toolbar ? Visibility.Visible : Visibility.Collapsed;
        var layout = args.SelectedItem is NavigationViewItem { Tag: "layout" };
        _layout.View.Visibility = layout ? Visibility.Visible : Visibility.Collapsed;
        var video = args.SelectedItem is NavigationViewItem { Tag: "video" };
        _video.View.Visibility = video ? Visibility.Visible : Visibility.Collapsed;
        var imageZoom = args.SelectedItem is NavigationViewItem { Tag: "imageZoom" };
        _imageZoom.View.Visibility = imageZoom ? Visibility.Visible : Visibility.Collapsed;
        var thumbnails = args.SelectedItem is NavigationViewItem { Tag: "thumbnails" };
        _thumbnails.View.Visibility = thumbnails ? Visibility.Visible : Visibility.Collapsed;
        var exploring = _explore.Navigate(args.SelectedItem);
        var audioGroups = args.SelectedItem is NavigationViewItem { Tag: "audioGroups" };
        _audioGroups.View.Visibility = audioGroups ? Visibility.Visible : Visibility.Collapsed;
        var remount = args.SelectedItem is NavigationViewItem { Tag: "remount" };
        _remount.View.Visibility = remount ? Visibility.Visible : Visibility.Collapsed;
        var waveform = args.SelectedItem is NavigationViewItem { Tag: "waveform" };
        _waveform.View.Visibility = waveform ? Visibility.Visible : Visibility.Collapsed;
        var panes = args.SelectedItem is NavigationViewItem { Tag: "panes" };
        _panes.View.Visibility = panes ? Visibility.Visible : Visibility.Collapsed;
        _media.Visibility = toolbar || layout || video || imageZoom || thumbnails || exploring || audioGroups || remount || waveform || panes
            ? Visibility.Collapsed : Visibility.Visible;
    }

    /// <summary>Exercises capability-based command visibility against the current retained synthetic source.</summary>
    private void OnCapabilities(object sender, RoutedEventArgs args) => _source.SetOptionalCapabilities(_capabilities.IsChecked == true);

    /// <summary>Demonstrates explicit source replacement and ownership without recreating the transport control.</summary>
    private void OnReplaceSource(object sender, RoutedEventArgs args)
    {
        var previous = _source;
        _source = new SyntheticPlaybackSession();
        _source.SetOptionalCapabilities(_capabilities.IsChecked == true);
        _transport.Session = _source;
        previous.Dispose();
        _sourceNumber++;
        _localization.Bind(_sourceName, TextBlock.TextProperty, "Gallery.Source", _sourceNumber);
    }

    /// <summary>Drains settings and releases gallery-owned source observations after the window closes.</summary>
    private async void OnClosed(object sender, WindowEventArgs args)
        => await DisposeAsync();

    /// <summary>Drains browser preferences and settings before releasing the window-owned display controller.</summary>
    public ValueTask DisposeAsync() => new(_disposeTask ??= DisposeCoreAsync());

    /// <summary>Releases synthetic playback and shared native observers exactly once.</summary>
    private async Task DisposeCoreAsync()
    {
        _shortcutReference?.Close();
        _chrome.Dispose();
        _workflowPath.BrowseRequested -= OnWorkflowPathChoose;
        _workflowPath.ResetRequested -= OnWorkflowPathDefault;
        _workflowPathApply.Click -= OnWorkflowPathApply;
        _activityProbe.Dispose();
        _shell.Loaded -= OnLoaded;
        _shell.Navigation.SelectionChanged -= OnNavigationChanged;
        _transport.Session = null;
        _source.Dispose();
        _transport.Dispose();
        _nativePreview.SetPlayer(null);
        _nativeSource.Dispose();
        _nativePreview.Dispose();
        _video.Dispose();
        await _thumbnails.DisposeAsync();
        await _explore.DisposeAsync();
        await _actors.DisposeAsync();
        await _audioGroups.DisposeAsync();
        _remount.Dispose();
        await _waveform.DisposeAsync();
        await _settings.DisposeAsync();
        _localization.Dispose();
    }
}
