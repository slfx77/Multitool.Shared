// SPDX-License-Identifier: 0BSD
using Microsoft.UI.Xaml;
using Slfx77.Multitool.Core.Media;

namespace Slfx77.Multitool.WinUI.Images;

/// <summary>Keeps an invariant channel identity beside a live-localized native selector caption.</summary>
/// <remarks>The partial declaration supports generated C#/WinRT exposure for XAML.</remarks>
[WinRT.GeneratedWinRTExposedType]
public sealed partial class ImageChannelOption : DependencyObject
{
    /// <summary>The caption observed by both the selected presentation and unopened menu items.</summary>
    public static readonly DependencyProperty LabelProperty = DependencyProperty.Register(
        nameof(Label), typeof(string), typeof(ImageChannelOption), new PropertyMetadata(string.Empty));

    /// <summary>Creates one stable option before the window supplies its display catalog.</summary>
    /// <param name="channel">The source component or combined-color interpretation.</param>
    /// <param name="label">The initial display caption.</param>
    public ImageChannelOption(ImageChannel channel, string label)
    {
        Channel = channel;
        Label = label;
    }

    /// <summary>The invariant interpretation, independent of language and menu position.</summary>
    public ImageChannel Channel { get; }

    /// <summary>The current display caption; updates do not change the selected option or image.</summary>
    public string Label
    {
        get => (string)GetValue(LabelProperty);
        set => SetValue(LabelProperty, value);
    }
}
