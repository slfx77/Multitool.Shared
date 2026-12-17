// SPDX-License-Identifier: 0BSD
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.WinUI.Styles;

namespace Slfx77.Multitool.WinUI.Layout;

/// <summary>The bar beside a number that has a largest value, such as a skill out of 100. Its whole length stays visible.</summary>
internal static class MeterBar
{
    private const double Thickness = 5;

    /// <summary>Creates the bar.</summary>
    /// <param name="label">The number's localized name, for assistive technology.</param>
    /// <param name="value">The number; outside the limits the bar is empty or full.</param>
    /// <param name="maximum">The largest number, over zero.</param>
    internal static ProgressBar Create(string label, double value, double maximum)
    {
        var bar = new ProgressBar
        {
            Maximum = maximum,
            Value = Math.Clamp(value, 0, maximum),
            MinWidth = 0,
            MinHeight = Thickness,
            Height = Thickness,
            VerticalAlignment = VerticalAlignment.Center
        };
        // The platform draws the rest of a bar as a hairline; a meter shows how much is missing.
        bar.Resources["ProgressBarTrackHeight"] = Thickness;
        AutomationProperties.SetName(bar, label);
        return bar.Paint(Control.BackgroundProperty, "CardBorderBrush");
    }
}
