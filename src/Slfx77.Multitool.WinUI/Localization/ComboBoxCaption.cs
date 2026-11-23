using System.Runtime.CompilerServices;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;

namespace Slfx77.Multitool.WinUI.Localization;

/// <summary>Updates native selector captions without replacing selected items or their retained text elements.</summary>
/// <remarks>
///     Use on the owning UI thread. The helper preserves item tags, identity and selection.
///     Custom content templates remain the application's responsibility and are not rewritten.
/// </remarks>
public static class ComboBoxCaption
{
    private static readonly ConditionalWeakTable<ComboBoxItem, TextBlock> Captions = new();

    /// <summary>Updates a stable text caption and accessible name without assigning the selector's selected item.</summary>
    /// <param name="item">An existing item containing a TextBlock, a plain string, or no content.</param>
    /// <param name="text">The resolved display caption, including an empty caption when intentional.</param>
    /// <exception cref="ArgumentNullException">The item or text is null.</exception>
    /// <exception cref="ArgumentException">The item uses arbitrary content or a custom content template.</exception>
    public static void SetText(ComboBoxItem item, string text)
    {
        ArgumentNullException.ThrowIfNull(item);
        ArgumentNullException.ThrowIfNull(text);
        var caption = GetOrCreateCaption(item);
        caption.Text = text;
        AutomationProperties.SetName(item, text);
    }

    /// <summary>Retains an existing native text element or replaces only a plain caption with one.</summary>
    /// <param name="item">The item whose content is validated before any change.</param>
    /// <returns>The existing or newly attached caption element.</returns>
    /// <exception cref="ArgumentNullException">The item is null.</exception>
    /// <exception cref="ArgumentException">The item cannot be updated without replacing arbitrary application presentation.</exception>
    internal static TextBlock GetOrCreateCaption(ComboBoxItem item)
    {
        ArgumentNullException.ThrowIfNull(item);
        if (item.ContentTemplate is not null || item.ContentTemplateSelector is not null)
        {
            throw new ArgumentException("ComboBox captions cannot replace custom content templates.", nameof(item));
        }

        // WinUI moves selected UIElement content into its closed presenter and clears
        // ComboBoxItem.Content. Retain the actual element instead of creating a second label.
        if (Captions.TryGetValue(item, out var retained))
        {
            return retained;
        }

        if (item.Content is TextBlock existing)
        {
            Captions.Add(item, existing);
            return existing;
        }

        if (item.Content is not null and not string)
        {
            throw new ArgumentException("ComboBox captions require plain string or TextBlock content.", nameof(item));
        }

        var caption = new TextBlock { Text = item.Content as string ?? string.Empty };
        Captions.Add(item, caption);
        item.Content = caption;
        return caption;
    }
}
