// SPDX-License-Identifier: 0BSD

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.WinUI.Localization;
using WinRT;

namespace Slfx77.Multitool.WinUI.Settings;

/// <summary>Presents a workflow-owned path status and native browse and reset commands.</summary>
/// <remarks>The host owns path state, pickers, settings, jobs and the existing window localization controller.
/// This control retains its native elements while language and path-state bindings change in place.</remarks>
[GeneratedWinRTExposedType]
public sealed partial class WorkflowPathSelector : UserControl
{
    /// <summary>The retained visible field label, which can be supplied by a parent expander instead.</summary>
    private readonly TextBlock _label = new() { MinWidth = 0, TextWrapping = TextWrapping.Wrap };

    /// <summary>The optional retained workflow description.</summary>
    private readonly TextBlock _description = new()
    {
        MinWidth = 0, TextWrapping = TextWrapping.Wrap, Visibility = Visibility.Collapsed
    };

    /// <summary>The application-bound path or localized path-state presentation.</summary>
    private readonly TextBlock _status = new()
    {
        MinWidth = 0, TextWrapping = TextWrapping.Wrap, IsTextSelectionEnabled = true
    };

    /// <summary>The wrapping browse caption within the retained native button.</summary>
    private readonly TextBlock _browseCaption = new() { MinWidth = 0, TextWrapping = TextWrapping.Wrap };

    /// <summary>The wrapping reset caption within the retained native button.</summary>
    private readonly TextBlock _resetCaption = new() { MinWidth = 0, TextWrapping = TextWrapping.Wrap };

    /// <summary>The native browse command, with inherited theme and keyboard behavior.</summary>
    private readonly Button _browse = new()
    {
        MinWidth = 0, HorizontalAlignment = HorizontalAlignment.Stretch,
        HorizontalContentAlignment = HorizontalAlignment.Stretch
    };

    /// <summary>The native reset command, enabled only by the application's path-state presentation.</summary>
    private readonly Button _reset = new()
    {
        MinWidth = 0, HorizontalAlignment = HorizontalAlignment.Stretch,
        HorizontalContentAlignment = HorizontalAlignment.Stretch, IsEnabled = false
    };

    /// <summary>Whether captions and stable automation identities have already been initialized.</summary>
    private bool _initialized;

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
        panel.Children.Add(_browse);
        panel.Children.Add(_reset);
        Content = panel;
    }

    /// <summary>Gets the retained status element for the host's immutable localized path-state binding.</summary>
    public TextBlock StatusElement => _status;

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
    /// <param name="automationPrefix">The stable prefix for this selector's status, browse and reset automation IDs.</param>
    /// <param name="labelKey">The field-label resource key, also naming the status accessibly.</param>
    /// <param name="browseKey">The existing browse-command resource key.</param>
    /// <param name="resetKey">The existing reset-command resource key.</param>
    /// <param name="descriptionKey">An optional description resource key; null keeps the description collapsed.</param>
    /// <exception cref="ArgumentNullException">The localization controller is null.</exception>
    /// <exception cref="ArgumentException">A required prefix or resource key, or a supplied description key, is blank.</exception>
    /// <exception cref="InvalidOperationException">This selector has already been initialized.</exception>
    /// <remarks>Call on the owning UI thread. This does not initialize a picker, read a path or change path preferences.</remarks>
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
        AutomationProperties.SetAutomationId(_status, automationPrefix + ".Status");
        AutomationProperties.SetAutomationId(_browse, automationPrefix + ".Browse");
        AutomationProperties.SetAutomationId(_reset, automationPrefix + ".Reset");
        _initialized = true;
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
