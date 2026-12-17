// SPDX-License-Identifier: 0BSD

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.Core.Localization;
using Slfx77.Multitool.WinUI.Localization;
using WinRT;

namespace Slfx77.Multitool.WinUI.Operations;

/// <summary>Retains an editable output folder and a native browse command for application-owned exports.</summary>
/// <remarks>
///     The existing window owns localization, picking and job lifetimes. Language changes update
///     captions in place without replacing controls, changing the entered path or moving keyboard focus.
///     Optional picking uses the injected window callback. The control never accesses a directory or creates output.
/// </remarks>
[GeneratedWinRTExposedType]
public sealed partial class OutputFolderControl : UserControl
{
    private readonly Button _browse = new()
    {
        Content = new FontIcon { Glyph = "", FontSize = 16 },
        MinWidth = 0,
        Width = 36,
        Height = 32,
        Padding = new Thickness(8),
        VerticalAlignment = VerticalAlignment.Bottom
    };

    private readonly TextBox _path = new() { MinWidth = 0, HorizontalAlignment = HorizontalAlignment.Stretch };

    private readonly Grid _row = new() { ColumnSpacing = 8, MinWidth = 0 };

    private readonly TextBlock _validation = new()
    {
        MinWidth = 0,
        TextWrapping = TextWrapping.Wrap,
        Visibility = Visibility.Collapsed
    };

    private bool _initialized;
    private string _notifiedPath = string.Empty;
    private bool _picking;

    /// <summary>Creates retained native inputs using the application's inherited styles.</summary>
    public OutputFolderControl()
    {
        MinWidth = 0;
        HorizontalContentAlignment = HorizontalAlignment.Stretch;
        _row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        _row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        _row.Children.Add(_path);
        Grid.SetColumn(_browse, 1);
        _row.Children.Add(_browse);
        var panel = new StackPanel { Spacing = 4, MinWidth = 0 };
        panel.Children.Add(_row);
        panel.Children.Add(_validation);
        Content = panel;
        AutomationProperties.SetLiveSetting(_validation, AutomationLiveSetting.Polite);
        _path.TextChanged += OnPathChanged;
        _browse.Click += OnBrowseClick;
    }

    /// <summary>Whether the field carries its label above it, with a folder button beside it. Set it before initializing.</summary>
    /// <remarks>Without the label the button reads "Browse…", for a section whose heading already names the output.</remarks>
    public bool ShowsLabel
    {
        get;
        init
        {
            field = value;
            if (value)
            {
                return;
            }
            _row.ColumnSpacing = 6;
            (_browse.Width, _browse.Content) = (double.NaN, null);
            _browse.ClearValue(Control.PaddingProperty);
        }
    } = true;

    /// <summary>The exact retained folder text, independent of localized captions and validation.</summary>
    /// <remarks>Assigning a path only updates the native input; it does not create or inspect a directory.</remarks>
    public string Path
    {
        get => _path.Text;
        set
        {
            _path.Text = value ?? string.Empty;
            NotifyPathChanged();
        }
    }

    /// <summary>Forwards the native browse command; the application owns asynchronous picking and late-result checks.</summary>
    public event RoutedEventHandler? BrowseRequested;

    /// <summary>Reports changes to the retained path so borrowing workflows can update destination admission.</summary>
    /// <remarks>
    ///     Native edits, programmatic assignments and accepted picker results use the same notification.
    ///     Programmatic assignments notify before returning; a later native notification for the same value is
    ///     suppressed. The borrowing workflow owns automatic-default and manual-override policy. Caption and
    ///     language changes do not change the path or raise this event.
    /// </remarks>
    public event EventHandler? PathChanged;

    /// <summary>Captures the typed destination, using the window picker only when the field is blank.</summary>
    /// <param name="pickFolder">The existing window-owned picker callback.</param>
    /// <param name="canUse">Whether the borrowing pane and window are still alive.</param>
    /// <returns>An absolute destination, or null for invalid input, dismissal, an active picker or retirement.</returns>
    /// <remarks>
    ///     Call on the UI thread. Capture source and options before awaiting and recheck their generation
    ///     afterward. Language changes retain the field; the caller continues to own the export and its input.
    /// </remarks>
    public async Task<string?> CaptureAsync(Func<Task<string?>> pickFolder, Func<bool> canUse)
    {
        ArgumentNullException.ThrowIfNull(pickFolder);
        ArgumentNullException.ThrowIfNull(canUse);
        if (_picking || !canUse() || !TryCapturePath(out var path))
        {
            return null;
        }

        return path ?? await PickAsync(pickFolder, canUse);
    }

    /// <summary>Serializes optional window picking and retains its accepted destination in this control.</summary>
    /// <param name="pickFolder">The existing window-owned picker callback, invoked at most once per admitted call.</param>
    /// <param name="canUse">Whether the pane may accept a result; checked before opening and after completion.</param>
    /// <returns>The validated selected path, or null for dismissal, invalid input, concurrent picking or retirement.</returns>
    /// <remarks>
    ///     Call on the UI thread. Only the inner input and Browse command are disabled while picking;
    ///     externally imposed workflow availability is preserved. Picker failures propagate to the caller.
    /// </remarks>
    /// <exception cref="InvalidOperationException">The control has not been initialized.</exception>
    public async Task<string?> PickAsync(Func<Task<string?>> pickFolder, Func<bool> canUse)
    {
        ArgumentNullException.ThrowIfNull(pickFolder);
        ArgumentNullException.ThrowIfNull(canUse);
        if (!_initialized)
        {
            throw new InvalidOperationException("Initialize the output folder control before picking.");
        }

        if (_picking || !canUse())
        {
            return null;
        }

        _picking = true;
        try
        {
            _path.IsEnabled = false;
            _browse.IsEnabled = false;
            var folder = await pickFolder();
            if (!canUse() || folder is null)
            {
                return null;
            }

            Path = folder;
            return TryCapturePath(out var path) ? path : null;
        }
        finally
        {
            try
            {
                // These private inputs have no independent availability policy. Re-enable them locally;
                // the ancestor's current IsEnabled still governs their effective availability.
                _path.IsEnabled = true;
                _browse.IsEnabled = true;
            }
            finally
            {
                _picking = false;
            }
        }
    }

    /// <summary>Borrows the owning window's display controller and binds common captions once.</summary>
    /// <param name="localization">The existing window-owned localization controller.</param>
    /// <param name="automationPrefix">The stable prefix for the path, browse and validation controls.</param>
    /// <exception cref="ArgumentNullException">The localization controller is null.</exception>
    /// <exception cref="ArgumentException">The automation prefix is blank.</exception>
    /// <exception cref="InvalidOperationException">This control has already been initialized.</exception>
    public void Initialize(LocalizationController localization, string automationPrefix)
    {
        Initialize(localization, automationPrefix, null, null);
    }

    /// <summary>Binds native captions while preserving any existing path and Browse automation identities.</summary>
    /// <param name="localization">The existing window-owned localization controller.</param>
    /// <param name="automationPrefix">The stable prefix used for validation and unspecified identifiers.</param>
    /// <param name="pathAutomationId">The existing path identifier, or null to derive it from the prefix.</param>
    /// <param name="browseAutomationId">The existing Browse identifier, or null to derive it from the prefix.</param>
    /// <exception cref="ArgumentNullException">The localization controller is null.</exception>
    /// <exception cref="ArgumentException">The prefix or a supplied identifier is blank.</exception>
    /// <exception cref="InvalidOperationException">This control has already been initialized.</exception>
    public void Initialize(LocalizationController localization, string automationPrefix,
        string? pathAutomationId, string? browseAutomationId)
    {
        ArgumentNullException.ThrowIfNull(localization);
        ArgumentException.ThrowIfNullOrWhiteSpace(automationPrefix);
        if (_initialized)
        {
            throw new InvalidOperationException("The output folder control is already initialized.");
        }

        if (pathAutomationId is not null)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(pathAutomationId);
        }

        if (browseAutomationId is not null)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(browseAutomationId);
        }

        if (ShowsLabel)
        {
            Bind(_path, TextBox.HeaderProperty, "OutputFolder.Label", localization);
        }
        else
        {
            Bind(_browse, ContentControl.ContentProperty, "OutputFolder.Choose", localization);
        }
        Bind(_path, TextBox.PlaceholderTextProperty, "OutputFolder.Placeholder", localization);
        Bind(_path, AutomationProperties.NameProperty, "OutputFolder.Label", localization);
        Bind(_browse, AutomationProperties.NameProperty, "OutputFolder.Browse", localization);
        Bind(_browse, ToolTipService.ToolTipProperty, "OutputFolder.Browse", localization);
        Bind(_validation, TextBlock.TextProperty, "OutputFolder.AbsolutePathRequired", localization);
        AutomationProperties.SetAutomationId(_path, pathAutomationId ?? automationPrefix + ".Path");
        AutomationProperties.SetAutomationId(_browse, browseAutomationId ?? automationPrefix + ".Browse");
        AutomationProperties.SetAutomationId(_validation, automationPrefix + ".Validation");
        _initialized = true;
    }

    /// <summary>Captures an absolute destination without accessing or creating a directory.</summary>
    /// <param name="path">The normalized absolute path, or null for blank or invalid input.</param>
    /// <returns>
    ///     True for a valid absolute path or blank input, allowing the caller's existing picker fallback.
    ///     False for relative or invalid input, with an inline localized validation message.
    /// </returns>
    /// <exception cref="InvalidOperationException">The control has not been initialized.</exception>
    public bool TryCapturePath(out string? path)
    {
        if (!_initialized)
        {
            throw new InvalidOperationException("Initialize the output folder control before capture.");
        }

        path = null;
        var candidate = _path.Text.Trim();
        if (candidate.Length == 0)
        {
            _validation.Visibility = Visibility.Collapsed;
            return true;
        }

        try
        {
            if (System.IO.Path.IsPathFullyQualified(candidate))
            {
                var fullPath = System.IO.Path.GetFullPath(candidate);
                var rootLength = System.IO.Path.GetPathRoot(fullPath)?.Length ?? 0;
                var components = fullPath[rootLength..].Split(
                    [System.IO.Path.DirectorySeparatorChar, System.IO.Path.AltDirectorySeparatorChar],
                    StringSplitOptions.RemoveEmptyEntries);
                var invalidCharacters = System.IO.Path.GetInvalidFileNameChars();
                if (components.All(component => component.IndexOfAny(invalidCharacters) < 0))
                {
                    path = fullPath;
                    _validation.Visibility = Visibility.Collapsed;
                    return true;
                }
            }
        }
        catch (Exception error) when (error is ArgumentException or NotSupportedException or PathTooLongException)
        {
            // Invalid user input is presented inline; the caller retains operational failure handling.
        }

        _validation.Visibility = Visibility.Visible;
        return false;
    }

    /// <summary>Clears the preceding validation result as soon as the retained input is edited.</summary>
    private void OnPathChanged(object sender, TextChangedEventArgs args)
    {
        _validation.Visibility = Visibility.Collapsed;
        NotifyPathChanged();
    }

    /// <summary>Reports each current path value once, preserving synchronous programmatic default assignments.</summary>
    /// <remarks>Record the value before notifying so reentrant edits report their new value without a stale replay.</remarks>
    private void NotifyPathChanged()
    {
        var path = _path.Text;
        if (string.Equals(path, _notifiedPath, StringComparison.Ordinal))
        {
            return;
        }

        _notifiedPath = path;
        PathChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Forwards one native click without taking ownership of picker or job behavior.</summary>
    private void OnBrowseClick(object sender, RoutedEventArgs args)
    {
        BrowseRequested?.Invoke(this, args);
    }

    /// <summary>Renders shared resources through the existing window's language owner.</summary>
    private static void Bind(DependencyObject target, DependencyProperty property, string key,
        LocalizationController localization)
    {
        localization.Bind(target, property,
            catalog => SharedStrings.Create(catalog.Culture, localization.Language.IsPseudoLocalized).GetString(key));
    }
}
