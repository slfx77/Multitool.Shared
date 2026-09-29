// SPDX-License-Identifier: 0BSD

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.WinUI.Localization;

namespace Slfx77.Multitool.WinUI.Layout;

/// <summary>
///     Composes retained browser, preview and inspector content with shared native cards, splitters and side-panel
///     lifetime.
/// </summary>
/// <remarks>
///     Adapted from the owned AWE layouts at 42a6bc2. Applications retain their content, sources and jobs;
///     this control owns only layout. Widths and collapse states last for this instance and are never persisted.
/// </remarks>
public sealed partial class BrowserWorkspace : UserControl, IDisposable
{
    /// <summary>The optional retained browser header replacing its localized title.</summary>
    public static readonly DependencyProperty BrowserHeaderProperty = DependencyProperty.Register(
        nameof(BrowserHeader), typeof(object), typeof(BrowserWorkspace), new PropertyMetadata(null));

    /// <summary>The retained browser content, hidden in place when its side panel is collapsed.</summary>
    public static readonly DependencyProperty BrowserContentProperty = DependencyProperty.Register(
        nameof(BrowserContent), typeof(object), typeof(BrowserWorkspace), new PropertyMetadata(null));

    /// <summary>The optional retained middle-pane header, used when that pane is collapsible.</summary>
    public static readonly DependencyProperty PreviewHeaderProperty = DependencyProperty.Register(
        nameof(PreviewHeader), typeof(object), typeof(BrowserWorkspace), new PropertyMetadata(null));

    /// <summary>The retained central content, optionally presented in a collapsible panel.</summary>
    public static readonly DependencyProperty PreviewContentProperty = DependencyProperty.Register(
        nameof(PreviewContent), typeof(object), typeof(BrowserWorkspace), new PropertyMetadata(null));

    /// <summary>The optional retained inspector header, such as a details/export selector.</summary>
    public static readonly DependencyProperty InspectorHeaderProperty = DependencyProperty.Register(
        nameof(InspectorHeader), typeof(object), typeof(BrowserWorkspace), new PropertyMetadata(null));

    /// <summary>The retained inspector content, hidden in place when its side panel is collapsed.</summary>
    public static readonly DependencyProperty InspectorContentProperty = DependencyProperty.Register(
        nameof(InspectorContent), typeof(object), typeof(BrowserWorkspace), new PropertyMetadata(null));

    private GridLength? _alternateExpandedWidth;
    private string? _automationPrefix;
    private double _browserMinimumWidth;
    private string? _browserPanelAutomationId;
    private string? _browserSplitterAutomationId;
    private string? _browserTitleKey;
    private PanelWidthClamp? _clamp;
    private bool _disposed;
    private BrowserWorkspaceFillPanel _fillPanel;
    private bool _hasCollapsiblePreview;
    private bool _hasInspector = true;
    private GridLength _initialBrowserWidth;
    private GridLength _initialInspectorWidth;
    private GridLength _initialPreviewWidth;
    private double _inspectorMinimumWidth;
    private string? _inspectorPanelAutomationId;
    private string? _inspectorSplitterAutomationId;
    private string? _inspectorTitleKey;
    private LocalizationController? _localization;
    private double _previewMinimumWidth;
    private string? _previewPanelAutomationId;
    private string? _previewTitleKey;

    /// <summary>Creates the native layout without binding a window, source or localization owner.</summary>
    public BrowserWorkspace()
    {
        InitializeComponent();
        _initialBrowserWidth = LeftColumn.Width;
        _browserMinimumWidth = LeftColumn.MinWidth;
        _previewMinimumWidth = CenterColumn.MinWidth;
        _initialPreviewWidth = CenterColumn.Width;
        _initialInspectorWidth = RightColumn.Width;
        _inspectorMinimumWidth = RightColumn.MinWidth;
    }

    /// <summary>The optional browser header; null leaves its localized title visible.</summary>
    public object? BrowserHeader
    {
        get => GetValue(BrowserHeaderProperty);
        set => SetValue(BrowserHeaderProperty, value);
    }

    /// <summary>The application's native browser, including its existing filters and selection owner.</summary>
    public object? BrowserContent
    {
        get => GetValue(BrowserContentProperty);
        set => SetValue(BrowserContentProperty, value);
    }

    /// <summary>The optional middle-pane workflow header; null uses its localized title when collapsible.</summary>
    public object? PreviewHeader
    {
        get => GetValue(PreviewHeaderProperty);
        set => SetValue(PreviewHeaderProperty, value);
    }

    /// <summary>The application's central native preview or navigation content, presented in one retained native slot.</summary>
    public object? PreviewContent
    {
        get => GetValue(PreviewContentProperty);
        set => SetValue(PreviewContentProperty, value);
    }

    /// <summary>The optional inspector header; null leaves its localized title visible.</summary>
    public object? InspectorHeader
    {
        get => GetValue(InspectorHeaderProperty);
        set => SetValue(InspectorHeaderProperty, value);
    }

    /// <summary>The application's native inspector and contextual workflow controls.</summary>
    public object? InspectorContent
    {
        get => GetValue(InspectorContentProperty);
        set => SetValue(InspectorContentProperty, value);
    }

    /// <summary>The browser panel's existing collapse commands and notification, owned by this workspace.</summary>
    public CollapsiblePanel BrowserPanel => LeftPanel;

    /// <summary>The middle panel; collapse commands are initialized only when <see cref="HasCollapsiblePreview" /> is true.</summary>
    public CollapsiblePanel PreviewPanel => CenterPanel;

    /// <summary>
    ///     The inspector panel owned by this workspace; collapse commands are initialized only when
    ///     <see cref="HasInspector" /> is true.
    /// </summary>
    public CollapsiblePanel InspectorPanel => RightPanel;

    /// <summary>Whether the middle content has a retained header and native collapse strip; configure before initialization.</summary>
    public bool HasCollapsiblePreview
    {
        get => _hasCollapsiblePreview;
        set
        {
            EnsureLayoutConfigurable();
            _hasCollapsiblePreview = value;
        }
    }

    /// <summary>The pane normally receiving remaining width; its expanded neighbor borrows that role while it is collapsed.</summary>
    /// <remarks>
    ///     Configure before initialization. Inspector requires an implemented inspector. The browser remains
    ///     independently sized.
    /// </remarks>
    public BrowserWorkspaceFillPanel FillPanel
    {
        get => _fillPanel;
        set
        {
            EnsureLayoutConfigurable();
            if (!Enum.IsDefined(value)) throw new ArgumentOutOfRangeException(nameof(value));
            _fillPanel = value;
        }
    }

    /// <summary>The middle pane's initial native width; the primary fill pane is always proportional after initialization.</summary>
    public GridLength InitialPreviewWidth
    {
        get => _initialPreviewWidth;
        set
        {
            ValidateInitialDimension(value.Value);
            CenterColumn.Width = value;
            _initialPreviewWidth = value;
        }
    }

    /// <summary>Optional existing browser-panel identity preserved during shared-control adoption.</summary>
    public string? BrowserPanelAutomationId
    {
        get => _browserPanelAutomationId;
        set
        {
            ValidateOptionalIdentity(value);
            _browserPanelAutomationId = value;
        }
    }

    /// <summary>Optional existing middle-panel identity preserved during shared-control adoption.</summary>
    public string? PreviewPanelAutomationId
    {
        get => _previewPanelAutomationId;
        set
        {
            ValidateOptionalIdentity(value);
            _previewPanelAutomationId = value;
        }
    }

    /// <summary>Optional existing inspector-panel identity preserved during shared-control adoption.</summary>
    public string? InspectorPanelAutomationId
    {
        get => _inspectorPanelAutomationId;
        set
        {
            ValidateOptionalIdentity(value);
            _inspectorPanelAutomationId = value;
        }
    }

    /// <summary>Optional existing middle/inspector boundary identity preserved during shared-control adoption.</summary>
    public string? InspectorSplitterAutomationId
    {
        get => _inspectorSplitterAutomationId;
        set
        {
            ValidateOptionalIdentity(value);
            _inspectorSplitterAutomationId = value;
        }
    }

    /// <summary>The initial native browser width, including proportional sizing; configure before <see cref="Initialize" />.</summary>
    public GridLength InitialBrowserWidth
    {
        get => _initialBrowserWidth;
        set
        {
            ValidateInitialDimension(value.Value);
            LeftColumn.Width = value;
            _initialBrowserWidth = value;
        }
    }

    /// <summary>The initial minimum browser width; configure before <see cref="Initialize" />.</summary>
    public double BrowserMinimumWidth
    {
        get => _browserMinimumWidth;
        set
        {
            ValidateInitialDimension(value);
            LeftColumn.MinWidth = value;
            _browserMinimumWidth = value;
        }
    }

    /// <summary>The reserved central preview minimum; configure before <see cref="Initialize" />.</summary>
    public double PreviewMinimumWidth
    {
        get => _previewMinimumWidth;
        set
        {
            ValidateInitialDimension(value);
            CenterColumn.MinWidth = value;
            _previewMinimumWidth = value;
        }
    }

    /// <summary>The initial native inspector width; configure before <see cref="Initialize" />.</summary>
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

    /// <summary>The initial minimum inspector width; configure before <see cref="Initialize" />.</summary>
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
    /// <remarks>
    ///     A missing inspector reserves no strip, splitter, width or localized heading. The browser and
    ///     preview retain their original native sizing. This describes the workflow's composition, not user collapse.
    /// </remarks>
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

    /// <summary>Detaches the shared layout owners without clearing or disposing application content or localization.</summary>
    /// <remarks>Retirement is idempotent and must run on the control's owning UI thread.</remarks>
    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        CenterPanel.CollapsedChanged -= OnContentPanelCollapsedChanged;
        RightPanel.CollapsedChanged -= OnContentPanelCollapsedChanged;
        try
        {
            _clamp?.Dispose();
        }
        finally
        {
            try
            {
                LeftPanel.Dispose();
            }
            finally
            {
                try
                {
                    CenterPanel.Dispose();
                }
                finally
                {
                    try
                    {
                        RightPanel.Dispose();
                    }
                    finally
                    {
                        _localization = null;
                    }
                }
            }
        }
    }

    /// <summary>Exposes the caller's workspace identity while retaining the child controls' native peers.</summary>
    /// <returns>A standard native group peer.</returns>
    protected override AutomationPeer OnCreateAutomationPeer()
    {
        return new BrowserWorkspaceAutomationPeer(this);
    }

    /// <summary>Connects one retained window's layout services without creating a source, navigation or playback owner.</summary>
    /// <param name="localization">The window-owned live language controller, borrowed until this control is disposed.</param>
    /// <param name="browserTitleKey">The application's existing browser title resource key.</param>
    /// <param name="inspectorTitleKey">
    ///     The application's existing inspector title resource key, or null when the workflow has
    ///     no inspector.
    /// </param>
    /// <param name="automationPrefix">Stable prefix for panel and adjacent splitter identities without explicit overrides.</param>
    /// <param name="previewTitleKey">The middle-pane title resource, required only for a collapsible preview.</param>
    /// <exception cref="ArgumentNullException">The localization owner is null.</exception>
    /// <exception cref="ArgumentException">A title key or automation prefix is blank.</exception>
    /// <exception cref="InvalidOperationException">Initialization tries to replace the bound owner or identities.</exception>
    /// <exception cref="ObjectDisposedException">The workspace has been retired.</exception>
    /// <remarks>
    ///     Repeating the same initialization does nothing, retaining widths, focus, collapse state and content.
    ///     Applications dispose their content separately; hiding a preview remains its existing presentation activity policy.
    /// </remarks>
    public void Initialize(LocalizationController localization, string browserTitleKey,
        string? inspectorTitleKey, string automationPrefix, string? previewTitleKey = null)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentNullException.ThrowIfNull(localization);
        ArgumentException.ThrowIfNullOrWhiteSpace(browserTitleKey);
        if (_hasInspector) ArgumentException.ThrowIfNullOrWhiteSpace(inspectorTitleKey);
        if (_hasCollapsiblePreview) ArgumentException.ThrowIfNullOrWhiteSpace(previewTitleKey);
        if (_fillPanel == BrowserWorkspaceFillPanel.Inspector && !_hasInspector)
            throw new InvalidOperationException("The inspector cannot fill a workspace without an inspector.");
        ArgumentException.ThrowIfNullOrWhiteSpace(automationPrefix);
        if (_localization is not null)
        {
            if (ReferenceEquals(_localization, localization) && _browserTitleKey == browserTitleKey &&
                _inspectorTitleKey == inspectorTitleKey && _automationPrefix == automationPrefix &&
                _previewTitleKey == previewTitleKey) return;
            throw new InvalidOperationException(
                "The browser workspace is already bound to a window and its identities.");
        }

        Localization.Localization.SetContext(this, localization);
        AutomationProperties.SetAutomationId(this, automationPrefix + ".Workspace");
        AutomationProperties.SetAutomationId(LeftSplitter,
            _browserSplitterAutomationId ?? automationPrefix + ".BrowserSplitter");
        AutomationProperties.SetAutomationId(RightSplitter,
            _inspectorSplitterAutomationId ?? automationPrefix + ".InspectorSplitter");
        try
        {
            LeftPanel.Initialize(LeftColumn, LeftSplitter, localization, browserTitleKey,
                _browserPanelAutomationId ?? automationPrefix + ".BrowserPanel");
            if (_hasCollapsiblePreview)
            {
                // Move the one presenter once, before presentation; content bindings remain on the same instance.
                PreviewCard.Child = null;
                CenterPanel.PanelContent = PreviewPresenter;
                PreviewCard.Visibility = Visibility.Collapsed;
                CenterPanel.Visibility = Visibility.Visible;
                CenterPanel.Initialize(CenterColumn, null, localization, previewTitleKey!,
                    _previewPanelAutomationId ?? automationPrefix + ".PreviewPanel");
            }

            if (_hasInspector)
                RightPanel.Initialize(RightColumn, null, localization, inspectorTitleKey!,
                    _inspectorPanelAutomationId ?? automationPrefix + ".InspectorPanel", true);
            CenterPanel.CollapsedChanged += OnContentPanelCollapsedChanged;
            RightPanel.CollapsedChanged += OnContentPanelCollapsedChanged;
            UpdateFillLayout();
            _localization = localization;
            _browserTitleKey = browserTitleKey;
            _inspectorTitleKey = inspectorTitleKey;
            _previewTitleKey = previewTitleKey;
            _automationPrefix = automationPrefix;
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    /// <summary>Updates shared boundary visibility and width ownership after a retained content pane changes state.</summary>
    /// <param name="sender">The middle or inspector panel with its completed native transition.</param>
    /// <param name="args">The completed state notification.</param>
    private void OnContentPanelCollapsedChanged(object? sender, EventArgs args)
    {
        if (!_disposed) UpdateFillLayout();
    }

    /// <summary>Lends remaining width to the expanded neighbor and restores its prior width after the primary pane returns.</summary>
    /// <remarks>
    ///     Collapsed strip dimensions remain owned by their collapse controllers. A borrowed width survives
    ///     either collapse order and is restored only when its pane expands; content, focus and sources are never replaced.
    /// </remarks>
    private void UpdateFillLayout()
    {
        var previewCollapsed = _hasCollapsiblePreview && CenterPanel.IsCollapsed;
        var inspectorCollapsed = !_hasInspector || RightPanel.IsCollapsed;
        var inspectorFills = _fillPanel == BrowserWorkspaceFillPanel.Inspector;
        var primary = inspectorFills ? RightColumn : CenterColumn;
        var alternate = inspectorFills ? CenterColumn : RightColumn;
        var primaryCollapsed = inspectorFills ? inspectorCollapsed : previewCollapsed;
        var alternateCollapsed = inspectorFills ? previewCollapsed : inspectorCollapsed;

        if (!alternateCollapsed)
        {
            if (primaryCollapsed)
            {
                _alternateExpandedWidth ??= alternate.Width;
                alternate.Width = new GridLength(1, GridUnitType.Star);
            }
            else if (_alternateExpandedWidth is { } width)
            {
                alternate.Width = width;
                _alternateExpandedWidth = null;
            }
        }

        if (!primaryCollapsed && !primary.Width.IsStar)
            primary.Width = new GridLength(1, GridUnitType.Star);
        RightSplitter.Visibility = !previewCollapsed && !inspectorCollapsed
            ? Visibility.Visible
            : Visibility.Collapsed;

        var fill = primaryCollapsed && !alternateCollapsed ? alternate : primary;
        _clamp?.Dispose();
        // A collapsed middle pane keeps fixed strip bounds even without an inspector.
        // The two-column clamp otherwise promotes its middle column back to star sizing.
        _clamp = _hasInspector || previewCollapsed
            ? new PanelWidthClamp(ColumnsGrid, LeftColumn, fill,
                ReferenceEquals(fill, CenterColumn) ? RightColumn : CenterColumn)
            : new PanelWidthClamp(ColumnsGrid, LeftColumn, CenterColumn);
    }

    /// <summary>Validates an optional preexisting automation identity without changing an initialized workspace.</summary>
    /// <param name="value">A nonblank identifier, or null for the default prefix-derived identity.</param>
    private void ValidateOptionalIdentity(string? value)
    {
        EnsureLayoutConfigurable();
        if (value is not null) ArgumentException.ThrowIfNullOrWhiteSpace(value);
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
        if (_localization is not null)
            throw new InvalidOperationException("Configure layout defaults before initialization.");
    }
}
