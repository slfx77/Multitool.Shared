// SPDX-License-Identifier: 0BSD

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.WinUI.Localization;
using WinRT;

namespace Slfx77.Multitool.WinUI.Settings;

/// <summary>Presents workflow-owned path content with retained native browse and reset commands.</summary>
/// <remarks>
///     The host owns path state, pickers, settings, jobs and the existing window localization controller.
///     This control retains its native elements while language and path-state bindings change in place.
///     Optional editor and action content remains host-owned, including its native parenting, focus, accessibility,
///     localization, events and application lifetime. Supplying content never applies a path or starts a job.
/// </remarks>
[GeneratedWinRTExposedType]
public sealed partial class WorkflowPathSelector : UserControl
{
    /// <summary>Hosts an optional native editor instead of the built-in read-only path status.</summary>
    public static readonly DependencyProperty EditorContentProperty = DependencyProperty.Register(
        nameof(EditorContent), typeof(UIElement), typeof(WorkflowPathSelector),
        new PropertyMetadata(null, OnEditorContentChanged));

    /// <summary>Hosts optional native workflow actions between the existing Browse and Reset commands.</summary>
    public static readonly DependencyProperty WorkflowActionContentProperty = DependencyProperty.Register(
        nameof(WorkflowActionContent), typeof(UIElement), typeof(WorkflowPathSelector),
        new PropertyMetadata(null, OnWorkflowActionContentChanged));

    /// <summary>The native browse command, with inherited theme and keyboard behavior.</summary>
    private readonly Button _browse = new()
    {
        MinWidth = 0, HorizontalAlignment = HorizontalAlignment.Stretch,
        HorizontalContentAlignment = HorizontalAlignment.Stretch
    };

    /// <summary>The wrapping browse caption within the retained native button.</summary>
    private readonly TextBlock _browseCaption = new() { MinWidth = 0, TextWrapping = TextWrapping.Wrap };

    /// <summary>The optional retained workflow description.</summary>
    private readonly TextBlock _description = new()
    {
        MinWidth = 0, TextWrapping = TextWrapping.Wrap, Visibility = Visibility.Collapsed
    };

    /// <summary>The retained native slot whose actual editor owns keyboard focus and value changes.</summary>
    private readonly ContentControl _editor = new()
    {
        MinWidth = 0, HorizontalContentAlignment = HorizontalAlignment.Stretch,
        IsTabStop = false, Visibility = Visibility.Collapsed
    };

    /// <summary>The retained visible field label, which can be supplied by a parent expander instead.</summary>
    private readonly TextBlock _label = new() { MinWidth = 0, TextWrapping = TextWrapping.Wrap };

    /// <summary>The native reset command, enabled only by the application's path-state presentation.</summary>
    private readonly Button _reset = new()
    {
        MinWidth = 0, HorizontalAlignment = HorizontalAlignment.Stretch,
        HorizontalContentAlignment = HorizontalAlignment.Stretch, IsEnabled = false
    };

    /// <summary>The wrapping reset caption within the retained native button.</summary>
    private readonly TextBlock _resetCaption = new() { MinWidth = 0, TextWrapping = TextWrapping.Wrap };

    /// <summary>The application-bound path or localized path-state presentation.</summary>
    private readonly TextBlock _status = new()
    {
        MinWidth = 0, TextWrapping = TextWrapping.Wrap, IsTextSelectionEnabled = true
    };

    /// <summary>The retained native slot for host-owned Apply or other workflow-specific commands.</summary>
    private readonly ContentControl _workflowActions = new()
    {
        MinWidth = 0, HorizontalContentAlignment = HorizontalAlignment.Stretch,
        IsTabStop = false, Visibility = Visibility.Collapsed
    };

    private string? _browseAutomationId;

    /// <summary>Whether captions and stable automation identities have already been initialized.</summary>
    private bool _initialized;

    private string? _resetAutomationId;

    private string? _statusAutomationId;

    /// <summary>Creates retained, vertically arranged native elements using inherited typography and styles.</summary>
    public WorkflowPathSelector()
    {
        MinWidth = 0;
        HorizontalContentAlignment = HorizontalAlignment.Stretch;
        _browse.Content = _browseCaption;
        _reset.Content = _resetCaption;
        _browse.Click += OnBrowseClick;
        _reset.Click += OnResetClick;
        var panel = new StackPanel { Orientation = Orientation.Vertical, MinWidth = 0, Spacing = 8 };
        panel.Children.Add(_label);
        panel.Children.Add(_description);
        panel.Children.Add(_status);
        panel.Children.Add(_editor);
        panel.Children.Add(_browse);
        panel.Children.Add(_workflowActions);
        panel.Children.Add(_reset);
        Content = panel;
    }

    /// <summary>Gets the retained status element for the host's immutable localized path-state binding.</summary>
    /// <remarks>The element stays retained but is collapsed while <see cref="EditorContent" /> is nonnull.</remarks>
    public TextBlock StatusElement => _status;

    /// <summary>Gets or sets the optional native editor; null restores the retained read-only status.</summary>
    /// <remarks>
    ///     Supply an unparented native element, or the element already in this slot. The host owns its value,
    ///     events, automation identity, visible label and live localization through the existing window controller.
    ///     The slot adds no tab stop, changes no path state and does not replace content during language updates.
    ///     Moving or replacing the editor is an explicit host action subject to normal WinUI parent/focus rules.
    /// </remarks>
    public UIElement? EditorContent
    {
        get => (UIElement?)GetValue(EditorContentProperty);
        set => SetValue(EditorContentProperty, value);
    }

    /// <summary>Gets or sets optional native workflow actions, such as the host's retained Apply button.</summary>
    /// <remarks>
    ///     Content follows Browse and precedes Reset in native tab order. Supply an unparented element or the
    ///     current slot content; a native panel may contain several actions. The host owns command handlers,
    ///     enablement, automation identities, localization and lifetime. Null hides only this slot.
    /// </remarks>
    public UIElement? WorkflowActionContent
    {
        get => (UIElement?)GetValue(WorkflowActionContentProperty);
        set => SetValue(WorkflowActionContentProperty, value);
    }

    /// <summary>Gets or sets the built-in status automation ID override before initialization; null uses the prefix default.</summary>
    /// <exception cref="ArgumentException">A nonnull ID is blank.</exception>
    /// <exception cref="InvalidOperationException">The selector has initialized its stable automation identities.</exception>
    public string? StatusAutomationId
    {
        get => _statusAutomationId;
        set => SetAutomationIdOverride(ref _statusAutomationId, value);
    }

    /// <summary>Gets or sets the Browse automation ID override before initialization; null uses the prefix default.</summary>
    /// <exception cref="ArgumentException">A nonnull ID is blank.</exception>
    /// <exception cref="InvalidOperationException">The selector has initialized its stable automation identities.</exception>
    public string? BrowseAutomationId
    {
        get => _browseAutomationId;
        set => SetAutomationIdOverride(ref _browseAutomationId, value);
    }

    /// <summary>Gets or sets the Reset automation ID override before initialization; null uses the prefix default.</summary>
    /// <exception cref="ArgumentException">A nonnull ID is blank.</exception>
    /// <exception cref="InvalidOperationException">The selector has initialized its stable automation identities.</exception>
    public string? ResetAutomationId
    {
        get => _resetAutomationId;
        set => SetAutomationIdOverride(ref _resetAutomationId, value);
    }

    /// <summary>Gets or sets whether Browse is enabled independently of the host's editor and workflow actions.</summary>
    /// <remarks>The host owns busy state; changing this does not invoke a picker or alter path content.</remarks>
    public bool CanBrowse
    {
        get => _browse.IsEnabled;
        set => _browse.IsEnabled = value;
    }

    /// <summary>Gets or sets whether the existing native reset command is enabled.</summary>
    public bool CanReset
    {
        get => _reset.IsEnabled;
        set => _reset.IsEnabled = value;
    }

    /// <summary>Gets or sets whether this control shows its own label; defaults to true.</summary>
    /// <remarks>A parent expander can supply the visible label without removing the status's accessible name.</remarks>
    public bool ShowLabel
    {
        get => _label.Visibility == Visibility.Visible;
        set => _label.Visibility = value ? Visibility.Visible : Visibility.Collapsed;
    }

    /// <summary>Requests the application's existing picker after a native browse-button click.</summary>
    public event RoutedEventHandler? BrowseRequested;

    /// <summary>Requests the application's existing path-reset behavior after a native reset-button click.</summary>
    public event RoutedEventHandler? ResetRequested;

    /// <summary>Binds retained captions and accessible names through the existing window controller exactly once.</summary>
    /// <param name="localization">The existing window-owned localization controller.</param>
    /// <param name="automationPrefix">The default stable prefix for status, browse and reset IDs not explicitly overridden.</param>
    /// <param name="labelKey">The field-label resource key, also naming the status accessibly.</param>
    /// <param name="browseKey">The existing browse-command resource key.</param>
    /// <param name="resetKey">The existing reset-command resource key.</param>
    /// <param name="descriptionKey">An optional description resource key; null keeps the description collapsed.</param>
    /// <exception cref="ArgumentNullException">The localization controller is null.</exception>
    /// <exception cref="ArgumentException">A required prefix, resource key or supplied automation ID override is blank.</exception>
    /// <exception cref="InvalidOperationException">This selector has already been initialized.</exception>
    /// <remarks>
    ///     Call on the owning UI thread after configuring any stable ID overrides. Native slot content remains
    ///     mounted and host-localized. This does not initialize a picker, read a path or change path preferences.
    /// </remarks>
    public void Initialize(LocalizationController localization, string automationPrefix, string labelKey,
        string browseKey, string resetKey, string? descriptionKey = null)
    {
        ArgumentNullException.ThrowIfNull(localization);
        ArgumentException.ThrowIfNullOrWhiteSpace(automationPrefix);
        ArgumentException.ThrowIfNullOrWhiteSpace(labelKey);
        ArgumentException.ThrowIfNullOrWhiteSpace(browseKey);
        ArgumentException.ThrowIfNullOrWhiteSpace(resetKey);
        if (descriptionKey is not null)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(descriptionKey);
        }

        if (_initialized)
        {
            throw new InvalidOperationException("Workflow path selector is already initialized.");
        }

        ValidateAutomationIdOverride(_statusAutomationId);
        ValidateAutomationIdOverride(_browseAutomationId);
        ValidateAutomationIdOverride(_resetAutomationId);

        localization.Bind(_label, TextBlock.TextProperty, labelKey);
        localization.Bind(_status, AutomationProperties.NameProperty, labelKey);
        localization.Bind(_browseCaption, TextBlock.TextProperty, browseKey);
        localization.Bind(_browse, AutomationProperties.NameProperty, browseKey);
        localization.Bind(_resetCaption, TextBlock.TextProperty, resetKey);
        localization.Bind(_reset, AutomationProperties.NameProperty, resetKey);
        if (descriptionKey is not null)
        {
            localization.Bind(_description, TextBlock.TextProperty, descriptionKey);
            _description.Visibility = Visibility.Visible;
        }

        AutomationProperties.SetAutomationId(_status, _statusAutomationId ?? automationPrefix + ".Status");
        AutomationProperties.SetAutomationId(_browse, _browseAutomationId ?? automationPrefix + ".Browse");
        AutomationProperties.SetAutomationId(_reset, _resetAutomationId ?? automationPrefix + ".Reset");
        _initialized = true;
    }

    /// <summary>Updates only editor content and status visibility without modifying the workflow or other retained controls.</summary>
    /// <param name="sender">The selector whose native editor slot changed.</param>
    /// <param name="args">The new host-owned native editor, or null to restore read-only status.</param>
    private static void OnEditorContentChanged(DependencyObject sender, DependencyPropertyChangedEventArgs args)
    {
        var selector = (WorkflowPathSelector)sender;
        selector._editor.Content = args.NewValue;
        var hasEditor = selector.EditorContent is not null;
        selector._editor.Visibility = hasEditor ? Visibility.Visible : Visibility.Collapsed;
        selector._status.Visibility = hasEditor ? Visibility.Collapsed : Visibility.Visible;
    }

    /// <summary>Updates the native workflow-action slot without owning or invoking the host's commands.</summary>
    /// <param name="sender">The selector whose action slot changed.</param>
    /// <param name="args">The new host-owned action content, or null to hide this slot.</param>
    private static void OnWorkflowActionContentChanged(DependencyObject sender, DependencyPropertyChangedEventArgs args)
    {
        var selector = (WorkflowPathSelector)sender;
        selector._workflowActions.Content = args.NewValue;
        selector._workflowActions.Visibility =
            selector.WorkflowActionContent is null ? Visibility.Collapsed : Visibility.Visible;
    }

    /// <summary>Accepts a valid explicit ID only before native automation identities are initialized.</summary>
    /// <param name="current">The selected optional ID field.</param>
    /// <param name="value">An exact nonblank ID, or null for defaults.</param>
    /// <exception cref="InvalidOperationException">Initialization has already made the automation IDs stable.</exception>
    /// <exception cref="ArgumentException">The supplied nonnull ID is blank.</exception>
    private void SetAutomationIdOverride(ref string? current, string? value)
    {
        if (_initialized)
        {
            throw new InvalidOperationException(
                "Workflow path automation IDs must be configured before initialization.");
        }

        ValidateAutomationIdOverride(value);
        current = value;
    }

    /// <summary>Rejects empty explicit IDs without changing native bindings or automation state.</summary>
    /// <param name="value">The optional explicit identity; null preserves the original prefix-based default.</param>
    /// <exception cref="ArgumentException">The supplied nonnull ID is blank.</exception>
    private static void ValidateAutomationIdOverride(string? value)
    {
        if (value is not null)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(value);
        }
    }

    /// <summary>Forwards the native click without starting or owning an asynchronous picker operation.</summary>
    /// <param name="sender">The native browse button.</param>
    /// <param name="args">The original routed click arguments.</param>
    private void OnBrowseClick(object sender, RoutedEventArgs args)
    {
        BrowseRequested?.Invoke(this, args);
    }

    /// <summary>Forwards the native click without changing settings or taking ownership of a workflow job.</summary>
    /// <param name="sender">The native reset button.</param>
    /// <param name="args">The original routed click arguments.</param>
    private void OnResetClick(object sender, RoutedEventArgs args)
    {
        ResetRequested?.Invoke(this, args);
    }
}
