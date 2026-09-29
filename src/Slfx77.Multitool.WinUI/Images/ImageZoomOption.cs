using Microsoft.UI.Xaml;
using WinRT;

namespace Slfx77.Multitool.WinUI.Images;

/// <summary>Provides a live caption for both a zoom menu item and its selected presentation.</summary>
/// <remarks>The partial declaration supports generated C#/WinRT exposure for XAML.</remarks>
[GeneratedWinRTExposedType]
public sealed class ImageZoomOption : DependencyObject
{
    /// <summary>The caption dependency property observed by the existing item template.</summary>
    public static readonly DependencyProperty LabelProperty = DependencyProperty.Register(
        nameof(Label), typeof(string), typeof(ImageZoomOption), new PropertyMetadata(string.Empty));

    /// <summary>Creates an option before the window binds its display catalog.</summary>
    public ImageZoomOption()
    {
    }

    /// <summary>The current display caption; changing it does not change the selected option.</summary>
    public string Label
    {
        get => (string)GetValue(LabelProperty);
        set => SetValue(LabelProperty, value);
    }
}
