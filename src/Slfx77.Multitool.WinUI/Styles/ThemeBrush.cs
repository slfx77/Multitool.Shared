// SPDX-License-Identifier: 0BSD
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;
using Windows.UI;

namespace Slfx77.Multitool.WinUI.Styles;

/// <summary>Theme colors for parts built in code, in the theme the part is actually shown in.</summary>
/// <remarks>
///     An application's theme setting changes its window's content, not the application. A brush read from the application's
///     resources therefore keeps the system's theme; these brushes follow their element instead.
/// </remarks>
public static class ThemeBrush
{
    private static readonly string[] DarkKeys = ["Dark", "Default"];
    private static readonly string[] LightKeys = ["Light", "Default"];

    /// <summary>Creates a brush with a theme color that changes with the element's theme.</summary>
    /// <param name="owner">The element whose theme decides the color.</param>
    /// <param name="key">The resource key of a solid theme brush, such as ExploreDividerBrush.</param>
    public static SolidColorBrush Create(FrameworkElement owner, string key)
    {
        ArgumentNullException.ThrowIfNull(owner);
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        var brush = new SolidColorBrush();
        Update();
        owner.ActualThemeChanged += (_, _) => Update();
        // An element built outside the page gets the page's theme when it enters it.
        owner.Loaded += (_, _) => Update();
        return brush;

        void Update() => brush.Color = Find(owner, key) ?? throw new ArgumentException($"There is no solid theme brush named {key}.", nameof(key));
    }

    /// <summary>Paints one property of an element with a theme color that changes with the element's theme.</summary>
    /// <param name="element">The element.</param>
    /// <param name="property">Its brush property, such as <c>TextBlock.ForegroundProperty</c>.</param>
    /// <param name="key">The resource key of a solid theme brush.</param>
    /// <returns>The same element.</returns>
    public static T Paint<T>(this T element, DependencyProperty property, string key) where T : FrameworkElement
    {
        ArgumentNullException.ThrowIfNull(element);
        ArgumentNullException.ThrowIfNull(property);
        element.SetValue(property, Create(element, key));
        return element;
    }

    /// <summary>Finds a solid theme brush's color for the element's theme.</summary>
    /// <returns>The color, or null when no dictionary has the key.</returns>
    internal static Color? Find(FrameworkElement element, string key)
    {
        var application = Application.Current;
        var applicationTheme = application.RequestedTheme == ApplicationTheme.Dark ? ElementTheme.Dark : ElementTheme.Light;
        // The application's own lookup is exact in its own theme, and in high contrast, whose colors replace both themes.
        if ((element.ActualTheme == applicationTheme || IsHighContrast()) &&
            application.Resources.TryGetValue(key, out var current) && current is SolidColorBrush own)
        {
            return ColorOf(own);
        }
        // "Default" holds the platform's dark colors, so every dictionary is asked for the theme itself first.
        foreach (string themeKey in element.ActualTheme == ElementTheme.Dark ? DarkKeys : LightKeys)
        {
            if (Find(application.Resources, themeKey, key) is { } themed)
            {
                return ColorOf(themed);
            }
        }
        return null;
    }

    private static Color ColorOf(SolidColorBrush brush) =>
        Color.FromArgb((byte)Math.Round(brush.Color.A * brush.Opacity), brush.Color.R, brush.Color.G, brush.Color.B);

    /// <summary>Searches a dictionary's theme dictionaries, then its merged dictionaries from last to first.</summary>
    private static SolidColorBrush? Find(ResourceDictionary dictionary, string themeKey, string key)
    {
        if (dictionary.ThemeDictionaries.TryGetValue(themeKey, out var themed) && themed is ResourceDictionary theme &&
            theme.TryGetValue(key, out var value) && value is SolidColorBrush brush)
        {
            return brush;
        }
        for (int index = dictionary.MergedDictionaries.Count - 1; index >= 0; index--)
        {
            if (Find(dictionary.MergedDictionaries[index], themeKey, key) is { } merged)
            {
                return merged;
            }
        }
        return null;
    }

    private static bool IsHighContrast()
    {
        try
        {
            return new Windows.UI.ViewManagement.AccessibilitySettings().HighContrast;
        }
        catch (Exception)
        {
            return false;
        }
    }
}
