using System.Runtime.InteropServices;
using Windows.UI;
using Microsoft.UI;
using Microsoft.UI.Composition.SystemBackdrops;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace Slfx77.Multitool.WinUI.Shell;

/// <summary>
///     Connects the native TitleBar and backdrop, and keeps system caption colors consistent with the app's selected
///     theme.
/// </summary>
/// <remarks>The host retains its sizing and placement policy and disposes this adapter when the window closes.</remarks>
public sealed partial class WindowChrome : IDisposable
{
    private ApplicationShell? _shell;
    private Window? _window;
    private Button? _shortcut;

    /// <summary>Connects an existing window to its shared shell without replacing its content.</summary>
    /// <param name="window">The application window that owns native lifetime.</param>
    /// <param name="shell">The mounted shared shell supplying its title-bar region and actual theme.</param>
    public WindowChrome(Window window, ApplicationShell shell)
    {
        ArgumentNullException.ThrowIfNull(window);
        ArgumentNullException.ThrowIfNull(shell);
        _window = window;
        _shell = shell;
        if (OperatingSystem.IsWindowsVersionAtLeast(10, 0, 22000))
        {
            const int windowCornerPreference = 33;
            int doNotRound = 1;
            _ = DwmSetWindowAttribute(WinRT.Interop.WindowNative.GetWindowHandle(window),
                windowCornerPreference, in doNotRound, sizeof(int));
        }
        if (DesktopAcrylicController.IsSupported())
        {
            window.SystemBackdrop = new DesktopAcrylicBackdrop();
        }
        else if (MicaController.IsSupported())
        {
            window.SystemBackdrop = new MicaBackdrop { Kind = MicaKind.BaseAlt };
        }

        window.ExtendsContentIntoTitleBar = true;
        window.SetTitleBar(shell.TitleBar);
        shell.ActualThemeChanged += OnThemeChanged;
        shell.TitleBar.SizeChanged += OnTitleBarSizeChanged;
        UpdateCaptionHeight();
        UpdateCaptionColors();
    }

    [LibraryImport("dwmapi.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial int DwmSetWindowAttribute(nint window, int attribute, in int value, int size);

    /// <summary>Places a single application shortcut immediately before the three standard caption buttons.</summary>
    /// <remarks>Call before showing the window. The native right header owns pointer and keyboard input.</remarks>
    public void SetCaptionShortcut(Button button)
    {
        ArgumentNullException.ThrowIfNull(button);
        ObjectDisposedException.ThrowIf(_shell is null, this);
        if (_shortcut is null) _shell.TitleBar.LayoutUpdated += AlignCaptionShortcut;
        _shortcut = button;
        button.Style = (Style)Application.Current.Resources["ExploreCaptionButtonStyle"];
        // WinUI normally reserves a drag spacer between the right header and the caption.
        _shell.TitleBar.Resources["TitleBarMinDragRegionWidth"] = 0d;
        _shell.TrailingTitleActions = button;
        AlignCaptionShortcut(null, EventArgs.Empty);
    }

    private void AlignCaptionShortcut(object? sender, object args)
    {
        if (_shell?.TitleBar.XamlRoot is not { } root || _window?.AppWindow is not { } appWindow || _shortcut is null ||
            !ReferenceEquals(_shell.TrailingTitleActions, _shortcut) ||
            appWindow.Presenter is OverlappedPresenter { State: OverlappedPresenterState.Minimized })
            return;

        var caption = appWindow.TitleBar;
        double scale = root.RasterizationScale;
        if (caption.Height <= 1 || caption.LeftInset < 0 || caption.RightInset < 0 ||
            !double.IsFinite(scale) || scale <= 0) return;

        // Insets are physical pixels. Match BMT's single-button width and the one-pixel hover inset.
        double width = Math.Max(caption.RightInset, caption.LeftInset) / (3 * scale);
        if (width <= 0) return;
        double height = (caption.Height - 1) / scale;
        if (_shortcut.Width != width) _shortcut.Width = width;
        if (_shortcut.Height != height) _shortcut.Height = height;

        // The template can measure its inset before Windows switches to the tall caption.
        // Refresh only its named padding columns, preserving the native title bar's input regions.
        var bar = _shell.TitleBar;
        if (VisualTreeHelper.GetChildrenCount(bar) != 1 ||
            VisualTreeHelper.GetChild(bar, 0) is not Grid { Name: "PART_LayoutRoot" } layout ||
            layout.FindName("LeftPaddingColumn") is not ColumnDefinition left ||
            layout.FindName("RightPaddingColumn") is not ColumnDefinition right) return;
        bool rtl = bar.FlowDirection == FlowDirection.RightToLeft;
        double start = (rtl ? caption.RightInset : caption.LeftInset) / scale;
        double end = (rtl ? caption.LeftInset : caption.RightInset) / scale;
        if (Math.Abs(left.Width.Value - start) > .01) left.Width = new GridLength(start);
        if (Math.Abs(right.Width.Value - end) > .01) right.Width = new GridLength(end);
    }

    /// <summary>Releases the theme subscription; native window destruction remains the host's responsibility.</summary>
    public void Dispose()
    {
        if (_shell is not null)
        {
            _shell.TitleBar.LayoutUpdated -= AlignCaptionShortcut;
            _shortcut = null;
            _shell.ActualThemeChanged -= OnThemeChanged;
            _shell.TitleBar.SizeChanged -= OnTitleBarSizeChanged;
        }

        _shell = null;
        _window = null;
    }

    /// <summary>Refreshes existing caption buttons after the shared root's actual theme changes.</summary>
    /// <param name="sender">The retained shell whose inherited theme changed.</param>
    /// <param name="args">The framework theme-change notification.</param>
    private void OnThemeChanged(FrameworkElement sender, object args)
    {
        UpdateCaptionColors();
    }

    /// <summary>Aligns system caption buttons when native title content changes between compact and interactive heights.</summary>
    /// <param name="sender">The retained native title bar.</param>
    /// <param name="args">Its previous and current arranged size.</param>
    private void OnTitleBarSizeChanged(object sender, SizeChangedEventArgs args)
    {
        UpdateCaptionHeight();
    }

    /// <summary>Matches the system caption height to WinUI's 32-DIP compact or 48-DIP interactive title bar.</summary>
    /// <remarks>
    ///     Windows supplies caption metrics; unsupported customization and unarranged content retain the platform
    ///     default.
    /// </remarks>
    private void UpdateCaptionHeight()
    {
        if (_window is null || _shell is null || _shell.TitleBar.ActualHeight <= 0
            || !AppWindowTitleBar.IsCustomizationSupported())
        {
            return;
        }

        var height = _shell.TitleBar.ActualHeight > 32 ? TitleBarHeightOption.Tall : TitleBarHeightOption.Standard;
        if (_window.AppWindow.TitleBar.PreferredHeightOption != height)
        {
            _window.AppWindow.TitleBar.PreferredHeightOption = height;
        }
    }

    /// <summary>Uses the current theme for caption foregrounds while allowing the shared backdrop through.</summary>
    /// <remarks>WinUI TitleBar themes its own content; system caption buttons remain AppWindowTitleBar's responsibility.</remarks>
    private void UpdateCaptionColors()
    {
        if (_window is null || _shell is null)
        {
            return;
        }

        var dark = _shell.ActualTheme == ElementTheme.Dark
                   || (_shell.ActualTheme == ElementTheme.Default &&
                       Application.Current.RequestedTheme == ApplicationTheme.Dark);
        var channel = dark ? byte.MaxValue : (byte)0;
        var foreground = dark ? Colors.White : Colors.Black;
        var titleBar = _window.AppWindow.TitleBar;
        titleBar.ButtonForegroundColor = foreground;
        titleBar.ButtonHoverForegroundColor = foreground;
        titleBar.ButtonHoverBackgroundColor = Color.FromArgb(0x20, channel, channel, channel);
        titleBar.ButtonPressedForegroundColor = Color.FromArgb(0xC0, channel, channel, channel);
        titleBar.ButtonPressedBackgroundColor = Color.FromArgb(0x10, channel, channel, channel);
        titleBar.ButtonInactiveForegroundColor = Color.FromArgb(0x80, channel, channel, channel);
        titleBar.ButtonBackgroundColor = Colors.Transparent;
        titleBar.ButtonInactiveBackgroundColor = Colors.Transparent;
    }
}
