// SPDX-License-Identifier: 0BSD
using Microsoft.UI.Xaml;

namespace Slfx77.Multitool.WinUI.Images;

/// <summary>Describes one admitted source frame without retaining pixels or a decoder.</summary>
/// <remarks>The partial declaration supports generated C#/WinRT exposure for XAML.</remarks>
[WinRT.GeneratedWinRTExposedType]
public sealed partial class ImageFrameOption : DependencyObject
{
    /// <summary>The live-localized caption used by the closed selector and its native menu.</summary>
    public static readonly DependencyProperty LabelProperty = DependencyProperty.Register(
        nameof(Label), typeof(string), typeof(ImageFrameOption), new PropertyMetadata(string.Empty));

    /// <summary>Retains the original zero-based frame identity independently of display order or language.</summary>
    /// <param name="index">The nonnegative source frame index.</param>
    /// <exception cref="ArgumentOutOfRangeException">The frame index is negative.</exception>
    public ImageFrameOption(int index)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        Index = index;
    }

    /// <summary>The original zero-based frame index passed back to the source adapter.</summary>
    public int Index { get; }

    /// <summary>The current native and accessible caption; changing it never requests decoding.</summary>
    public string Label
    {
        get => (string)GetValue(LabelProperty);
        set => SetValue(LabelProperty, value);
    }
}
