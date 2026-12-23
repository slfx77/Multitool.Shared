// SPDX-License-Identifier: 0BSD

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.Foundation;

namespace Slfx77.Multitool.WinUI.Browsing;

/// <summary>Shows both ends of a filename when a single-line label runs out of space.</summary>
public static class FileNameLabel
{
    /// <summary>Identifies the full label, independent of how much fits in the current view.</summary>
    public static readonly DependencyProperty SourceProperty = DependencyProperty.RegisterAttached(
        "Source", typeof(string), typeof(FileNameLabel), new PropertyMetadata(null, SourceChanged));

    /// <summary>Gets the unshortened file label for copying.</summary>
    public static string? GetSource(DependencyObject target) => (string?)target.GetValue(SourceProperty);

    /// <summary>Binds the source label without changing the file identity.</summary>
    public static void SetSource(DependencyObject target, string? value) => target.SetValue(SourceProperty, value);

    internal static string CopyText(TextBlock label) =>
        GetSource(label) is { Length: > 0 } source ? source : label.Text;

    private static void SourceChanged(DependencyObject target, DependencyPropertyChangedEventArgs args)
    {
        if (target is TextBlock label)
        {
            label.SizeChanged -= SizeChanged;
            label.IsTextTrimmedChanged -= TrimChanged;
            if (args.NewValue is string { Length: > 0 } name)
            {
                label.SizeChanged += SizeChanged;
                label.IsTextTrimmedChanged += TrimChanged;
                // A recycled row may still be trimmed from its previous item.
                if (label.IsTextTrimmed)
                {
                    Update(label, name, label.ActualWidth);
                }
                else
                {
                    label.Text = name;
                }
            }
            else
            {
                label.Text = string.Empty;
            }
        }
    }

    private static void TrimChanged(TextBlock label, object args)
    {
        if (label.IsTextTrimmed && GetSource(label) is { } name && label.Text == name)
        {
            Update(label, name, label.ActualWidth);
        }
    }

    private static void SizeChanged(object sender, SizeChangedEventArgs args)
    {
        if (sender is TextBlock label && args.NewSize.Width != args.PreviousSize.Width &&
            GetSource(label) is { } name && (label.Text != name || label.IsTextTrimmed))
        {
            Update(label, name, args.NewSize.Width);
        }
    }

    private static void Update(TextBlock label, string name, double width)
    {
        // Measure only realized labels. Never change the displayed text while searching for a fit.
        TextBlock? probe = null;
        label.Text = width > 0 ? FileNameFit.Fit(name, Fits) : name;

        bool Fits(string candidate)
        {
            probe ??= new TextBlock
            {
                FontFamily = label.FontFamily,
                FontSize = label.FontSize,
                FontWeight = label.FontWeight,
                FontStyle = label.FontStyle,
                FontStretch = label.FontStretch,
                CharacterSpacing = label.CharacterSpacing,
                IsTextScaleFactorEnabled = label.IsTextScaleFactorEnabled
            };
            probe.Text = candidate;
            probe.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            return probe.DesiredSize.Width <= width - label.Padding.Left - label.Padding.Right;
        }
    }
}
