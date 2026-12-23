// SPDX-License-Identifier: 0BSD

using Windows.System;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Slfx77.Multitool.Core.Browsing;
using Slfx77.Multitool.Core.Localization;
using Slfx77.Multitool.WinUI.Localization;
using WinRT;

namespace Slfx77.Multitool.WinUI.Browsing;

/// <summary>Shows the container a browser is currently inside, with a command to go up one level.</summary>
/// <remarks>
///     The application owns the hierarchy: it sets <see cref="Location" /> after entering a folder or archive and
///     answers <see cref="UpRequested" />. An empty location is the source root, where the bar takes no space unless
///     <see cref="IncludeSubfoldersVisible" /> shows its check box. Alt+Up is opt-in: once
///     <see cref="AcceleratorScope" /> names the part of the window where it acts, it requests Up while focus is there
///     and the button is shown and enabled. A bar without a scope keeps the button only.
///     <see cref="ShowLocation{TNode}" /> shows a <see cref="BrowserLocation{TNode}" />'s path and Up offer.
/// </remarks>
[GeneratedWinRTExposedType]
public sealed partial class BrowserLocationBar : UserControl
{
    private readonly CheckBox _includeSubfolders = new()
    {
        MinWidth = 0, VerticalAlignment = VerticalAlignment.Center, IsChecked = true,
        Visibility = Visibility.Collapsed
    };

    private readonly TextBlock _location = new()
    {
        MinWidth = 0, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis,
        FontWeight = FontWeights.SemiBold
    };

    private readonly Button _up = new()
    {
        Content = new FontIcon { Glyph = "", FontSize = 14 }, MinWidth = 0, Width = 36, Height = 32,
        Padding = new Thickness(0)
    };

    private readonly Button _selectFolderContents = new()
    {
        MinWidth = 0, MinHeight = 32, HorizontalAlignment = HorizontalAlignment.Left,
        Visibility = Visibility.Collapsed
    };

    private readonly BrowserLocationChips _children = new();
    private readonly Grid _row = new() { ColumnSpacing = 8, MinWidth = 0 };
    private readonly StackPanel _layout = new() { Spacing = 4, MinWidth = 0 };
    private bool _inlineSelection;

    private UIElement? _acceleratorScope;
    private LocalizationController? _localization;
    private KeyboardAccelerator? _upAccelerator;
    private string? _upDestination;
    private bool _updatingCheck;

    /// <summary>Creates the retained native bar, hidden until a location is set.</summary>
    public BrowserLocationBar()
    {
        MinWidth = 0;
        HorizontalContentAlignment = HorizontalAlignment.Stretch;
        KeyboardAcceleratorPlacementMode = KeyboardAcceleratorPlacementMode.Hidden;
        _row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        _row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        _row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        _row.Children.Add(_up);
        Grid.SetColumn(_location, 1);
        _row.Children.Add(_location);
        Grid.SetColumn(_includeSubfolders, 2);
        _row.Children.Add(_includeSubfolders);
        _layout.Children.Add(_row);
        _layout.Children.Add(_children);
        _layout.Children.Add(_selectFolderContents);
        Content = _layout;
        Visibility = Visibility.Collapsed;
        AutomationProperties.SetAutomationId(_up, "Browser.Up");
        AutomationProperties.SetAutomationId(_location, "Browser.Location");
        AutomationProperties.SetAutomationId(_includeSubfolders, "Browser.IncludeSubfolders");
        AutomationProperties.SetAutomationId(_selectFolderContents, "Browser.SelectFolderContents");
        BindCaptions();
        _up.Click += OnUpClick;
        _selectFolderContents.Click += OnSelectFolderContentsClick;
        _includeSubfolders.Checked += OnIncludeSubfoldersToggled;
        _includeSubfolders.Unchecked += OnIncludeSubfoldersToggled;
    }

    /// <summary>The entered container's display path; empty at the source root, which hides the bar.</summary>
    public string Location
    {
        get => _location.Text;
        set
        {
            var text = value ?? string.Empty;
            _location.Text = text;
            ToolTipService.SetToolTip(_location, text.Length == 0 ? null : text);
            UpdateVisibility();
        }
    }

    /// <summary>Whether a level is above the shown one; false disables Up and Alt+Up. Defaults to true.</summary>
    public bool CanGoUp
    {
        get => _up.IsEnabled;
        set
        {
            if (_up.IsEnabled != value)
            {
                _up.IsEnabled = value;
                ApplyUpText();
            }
        }
    }

    /// <summary>
    ///     The name of the level Up shows next, for the Up tooltip and help text ("Up to ..."); null keeps the plain
    ///     Up caption. That text names Alt+Up, so a bar that shows a destination also sets <see cref="AcceleratorScope" />.
    /// </summary>
    public string? UpDestination
    {
        get => _upDestination;
        set
        {
            if (!string.Equals(_upDestination, value, StringComparison.Ordinal))
            {
                _upDestination = value;
                ApplyUpText();
            }
        }
    }

    /// <summary>Whether the Include subfolders check box is shown: when the level has a subfolder. Defaults to false.</summary>
    public bool IncludeSubfoldersVisible
    {
        get => _includeSubfolders.Visibility == Visibility.Visible;
        set
        {
            _includeSubfolders.Visibility = value ? Visibility.Visible : Visibility.Collapsed;
            UpdateVisibility();
        }
    }

    /// <summary>Places the recursive selection command in the location row when the bar spans a wider workspace.</summary>
    /// <remarks>Configure this once when composing the workspace; the default keeps the separate row for narrow hosts.</remarks>
    public bool InlineSelection
    {
        get => _inlineSelection;
        set
        {
            if (_inlineSelection == value) return;
            _inlineSelection = value;

            if (value)
            {
                _layout.Children.Remove(_selectFolderContents);
                _row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                Grid.SetColumn(_selectFolderContents, 3);
                _row.Children.Add(_selectFolderContents);
            }
            else
            {
                _row.Children.Remove(_selectFolderContents);
                _row.ColumnDefinitions.RemoveAt(3);
                _layout.Children.Add(_selectFolderContents);
            }
        }
    }

    /// <summary>Shows the recursive export selection command when the application can resolve this location.</summary>
    public bool SelectFolderContentsVisible
    {
        get => _selectFolderContents.Visibility == Visibility.Visible;
        set
        {
            _selectFolderContents.Visibility = value ? Visibility.Visible : Visibility.Collapsed;
            UpdateVisibility();
        }
    }

    /// <summary>
    ///     The Include subfolders choice. Setting it does not raise <see cref="IncludeSubfoldersChanged" />; only the
    ///     person's change does. Defaults to true.
    /// </summary>
    public bool IncludeSubfolders
    {
        get => _includeSubfolders.IsChecked == true;
        set
        {
            _updatingCheck = true;
            try
            {
                _includeSubfolders.IsChecked = value;
            }
            finally
            {
                _updatingCheck = false;
            }
        }
    }

    /// <summary>
    ///     The part of the window where Alt+Up acts, such as the browser column. Null, the default, leaves Alt+Up off,
    ///     so a view that sets no scope gets no window-wide shortcut.
    /// </summary>
    public UIElement? AcceleratorScope
    {
        get => _acceleratorScope;
        set
        {
            if (!ReferenceEquals(_acceleratorScope, value))
            {
                _acceleratorScope = value;
                InstallUpAccelerator();
            }
        }
    }

    /// <summary>Raised on the UI thread when the user asks to leave the current container.</summary>
    public event EventHandler? UpRequested;

    /// <summary>Raised on the UI thread when the person changes the Include subfolders check box.</summary>
    public event EventHandler? IncludeSubfoldersChanged;

    /// <summary>Requests every exportable file in this location and its nested folders and containers, including filtered files.</summary>
    /// <remarks>The application checks exact entries against the current source. The request leaves the current preview unchanged.</remarks>
    public event EventHandler? SelectFolderContentsRequested;

    /// <summary>Uses the window's language owner for the Up command and Include subfolders captions.</summary>
    /// <param name="localization">The existing window display controller.</param>
    /// <exception cref="ArgumentNullException">The controller is null.</exception>
    public void Initialize(LocalizationController localization)
    {
        ArgumentNullException.ThrowIfNull(localization);
        _localization = localization;
        BindCaptions();
    }

    /// <summary>Shows a tracked location: its path, whether Up can act, and the name of where Up goes.</summary>
    /// <typeparam name="TNode">The application's own browse node.</typeparam>
    /// <param name="location">The location after entering or leaving a level.</param>
    /// <exception cref="ArgumentNullException">The location is null.</exception>
    public void ShowLocation<TNode>(BrowserLocation<TNode> location) where TNode : class
    {
        ArgumentNullException.ThrowIfNull(location);
        var offer = location.UpOffer;
        Location = location.DisplayPath;
        CanGoUp = offer.CanGoUp;
        UpDestination = offer.DestinationName;
    }

    /// <summary>Shows the exact child folders and containers of the current location.</summary>
    /// <remarks>Activation opens the caller's original node. Pass an empty list to clear the previous source.</remarks>
    public void ShowChildLocations<TNode>(IReadOnlyList<TNode> locations, Func<TNode, string> label, Action<TNode> open)
        where TNode : class
    {
        ArgumentNullException.ThrowIfNull(locations);
        ArgumentNullException.ThrowIfNull(label);
        ArgumentNullException.ThrowIfNull(open);
        _children.Show(locations, label, open);
        UpdateVisibility();
    }

    /// <summary>Applies the command and check box captions and the Up text, live once a controller is attached.</summary>
    private void BindCaptions()
    {
        BindShared(_up, AutomationProperties.NameProperty, catalog => catalog.GetString("Browser.Up"));
        BindShared(_includeSubfolders, ContentControl.ContentProperty,
            catalog => catalog.GetString("Browser.IncludeSubfolders"));
        BindShared(_includeSubfolders, AutomationProperties.NameProperty,
            catalog => catalog.GetString("Browser.IncludeSubfolders"));
        BindShared(_includeSubfolders, ToolTipService.ToolTipProperty,
            catalog => catalog.GetString("Browser.IncludeSubfoldersHelp"));
        BindShared(_includeSubfolders, AutomationProperties.HelpTextProperty,
            catalog => catalog.GetString("Browser.IncludeSubfoldersHelp"));
        _children.BindCaptions(BindShared);
        BindShared(_children, AutomationProperties.NameProperty,
            catalog => catalog.GetString("Browser.ChildLocations"));
        BindShared(_selectFolderContents, ContentControl.ContentProperty,
            catalog => catalog.GetString("Browser.SelectFolderContents"));
        BindShared(_selectFolderContents, ToolTipService.ToolTipProperty,
            catalog => catalog.GetString("Browser.SelectFolderContentsHelp"));
        BindShared(_selectFolderContents, AutomationProperties.HelpTextProperty,
            catalog => catalog.GetString("Browser.SelectFolderContentsHelp"));
        ApplyUpText();
    }

    /// <summary>
    ///     Names the Up destination in the tooltip and help text, or the top of the source when Up cannot act. A
    ///     disabled button shows no tooltip, so the reason reaches UI Automation and screen readers only.
    /// </summary>
    private void ApplyUpText()
    {
        var destination = _upDestination;
        if (!_up.IsEnabled)
        {
            BindShared(_up, ToolTipService.ToolTipProperty, catalog => catalog.GetString("Browser.Up"));
            BindShared(_up, AutomationProperties.HelpTextProperty, catalog => catalog.GetString("Browser.UpAtTop"));
            return;
        }

        if (destination is null)
        {
            BindShared(_up, ToolTipService.ToolTipProperty, catalog => catalog.GetString("Browser.Up"));
            ClearDisplay(_up, AutomationProperties.HelpTextProperty);
            return;
        }

        BindShared(_up, ToolTipService.ToolTipProperty, catalog => catalog.Format("Browser.UpTo", destination));
        BindShared(_up, AutomationProperties.HelpTextProperty,
            catalog => catalog.Format("Browser.UpTo", destination));
    }

    /// <summary>Applies a Shared caption now, live through the window's controller once one is attached.</summary>
    /// <param name="target">The retained native element.</param>
    /// <param name="property">Its display-only property.</param>
    /// <param name="render">The caption over the Shared catalog of the display culture.</param>
    private void BindShared(DependencyObject target, DependencyProperty property, Func<IStringCatalog, string> render)
    {
        if (_localization is not { } localization)
        {
            target.SetValue(property, render(SharedStrings.Create()));
            return;
        }

        localization.Bind(target, property,
            catalog => render(SharedStrings.Create(catalog.Culture, localization.Language.IsPseudoLocalized)));
    }

    /// <summary>Removes a display value and retires its live binding, if any.</summary>
    /// <param name="target">The retained native element.</param>
    /// <param name="property">Its display-only property.</param>
    private void ClearDisplay(DependencyObject target, DependencyProperty property)
    {
        if (_localization is { } localization)
        {
            localization.SetRaw(target, property, null);
            return;
        }

        target.ClearValue(property);
    }

    /// <summary>
    ///     Replaces the Alt+Up accelerator so a scope change applies to a fresh registration, or removes it when the
    ///     scope is cleared. It belongs to the bar, not the button: an unhandled accelerator on a button would click
    ///     it, even in a hidden page.
    /// </summary>
    private void InstallUpAccelerator()
    {
        if (_upAccelerator is { } previous)
        {
            previous.Invoked -= OnUpAcceleratorInvoked;
            KeyboardAccelerators.Remove(previous);
            _upAccelerator = null;
        }

        if (_acceleratorScope is not { } scope)
        {
            return;
        }

        var accelerator = new KeyboardAccelerator
        {
            Key = VirtualKey.Up, Modifiers = VirtualKeyModifiers.Menu, ScopeOwner = scope
        };
        accelerator.Invoked += OnUpAcceleratorInvoked;
        KeyboardAccelerators.Add(accelerator);
        _upAccelerator = accelerator;
    }

    /// <summary>Shows the bar for a location or a visible check box; at the root without either it takes no space.</summary>
    private void UpdateVisibility()
    {
        Visibility = _location.Text.Length != 0 || IncludeSubfoldersVisible || SelectFolderContentsVisible ||
                     _children.Visibility == Visibility.Visible
            ? Visibility.Visible
            : Visibility.Collapsed;
    }

    /// <summary>Whether the bar is loaded and it and every visual ancestor are visible, so Alt+Up belongs to it.</summary>
    /// <returns>True when the Up button is on screen.</returns>
    private bool IsShown()
    {
        if (!IsLoaded || _up.Visibility != Visibility.Visible)
        {
            return false;
        }

        for (DependencyObject? current = this; current is not null; current = VisualTreeHelper.GetParent(current))
        {
            if (current is UIElement { Visibility: not Visibility.Visible })
            {
                return false;
            }
        }

        return true;
    }

    private void OnUpClick(object sender, RoutedEventArgs args) => UpRequested?.Invoke(this, EventArgs.Empty);

    private void OnSelectFolderContentsClick(object sender, RoutedEventArgs args) =>
        SelectFolderContentsRequested?.Invoke(this, EventArgs.Empty);

    /// <summary>Alt+Up: requests Up and handles the key only while the enabled button is shown.</summary>
    /// <param name="sender">The accelerator.</param>
    /// <param name="args">The invocation; left unhandled when Up cannot act.</param>
    private void OnUpAcceleratorInvoked(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        if (!_up.IsEnabled || !IsShown())
        {
            return;
        }

        args.Handled = true;
        UpRequested?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Reports the person's change of the check box; programmatic changes stay silent.</summary>
    /// <param name="sender">The check box.</param>
    /// <param name="args">Its checked-state change.</param>
    private void OnIncludeSubfoldersToggled(object sender, RoutedEventArgs args)
    {
        if (!_updatingCheck)
        {
            IncludeSubfoldersChanged?.Invoke(this, EventArgs.Empty);
        }
    }
}
