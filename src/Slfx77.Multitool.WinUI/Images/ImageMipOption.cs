// SPDX-License-Identifier: 0BSD

using Microsoft.UI.Xaml;
using WinRT;

namespace Slfx77.Multitool.WinUI.Images;

/// <summary>Describes one authored image level for the shared native mip selector.</summary>
/// <remarks>The partial declaration supports generated C#/WinRT exposure for XAML.</remarks>
[GeneratedWinRTExposedType]
public sealed class ImageMipOption : DependencyObject
{
    /// <summary>The live-localized caption used by both the closed selector and its menu.</summary>
    public static readonly DependencyProperty LabelProperty = DependencyProperty.Register(
        nameof(Label), typeof(string), typeof(ImageMipOption), new PropertyMetadata(string.Empty));

    /// <summary>Copies a validated producer's level identity and dimensions without retaining pixels.</summary>
    /// <param name="level">The nonnegative authored level, with zero denoting the full-resolution image.</param>
    /// <param name="width">The positive level width in texels.</param>
    /// <param name="height">The positive level height in texels.</param>
    /// <exception cref="ArgumentOutOfRangeException">The level is negative or a dimension is not positive.</exception>
    public ImageMipOption(int level, int width, int height)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(level);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);
        Level = level;
        Width = width;
        Height = height;
    }

    /// <summary>The producer's invariant level identity, independent of menu position or language.</summary>
    public int Level { get; }

    /// <summary>The authored level width in texels.</summary>
    public int Width { get; }

    /// <summary>The authored level height in texels.</summary>
    public int Height { get; }

    /// <summary>The current native and accessible caption; changes do not request decoding.</summary>
    public string Label
    {
        get => (string)GetValue(LabelProperty);
        set => SetValue(LabelProperty, value);
    }
}
