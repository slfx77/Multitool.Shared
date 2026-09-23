// SPDX-License-Identifier: 0BSD
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.WinUI.Localization;

namespace Slfx77.Multitool.WinUI.Layout;

/// <summary>Composes retained browser, preview and inspector content with shared native cards, splitters and side-panel lifetime.</summary>
/// <remarks>Adapted from the owned AWE layouts at 42a6bc2. Applications retain their content, sources and jobs;
/// this control owns only layout. Widths and collapse states last for this instance and are never persisted.</remarks>
public sealed partial class BrowserWorkspace : UserControl, IDisposable
{
    private PanelWidthClamp? _clamp;
    private LocalizationController? _localization;
    private string? _browserTitleKey;
    private string? _inspectorTitleKey;
    private string? _automationPrefix;
    private string? _browserSplitterAutomationId;
    private bool _disposed;
    private GridLength _initialBrowserWidth;
    private double _browserMinimumWidth;
    private double _previewMinimumWidth;
    private GridLength _initialInspectorWidth;
    private bool _hasInspector = true;
    private double _inspectorMinimumWidth;

    /// <summary>The optional retained browser header replacing its localized title.</summary>
    public static readonly DependencyProperty BrowserHeaderProperty = DependencyProperty.Register(
        nameof(BrowserHeader), typeof(object), typeof(BrowserWorkspace), new PropertyMetadata(null));

    /// <summary>The retained browser content, hidden in place when its side panel is collapsed.</summary>
    public static readonly DependencyProperty BrowserContentProperty = DependencyProperty.Register(
        nameof(BrowserContent), typeof(object), typeof(BrowserWorkspace), new PropertyMetadata(null));

    /// <summary>The retained central preview, unaffected by side-panel collapse.</summary>
    public static readonly DependencyProperty PreviewContentProperty = DependencyProperty.Register(
        nameof(PreviewContent), typeof(object), typeof(BrowserWorkspace), new PropertyMetadata(null));

    /// <summary>The optional retained inspector header, such as a details/export selector.</summary>
    public static readonly DependencyProperty InspectorHeaderProperty = DependencyProperty.Register(
        nameof(InspectorHeader), typeof(object), typeof(BrowserWorkspace), new PropertyMetadata(null));

    /// <summary>The retained inspector content, hidden in place when its side panel is collapsed.</summary>
    public static readonly DependencyProperty InspectorContentProperty = DependencyProperty.Register(
        nameof(InspectorContent), typeof(object), typeof(BrowserWorkspace), new PropertyMetadata(null));

    /// <summary>Creates the native layout without binding a window, source or localization owner.</summary>
    public BrowserWorkspace()
    {
        InitializeComponent();
        _initialBrowserWidth = LeftColumn.Width;
        _browserMinimumWidth = LeftColumn.MinWidth;
        _previewMinimumWidth = CenterColumn.MinWidth;
        _initialInspectorWidth = RightColumn.Width;
        _inspectorMinimumWidth = RightColumn.MinWidth;
    }

    /// <summary>Exposes the caller's workspace identity while retaining the child controls' native peers.</summary>
    /// <returns>A standard native group peer.</returns>
    protected override AutomationPeer OnCreateAutomationPeer() => new BrowserWorkspaceAutomationPeer(this);

    /// <summary>The optional browser header; null leaves its localized title visible.</summary>
    public object? BrowserHeader { get => GetValue(BrowserHeaderProperty); set => SetValue(BrowserHeaderProperty, value); }

    /// <summary>The application's native browser, including its existing filters and selection owner.</summary>
    public object? BrowserContent { get => GetValue(BrowserContentProperty); set => SetValue(BrowserContentProperty, value); }

    /// <summary>The application's central native preview, presented inside the shared rounded card.</summary>
    public object? PreviewContent { get => GetValue(PreviewContentProperty); set => SetValue(PreviewContentProperty, value); }

    /// <summary>The optional inspector header; null leaves its localized title visible.</summary>
    public object? InspectorHeader { get => GetValue(InspectorHeaderProperty); set => SetValue(InspectorHeaderProperty, value); }

    /// <summary>The application's native inspector and contextual workflow controls.</summary>
    public object? InspectorContent { get => GetValue(InspectorContentProperty); set => SetValue(InspectorContentProperty, value); }

    /// <summary>The browser panel's existing collapse commands and notification, owned by this workspace.</summary>
    public CollapsiblePanel BrowserPanel => LeftPanel;

    /// <summary>The inspector panel owned by this workspace; collapse commands are initialized only when <see cref="HasInspector"/> is true.</summary>
    public CollapsiblePanel InspectorPanel => RightPanel;

    /// <summary>The initial native browser width, including proportional sizing; configure before <see cref="Initialize"/>.</summary>
    public GridLength InitialBrowserWidth
    {
        get => _initialBrowserWidth;
        set { ValidateInitialDimension(value.Value); LeftColumn.Width = value; _initialBrowserWidth = value; }
    }

    /// <summary>The initial minimum browser width; configure before <see cref="Initialize"/>.</summary>
    public double BrowserMinimumWidth
    {
        get => _browserMinimumWidth;
        set { ValidateInitialDimension(value); LeftColumn.MinWidth = value; _browserMinimumWidth = value; }
    }

    /// <summary>The reserved central preview minimum; configure before <see cref="Initialize"/>.</summary>
    public double PreviewMinimumWidth
    {
        get => _previewMinimumWidth;
        set { ValidateInitialDimension(value); CenterColumn.MinWidth = value; _previewMinimumWidth = value; }
    }

    /// <summary>The initial native inspector width; configure before <see cref="Initialize"/>.</summary>
    public GridLength InitialInspectorWidth
    {
        get => _initialInspectorWidth;
        set
        {
            ValidateInitialDimension(value.Value);
            _initialInspectorWidth = value;
            if (_hasInspector) RightColumn.Width = value;
        }
    }

    /// <summary>The initial minimum inspector width; configure before <see cref="Initialize"/>.</summary>
    public double InspectorMinimumWidth
    {
        get => _inspectorMinimumWidth;
        set
        {
            ValidateInitialDimension(value);
            _inspectorMinimumWidth = value;
            if (_hasInspector) RightColumn.MinWidth = value;
        }
    }

    /// <summary>An existing application's browser-splitter identity, or null to use the workspace prefix.</summary>
    /// <remarks>Configure before initialization when adopting the control must preserve an existing automation identifier.</remarks>
    public string? BrowserSplitterAutomationId
    {
        get => _browserSplitterAutomationId;
        set
        {
            EnsureLayoutConfigurable();
            if (value is not null) ArgumentException.ThrowIfNullOrWhiteSpace(value);
            _browserSplitterAutomationId = value;
        }
    }

    /// <summary>Whether this workflow includes an inspector beside the preview; configure before initialization.</summary>
    /// <remarks>A missing inspector reserves no strip, splitter, width or localized heading. The browser and
    /// preview retain their original native sizing. This describes the workflow's composition, not user collapse.</remarks>
    public bool HasInspector
    {
        get => _hasInspector;
        set
        {
            EnsureLayoutConfigurable();
            _hasInspector = value;
            RightPanel.Visibility = value ? Visibility.Visible : Visibility.Collapsed;
            RightSplitter.Visibility = value ? Visibility.Visible : Visibility.Collapsed;
            RightGapColumn.Width = new GridLength(value ? 8 : 0);
            RightColumn.MinWidth = value ? _inspectorMinimumWidth : 0;
            RightColumn.Width = value ? _initialInspectorWidth : new GridLength(0);
        }
    }

    /// <summary>Connects one retained window's layout services without creating a source, navigation or playback owner.</summary>
    /// <param name="localization">The window-owned live language controller, borrowed until this control is disposed.</param>
    /// <param name="browserTitleKey">The application's existing browser title resource key.</param>
    /// <param name="inspectorTitleKey">The application's existing inspector title resource key, or null when the workflow has no inspector.</param>
    /// <param name="automationPrefix">Stable prefix for BrowserPanel, InspectorPanel and their adjacent splitter identities.</param>
    /// <exception cref="ArgumentNullException">The localization owner is null.</exception>
    /// <exception cref="ArgumentException">A title key or automation prefix is blank.</exception>
    /// <exception cref="InvalidOperationException">Initialization tries to replace the bound owner or identities.</exception>
    /// <exception cref="ObjectDisposedException">The workspace has been retired.</exception>
    /// <remarks>Repeating the same initialization does nothing, retaining widths, focus, collapse state and content.
    /// Applications dispose their content separately; hiding a preview remains its existing presentation activity policy.</remarks>
    public void Initialize(LocalizationController localization, string browserTitleKey,
        string? inspectorTitleKey, string automationPrefix)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentNullException.ThrowIfNull(localization);
        ArgumentException.ThrowIfNullOrWhiteSpace(browserTitleKey);
        if (_hasInspector) ArgumentException.ThrowIfNullOrWhiteSpace(inspectorTitleKey);
        ArgumentException.ThrowIfNullOrWhiteSpace(automationPrefix);
        if (_localization is not null)
        {
            if (ReferenceEquals(_localization, localization) && _browserTitleKey == browserTitleKey &&
                _inspectorTitleKey == inspectorTitleKey && _automationPrefix == automationPrefix) return;
            throw new InvalidOperationException("The browser workspace is already bound to a window and its identities.");
        }
        Slfx77.Multitool.WinUI.Localization.Localization.SetContext(this, localization);
        AutomationProperties.SetAutomationId(this, automationPrefix + ".Workspace");
        AutomationProperties.SetAutomationId(LeftSplitter, _browserSplitterAutomationId ?? automationPrefix + ".BrowserSplitter");
        AutomationProperties.SetAutomationId(RightSplitter, automationPrefix + ".InspectorSplitter");
        try
        {
            LeftPanel.Initialize(LeftColumn, LeftSplitter, localization, browserTitleKey, automationPrefix + ".BrowserPanel");
            if (_hasInspector)
                RightPanel.Initialize(RightColumn, RightSplitter, localization, inspectorTitleKey!,
                    automationPrefix + ".InspectorPanel", collapseToRight: true);
            _clamp = _hasInspector
                ? new PanelWidthClamp(ColumnsGrid, LeftColumn, CenterColumn, RightColumn)
                : new PanelWidthClamp(ColumnsGrid, LeftColumn, CenterColumn);
            _localization = localization;
            _browserTitleKey = browserTitleKey;
            _inspectorTitleKey = inspectorTitleKey;
            _automationPrefix = automationPrefix;
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    /// <summary>Detaches the shared layout owners without clearing or disposing application content or localization.</summary>
    /// <remarks>Retirement is idempotent and must run on the control's owning UI thread.</remarks>
    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        try { _clamp?.Dispose(); }
        finally
        {
            try { LeftPanel.Dispose(); }
            finally
            {
                try { RightPanel.Dispose(); }
                finally { _localization = null; }
            }
        }
    }

    /// <summary>Validates native layout defaults without overwriting a user's initialized session state.</summary>
    /// <param name="value">The finite nonnegative dimension configured by the application template.</param>
    /// <exception cref="ArgumentOutOfRangeException">The dimension is negative or nonfinite.</exception>
    /// <exception cref="InvalidOperationException">The window has already initialized this layout.</exception>
    /// <exception cref="ObjectDisposedException">The workspace has retired.</exception>
    private void ValidateInitialDimension(double value)
    {
        EnsureLayoutConfigurable();
        if (!double.IsFinite(value) || value < 0) throw new ArgumentOutOfRangeException(nameof(value));
    }

    /// <summary>Prevents composition changes from replacing an initialized session's native layout state.</summary>
    /// <exception cref="ObjectDisposedException">The workspace has retired.</exception>
    /// <exception cref="InvalidOperationException">The window has already initialized this layout.</exception>
    private void EnsureLayoutConfigurable()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (_localization is not null) throw new InvalidOperationException("Configure layout defaults before initialization.");
    }
}
