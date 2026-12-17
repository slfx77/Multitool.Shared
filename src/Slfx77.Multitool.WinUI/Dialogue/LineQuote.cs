// SPDX-License-Identifier: 0BSD
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.WinUI.Styles;

namespace Slfx77.Multitool.WinUI.Dialogue;

/// <summary>The line being spoken, in large text beside the accent bar.</summary>
public sealed partial class LineQuote : UserControl
{
    private readonly TextBlock _line = new() { FontSize = 18, LineHeight = 26, TextWrapping = TextWrapping.Wrap, IsTextSelectionEnabled = true };

    /// <summary>Creates an empty quote.</summary>
    public LineQuote()
    {
        AutomationProperties.SetLiveSetting(_line, AutomationLiveSetting.Polite);
        var frame = new Border { Child = _line, Padding = new Thickness(15, 13, 15, 13), BorderThickness = new Thickness(3, 0, 0, 0) };
        frame.Paint(Border.BackgroundProperty, "ExplorePaneBrush");
        frame.Paint(Border.BorderBrushProperty, "AccentFillColorDefaultBrush");
        HorizontalContentAlignment = HorizontalAlignment.Stretch;
        Content = frame;
    }

    /// <summary>The spoken text.</summary>
    public string Text
    {
        get => _line.Text;
        set
        {
            _line.Text = value;
            FrameworkElementAutomationPeer.FromElement(_line)?.RaiseAutomationEvent(AutomationEvents.LiveRegionChanged);
        }
    }
}
