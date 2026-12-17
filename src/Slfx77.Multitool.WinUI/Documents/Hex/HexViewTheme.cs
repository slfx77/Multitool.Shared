// SPDX-License-Identifier: 0BSD

using Windows.UI;
using Windows.UI.ViewManagement;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;
using Slfx77.Multitool.Core.Documents.Hex;
using Slfx77.Multitool.Core.Presentation;

namespace Slfx77.Multitool.WinUI.Documents.Hex;

/// <summary>
///     The hex view's palette for its current theme, and its colors as WinUI brushes, for the parts drawn in code: the
///     legend's swatches, the region colors and search match of the hex column, and the minimap.
/// </summary>
/// <remarks>
///     <para>
///         The palette is the one of the owner's own ActualTheme, never the application's: a host's theme setting sets
///         RequestedTheme on its content root only, so the application's theme is the system's. Under High Contrast it
///         is built from the system's window, window text and hotlight colors
///         (<see cref="HexViewThemeRules.PaletteFor" />). Ported from BMT App/HexViewer/HexViewTheme.cs, which every
///         BMT part called statically; here one instance per view follows the owner's ActualThemeChanged and the
///         system's ColorValuesChanged, and raises <see cref="Changed" /> so the parts redraw. ActualThemeChanged alone
///         misses a Windows contrast theme turned on or off while the host's theme setting is Light or Dark: no
///         ActualTheme changes then (BMT build 21 in the Windows Sandbox, December 7). The markup parts need nothing:
///         their ThemeResource brushes in Styles/HexViewStyles.xaml follow the theme by themselves.
///     </para>
///     <para>
///         Brushes are cached per color, at most <see cref="MaximumCachedBrushes" />, and the cache is emptied when the
///         palette changes, so a theme switch never keeps the old theme's brushes. Use on the owner's UI thread.
///     </para>
/// </remarks>
internal sealed class HexViewTheme : IDisposable
{
    /// <summary>The most brushes kept for reuse; past it the cache starts over.</summary>
    public const int MaximumCachedBrushes = 256;

    private static readonly AccessibilitySettings Accessibility = new();
    private readonly Dictionary<ArgbColor, SolidColorBrush> _brushes = [];
    private readonly FrameworkElement _owner;
    private readonly UISettings _systemColors = new();
    private bool _disposed;

    /// <summary>Follows an element's theme.</summary>
    /// <param name="owner">The hex view, borrowed; its ActualTheme decides Light or Dark.</param>
    /// <exception cref="ArgumentNullException">The owner is null.</exception>
    public HexViewTheme(FrameworkElement owner)
    {
        ArgumentNullException.ThrowIfNull(owner);
        _owner = owner;
        Palette = Resolve();
        owner.ActualThemeChanged += OnActualThemeChanged;
        _systemColors.ColorValuesChanged += OnSystemColorsChanged;
    }

    /// <summary>The palette of the owner's current theme.</summary>
    public HexViewPalette Palette { get; private set; }

    /// <summary>Raised on the UI thread after <see cref="Palette" /> changed; the code-drawn parts redraw.</summary>
    public event EventHandler? Changed;

    /// <summary>Stops following the owner's theme. The brushes already handed out stay usable.</summary>
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _owner.ActualThemeChanged -= OnActualThemeChanged;
        _systemColors.ColorValuesChanged -= OnSystemColorsChanged;
        _brushes.Clear();
    }

    /// <summary>A brush of a palette color, shared with every other caller that asks for the same color.</summary>
    /// <param name="color">A color the palette gave, such as a run's foreground or a band's fill.</param>
    /// <returns>A solid brush; callers must not change it.</returns>
    public SolidColorBrush Brush(ArgbColor color)
    {
        if (_brushes.TryGetValue(color, out var brush))
        {
            return brush;
        }

        if (_brushes.Count >= MaximumCachedBrushes)
        {
            _brushes.Clear();
        }

        brush = new SolidColorBrush(ToColor(color));
        _brushes[color] = brush;
        return brush;
    }

    /// <summary>
    ///     Reads the theme again, for a host that changed RequestedTheme without the owner's theme changing.
    /// </summary>
    /// <returns>True when the palette's colors changed and <see cref="Changed" /> was raised.</returns>
    public bool Refresh()
    {
        if (_disposed)
        {
            return false;
        }

        var palette = Resolve();
        if (palette.Colors == Palette.Colors)
        {
            return false;
        }

        Palette = palette;
        _brushes.Clear();
        Changed?.Invoke(this, EventArgs.Empty);
        return true;
    }

    /// <summary>A palette color as a WinUI color.</summary>
    /// <param name="color">The palette color.</param>
    /// <returns>The same channels.</returns>
    public static Color ToColor(ArgbColor color) => Color.FromArgb(color.A, color.R, color.G, color.B);

    /// <summary>A WinUI color, such as a host's region base color, as the palette reads it.</summary>
    /// <param name="color">The WinUI color.</param>
    /// <returns>The same channels.</returns>
    public static ArgbColor ToArgb(Color color) => new(color.A, color.R, color.G, color.B);

    /// <summary>The palette for the owner's theme now.</summary>
    private HexViewPalette Resolve()
    {
        var highContrast = Accessibility.HighContrast;
        return HexViewThemeRules.PaletteFor(_owner.ActualTheme == ElementTheme.Light, highContrast,
            highContrast ? SystemColor(HexViewThemeRules.HighContrastSurfaceColorKey) : null,
            highContrast ? SystemColor(HexViewThemeRules.HighContrastTextColorKey) : null,
            highContrast ? SystemColor(HexViewThemeRules.HighContrastHighlightColorKey) : null);
    }

    /// <summary>The owner's theme changed (the host's setting or High Contrast): the code-drawn parts follow.</summary>
    private void OnActualThemeChanged(FrameworkElement sender, object args) => Refresh();

    /// <summary>
    ///     The system's colors changed (a Windows contrast theme turned on or off, or its colors edited). Raised off
    ///     the UI thread, so the refresh is queued onto the owner's, as BMT HexViewerControl does since 905ea8818.
    /// </summary>
    private void OnSystemColorsChanged(UISettings sender, object args) =>
        _owner.DispatcherQueue?.TryEnqueue(() => Refresh());

    /// <summary>A system color resource, or null when the application's resources lack it.</summary>
    /// <param name="key">The resource key, such as SystemColorWindowColor.</param>
    private static ArgbColor? SystemColor(string key) =>
        Application.Current?.Resources.TryGetValue(key, out var value) == true && value is Color color
            ? ToArgb(color)
            : null;
}
